using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Classes;
using KlangHub.Platform.Audio;
using KlangHub.Application.Interfaces;
using KlangHub.Streaming.Interfaces;
using KlangHub.Rest;

namespace KlangHub.Application.Orchestration
{
    public sealed class Orchestrator
    {
        private readonly IDevices devices;
        private readonly IStreamingRequestsListener streamingRequestListener;
        private readonly ICastProvider castProvider;
        private readonly IDeviceStatusTimer deviceStatusTimer;
        private readonly ILogger logger;
        private readonly TasksToCancel taskList = new TasksToCancel();
        private readonly RestApi restApi = new RestApi();

        public event Action<IDevice>? DeviceAdded;
        public event Action<IDevice>? DeviceRemoved;

        private readonly ChromecastAudioSink chromecastSink;
        private readonly IAudioSink[] audioSinks;
        private string streamTitle = Properties.Strings.ChromeCast_StreamTitle;
        private bool autoRestart = false;

        public Orchestrator(IDevices devicesIn, IStreamingRequestsListener streamingRequestListenerIn,
            ICastProvider castProviderIn, IDeviceStatusTimer deviceStatusTimerIn, ILogger loggerIn)
        {
            devices = devicesIn;
            streamingRequestListener = streamingRequestListenerIn;
            castProvider = castProviderIn;
            deviceStatusTimer = deviceStatusTimerIn;
            logger = loggerIn;
            chromecastSink = new ChromecastAudioSink(devicesIn, loggerIn);
            chromecastSink.FormatOverride = d => SpeakerPrefs.GetFormat(d.GetDeviceId());
            chromecastSink.Playout.TrimSeconds = id => SpeakerPrefs.GetDelayMs(id) / 1000.0;
            chromecastSink.Playout.StartDelay = id => SpeakerPrefs.GetStartDelay(id);
            chromecastSink.Playout.RememberStartDelay = (id, seconds) => SpeakerPrefs.SetStartDelay(id, seconds);
            audioSinks = new IAudioSink[] { chromecastSink };
            devices.SetCallback(RaiseDeviceAdded);
            devices.SetRemoveCallback(RaiseDeviceRemoved);
        }

        private void OnSpeakerFormatChanged(string deviceId)
        {
            foreach (var device in devices.GetDeviceList().Where(d => d.GetDeviceId() == deviceId && d.HasStream))
                device.ReloadMedia("the format for this speaker was changed");
        }

        private void RaiseDeviceAdded(IDevice device) => DeviceAdded?.Invoke(device);

        private void RaiseDeviceRemoved(IDevice device) => DeviceRemoved?.Invoke(device);

        public void TogglePlayStop(CastDeviceDescriptor descriptor)
        {
            try
            {
                castProvider.CreateSession(descriptor).TogglePlayStop();
            }
            catch (InvalidOperationException ex)
            {
                logger.Log(ex, "Orchestrator.TogglePlayStop");
            }
        }

        public void RequestDeviceStatus(IDevice deviceIn)
        {
            if (castProvider != null && deviceIn is IPlaybackSession playbackSession)
                castProvider.CreateSession(playbackSession.Device).RequestStatus();
            else
                deviceIn.OnGetStatus();
        }

        public IPlaybackSession ResolveSession(IDevice device)
        {
            if (castProvider == null || !(device is IPlaybackSession playbackSession))
                return null!;
            try { return castProvider.CreateSession(playbackSession.Device); }
            catch (InvalidOperationException) { return null!; }
        }

        public void StartStatusPolling()
        {
            deviceStatusTimer.StartPollingDevice(devices.OnGetStatus);
            syncTimer ??= new Timer(_ => TickPlayout(), null, SyncInterval, SyncInterval);
        }

        private static readonly TimeSpan SyncInterval = TimeSpan.FromSeconds(2);
        private Timer? syncTimer;
        private int ticking;

        public Comfort.IRoomsRemote? Remote { get; set; }

        public RoomPlayout Playout => chromecastSink.Playout;

        private void TickPlayout()
        {
            if (Interlocked.Exchange(ref ticking, 1) != 0)
                return;

            try
            {
                chromecastSink.Playout.Tick();
            }
            catch (Exception ex)
            {
                logger.Log(ex, "Orchestrator.TickPlayout");
            }
            finally
            {
                Volatile.Write(ref ticking, 0);
            }
        }

