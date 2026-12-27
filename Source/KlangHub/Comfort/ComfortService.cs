using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Application.Orchestration;
using KlangHub.Classes;
using KlangHub.Communication;
using KlangHub.Core.Scenes;
using KlangHub.Core.Streaming;
using KlangHub.Platform.Audio;

namespace KlangHub.Comfort
{
    public sealed class ComfortService : IRoomsRemote, IDisposable
    {
        private readonly IDevices devices;
        private readonly RoomPlayout playout;
        private readonly ILogger logger;
        private readonly Func<string> track;
        private readonly object gate = new();
        private Timer? timer;
        private int ticking;
        private DateTime lastLook = DateTime.Now;
        private SleepPlan? sleep;
        private PhoneServer? phone;
        private PcRoomPlayer? pcRoom;
        private AudioFormat? pcRoomFormat;
        private string? pcRoomDevice;

        public ComfortService(IDevices devicesIn, RoomPlayout playoutIn, ILogger loggerIn, SceneStore scenesIn,
                              PhonePairing pairingIn, Func<string>? trackIn = null)
        {
            devices = devicesIn;
            playout = playoutIn;
            logger = loggerIn;
            Scenes = scenesIn;
            Pairing = pairingIn;
            track = trackIn ?? (() => string.Empty);
        }

        public SceneStore Scenes { get; }
        public PhonePairing Pairing { get; }
        public Func<string?> CapturedDevice { get; set; } = () => null;

        public Action? EveryFewSeconds { get; set; }

        private int ticks;

        public void Start() => timer ??= new Timer(_ => Tick(), null, 1000, 1000);

        private static bool IsPlaying(IDevice device) => device.GetDeviceState()
            is DeviceState.Playing or DeviceState.Buffering or DeviceState.LoadingMedia or DeviceState.LoadingMediaCheckFirewall;

        private static int PercentOf(IDevice device)
            => (int)Math.Round((device is IPlaybackSession session ? session.Volume.Level : 0f) * 100);

        private IEnumerable<IDevice> Reachable() => devices.GetDeviceList()
            .Where(d => d.GetDeviceState() is not (DeviceState.Disposed or DeviceState.ConnectError));

        private IDevice? Find(string id) => Reachable().FirstOrDefault(d => d.GetDeviceId() == id);

        public RemoteState State() => new(
            Reachable().Select(d => new RemoteRoom(d.GetDeviceId(), NameOf(d), IsPlaying(d), PercentOf(d),
                                                   SpeakerPrefs.GetMaxVolume(d.GetDeviceId()))).ToList(),
            Scenes.All.Select(s => new RemoteScene(s.Id, s.Name)).ToList(), SleepMinutes, track());

        private static string NameOf(IDevice device)
            => SpeakerPrefs.GetRoom(device.GetDeviceId()) is { Length: > 0 } room && room != device.GetFriendlyName()
                ? $"{room} · {device.GetFriendlyName()}"
                : device.GetFriendlyName();

        public bool StartRoom(string id)
        {
            if (Find(id) is not { } device)
                return false;
            if (!IsPlaying(device))
                device.ResumePlaying();
            return true;
        }

        public bool StopRoom(string id)
        {
            if (Find(id) is not { } device)
                return false;
            device.Stop(true);
            return true;
        }

        public bool SetVolume(string id, int percent)
        {
            if (Find(id) is not { } device)
                return false;
            device.VolumeSet(Math.Clamp(percent, 0, SpeakerPrefs.GetMaxVolume(id)) / 100f);
            return true;
        }

        public Scene? SaveScene(string name)
        {
            var playing = Reachable().Where(IsPlaying)
                .Select(d => new SceneRoom(d.GetDeviceId(), d.GetFriendlyName(), PercentOf(d))).ToList();
            if (playing.Count == 0)
                return null;

            var scene = new Scene { Name = name, Rooms = playing };
            Scenes.Add(scene);
            return scene;
        }