        public void StartRestApi(Action restartRecording)
        {
            StartTask(() =>
            {
                restApi.StartListening(
                    (socket, req, devs, log, restart) => RestApiHandler.Process(socket, req, devs, log, restart, ResolveSession, Remote),
                    logger, devices, restartRecording);
            });
        }

        public void Start(Action restartRecording)
        {
            SpeakerPrefs.DelayChanged += chromecastSink.Playout.TrimChanged;
            SpeakerPrefs.FormatChanged += OnSpeakerFormatChanged;
            ScanForDevices();
            StartStatusPolling();
            var ipAddress = Network.GetIp4Address();
            if (ipAddress == null)
            {
                logger.Log(Properties.Strings.MessageBox_NoIPAddress);
                return;
            }
            StartStreamingListener(ipAddress);
            StartRestApi(restartRecording);
        }

        public void OnStreamingRequestConnect(Socket socketIn, string httpRequestIn)
            => chromecastSink.AcceptStreamingConnection(socketIn, httpRequestIn);

        public void OnRecordingDataAvailable(AudioFrame frame)
        {
            foreach (var sink in audioSinks)
                sink.Write(frame);
        }

        public void SetStreamFormat(SupportedStreamFormat formatIn) => chromecastSink.SetStreamFormat(formatIn);

        public void SetLagThreshold(int lagThresholdIn) => chromecastSink.SetLagThreshold(lagThresholdIn);

        public SupportedStreamFormat GetStreamFormat() => chromecastSink.StreamFormat;

        public void ScanForDevices()
        {
            if (devices == null || castProvider == null)
                return;

            devices.ForgetDiscoveryThrottle();
            castProvider.Discovery.Start();
        }

        public void StartStreamingListener(IPAddress ipAddress)
        {
            StartTask(() =>
            {
                streamingRequestListener.StartListening(ipAddress, OnStreamingRequestConnect, logger);
            });
        }

        public void ChangeIPAddressUsed(IPAddress ipAddressIn)
        {
            if (devices == null || streamingRequestListener == null)
                return;

            logger.Log($"Change IP4 address: {ipAddressIn}");
            devices.Stop();
            streamingRequestListener.StopListening();
            ScanForDevices();
            StartTask(() =>
            {
                streamingRequestListener.StartListening(ipAddressIn, OnStreamingRequestConnect, logger);
            });
            var cancellationTokenSource = new CancellationTokenSource();
            StartTask(() =>
            {
                Task.Delay(2500).Wait();

                if (cancellationTokenSource.IsCancellationRequested)
                    return;

                devices.Start();
            }, cancellationTokenSource);
        }

        public string GetStreamingUrl()
        {
            if (streamingRequestListener == null)
                return null!;

            return streamingRequestListener.GetStreamimgUrl();
        }

        public string GetStreamTitle() => streamTitle;

        public string GetArtworkUrl()
        {
            var baseUrl = GetStreamingUrl();
            if (string.IsNullOrEmpty(baseUrl))
                return string.Empty;

            var lang = Classes.ArtworkRenderer.Culture.TwoLetterISOLanguageName;
            var path = "artwork.png?" + Streaming.ArtworkHttp.SecretQuery + "&lang=" + lang;

            var cover = Platform.NowPlaying.CurrentCover.Fingerprint;
            if (!string.IsNullOrEmpty(cover))
                path += "&cover=" + cover;
            return baseUrl.EndsWith("/") ? baseUrl + path : baseUrl + "/" + path;
        }

        public void SetStreamTitle(string title) => streamTitle = title;

        public bool GetAutoRestart() => autoRestart;

        public void SetAutoRestart(bool autoRestartIn) => autoRestart = autoRestartIn;

        public void StartTask(Action action, CancellationTokenSource? cancellationTokenSource = null)
        {
            taskList.Add(action, cancellationTokenSource);
        }

        public void StopAndDisposeStreaming()
        {
            SpeakerPrefs.DelayChanged -= chromecastSink.Playout.TrimChanged;
            SpeakerPrefs.FormatChanged -= OnSpeakerFormatChanged;
            syncTimer?.Dispose();
            restApi.Dispose();
            streamingRequestListener?.StopListening();
            streamingRequestListener?.Dispose();
            chromecastSink.DisposeEncoder();
        }

        public void DisposeTaskList()
        {
            taskList?.Dispose();
        }
    }
}