        public bool StartScene(string idOrName)
        {
            if (Scenes.Find(idOrName) is not { } scene)
                return false;

            logger.Log("Starting a scene.");
            playout.FullLevel();
            var rooms = Reachable().ToList();
            foreach (var step in ScenePlan.For(scene, rooms.Select(d =>
                         new RoomNow(d.GetDeviceId(), IsPlaying(d), SpeakerPrefs.GetMaxVolume(d.GetDeviceId()))).ToList()))
            {
                switch (step.Order)
                {
                    case RoomOrder.SetVolume: SetVolume(step.RoomId, step.Volume); break;
                    case RoomOrder.Start: StartRoom(step.RoomId); break;
                    case RoomOrder.Stop: StopRoom(step.RoomId); break;
                }
            }

            return true;
        }

        public void StopScene(string id)
        {
            foreach (var room in Scenes.Find(id)?.Rooms ?? new())
                StopRoom(room.Id);
        }

        public void StopAll()
        {
            foreach (var device in Reachable().Where(IsPlaying))
                device.Stop(true);
        }

        public int? SleepMinutes { get { lock (gate) return sleep?.MinutesLeft(MonotonicClock.Now); } }

        public void Sleep(int minutes)
        {
            lock (gate)
                sleep = minutes <= 0 ? null : new SleepPlan(MonotonicClock.Now, minutes, playout.StartupSeconds + 1);
            playout.FullLevel();
        }

        public bool Clicks { get => playout.Clicks; set => playout.Clicks = value; }

        internal void Tick()
        {
            if (Interlocked.Exchange(ref ticking, 1) != 0)
                return;

            try
            {
                var now = DateTime.Now;
                var due = ScenePlan.Due(Scenes.All, lastLook, now);
                lastLook = now;
                foreach (var scene in due)
                    StartScene(scene.Id);

                SleepStep step;
                lock (gate)
                    step = sleep?.Tick(MonotonicClock.Now) ?? SleepStep.None;
                if (step == SleepStep.FadeOut)
                    playout.FadeOut(SleepPlan.FadeSeconds);
                if (step == SleepStep.Stop)
                {
                    StopAll();
                    lock (gate)
                        sleep = null;
                    playout.FullLevel();
                }

                KeepPcRoom();
                if (++ticks % 4 == 0)
                    EveryFewSeconds?.Invoke();
            }
            catch (Exception ex)
            {
                logger.Log(ex, "ComfortService.Tick");
            }
            finally
            {
                Volatile.Write(ref ticking, 0);
            }
        }

        public string? PcRoomDevice
        {
            get => pcRoomDevice;
            set
            {
                pcRoomDevice = string.IsNullOrEmpty(value) ? null : value;
                pcRoomFormat = null;
            }
        }

        public bool PcRoomIsCaptured => pcRoomDevice != null && pcRoomDevice == CapturedDevice();

        private void KeepPcRoom()
        {
            var format = pcRoomDevice == null || PcRoomIsCaptured ? null : playout.Timeline.Format;
            if (format == pcRoomFormat && (pcRoom == null || pcRoom.Playing))
                return;

            pcRoom?.Dispose();
            pcRoom = null;
            pcRoomFormat = format;
            if (format == null)
                return;

            var reader = new PcRoomReader(() => playout.Timeline, format, () => playout.PaceLag);
            pcRoom = new PcRoomPlayer(pcRoomDevice!, reader, format);
            logger.Log("This PC plays along.");
        }

        public IPAddress? PhoneAddress { get; private set; }

        public void AllowPhones(bool allow)
        {
            phone?.Dispose();
            phone = null;
            PhoneAddress = null;
            if (!allow || Network.GetIp4Address() is not { } address)
                return;

            phone = new PhoneServer(this, Pairing, logger);
            phone.Start(address);
            PhoneAddress = address;
        }

        public void Dispose()
        {
            timer?.Dispose();
            phone?.Dispose();
            pcRoom?.Dispose();
        }
    }
}
