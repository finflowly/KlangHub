using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using KlangHub.Communication;
using KlangHub.Core.Models;
using KlangHub.Core.Streaming;
using KlangHub.Platform.Audio;
using KlangHub.Streaming;

namespace KlangHub.Application.Orchestration
{
    public sealed class RoomPlayout : IDisposable
    {
        private const double HeadroomSeconds = 12;
        private const double MaxStartupWaitSeconds = 4;
        private const double LeastCushionSeconds = 2;
        private const double UsualStartDelay = 1;
        private const double SecondsBetweenPositions = 5;
        private const double SecondsBetweenReports = 60;
        private const double MaxBackfillBytes = StreamingConnection.StreamBufferBytes * 0.8;
        private const int NoLagControl = 1000;

        private readonly ILogger logger;
        private readonly Func<double> clock;
        private readonly object roomsGate = new();
        private readonly List<RoomFeed> rooms = new();
        private PcmTimeline timeline;
        private double startupSeconds = RecommendedDefaults.ExtraBufferSeconds + 2;
        private long joined;
        private volatile int lagThreshold = NoLagControl;
        private double lastReport;
        private double? fadeFrom;
        private double fadeSeconds;

        public RoomPlayout(ILogger loggerIn, Func<double>? clockIn = null)
        {
            logger = loggerIn;
            clock = clockIn ?? (() => MonotonicClock.Now);
            timeline = NewTimeline();
        }

        internal Func<SupportedStreamFormat, AudioFormat, IAudioEncoder>? EncoderFactory { get; set; }
        internal Func<string, double> TrimSeconds { get; set; } = _ => 0;
        internal Func<string, double?> StartDelay { get; set; } = _ => null;
        internal Action<string, double> RememberStartDelay { get; set; } = (_, _) => { };

        internal PcmTimeline Timeline => timeline;

        public int RoomCount { get { lock (roomsGate) return rooms.Count; } }

        public double StartupSeconds
        {
            get => startupSeconds;
            set
            {
                if (value.Equals(startupSeconds))
                    return;

                startupSeconds = value;
                if (RoomCount == 0)
                    timeline = NewTimeline();
            }
        }

        private PcmTimeline NewTimeline() => new(startupSeconds + HeadroomSeconds);

        private RoomFeed[] Rooms()
        {
            lock (roomsGate)
                return rooms.ToArray();
        }

        public void Write(AudioFrame frame, int lagThresholdIn)
        {
            if (frame?.Data == null)
                return;

            lagThreshold = lagThresholdIn;
            var format = new AudioFormat(frame.SampleRate, frame.BitsPerSample, frame.Channels);
            timeline.Append(WithClicks(Faded(frame.Data, format), format), format);

            foreach (var room in Rooms())
            {
                if (room.Epoch != timeline.Epoch)
                {
                    Leave(room);
                    room.Device.ReloadMedia("the capture format changed");
                }
                else if (!room.Device.HasStream)
                {
                    Leave(room);
                }
                else
                {
                    room.Pump(lagThresholdIn);
                }
            }
        }

        public void Join(IDevice device, SupportedStreamFormat codec)
        {
            foreach (var earlier in Rooms().Where(r => ReferenceEquals(r.Device, device)))
                Leave(earlier);

            if (timeline.SecondsHeld < 0.1 && RoomCount == 0)
                timeline = NewTimeline();

            var waited = MonotonicClock.Now;
            while (timeline.SecondsHeld < StartupSeconds && MonotonicClock.Now - waited < MaxStartupWaitSeconds)
                Thread.Sleep(50);

            var format = timeline.Format;
            if (format == null)
            {
                logger.Log($"[{device.GetHost()}] nothing has been captured yet - the speaker will ask again.");
                device.ReloadMedia("no sound had been captured yet");
                return;
            }

            var id = device.GetDeviceId();
            var now = clock();
            var rate = format.SampleRate;
            var trim = TrimSeconds(id);
            var delay = StartDelay(id) ?? UsualStartDelay;
            var pace = SyncPlan.PaceMaker(Snapshot());
            var end = timeline.End;
            var target = pace?.Adjusted ?? now - end / (double)rate + StartupSeconds + UsualStartDelay;
            var wanted = (SyncPlan.JoinAt(now, delay, target, trim) + StreamCodec.DelaySeconds(codec, rate)) * rate;

            var most = Math.Min(MaxBackfillBytes / StreamRate.BytesPerSecond(StreamCodec.WireFormat(codec, format), codec),
                                StartupSeconds + HeadroomSeconds);
            var earliest = Math.Max(timeline.Start, end - (long)(most * rate));
            var latest = Math.Max(earliest, end - (long)(LeastCushionSeconds * rate));
            var from = Math.Clamp((long)Math.Round(wanted), earliest, latest);

            var room = new RoomFeed(device, id, codec, format, timeline, from, CreateEncoder(codec, format), now,
                                    Interlocked.Increment(ref joined), trim);
            device.PlaybackReported = Report;
            lock (roomsGate)
                rooms.Add(room);

            logger.Log(string.Format(CultureInfo.InvariantCulture,
                "[{0}] stream starts {1:F2} s behind live, {2}, {3}", device.GetHost(), (end - from) / (double)rate, codec,
                pace == null ? "sets the pace" : "joins the others"));
            room.Pump(lagThreshold);
        }

        private IAudioEncoder? CreateEncoder(SupportedStreamFormat codec, AudioFormat captured)
        {
            var wire = StreamCodec.WireFormat(codec, captured);
            if (EncoderFactory != null)
                return StreamCodec.IsWav(codec) ? null : EncoderFactory(codec, wire);
            if (StreamCodec.IsWav(codec))
                return null;
            return StreamCodec.IsFlac(codec) ? new FlacEncoder(wire, logger) : new Mp3Encoder(wire, codec, logger);
        }

        private void Leave(RoomFeed room)
        {
            lock (roomsGate)
                rooms.Remove(room);
            room.Dispose();
        }

        public void Report(IDevice device, PlaybackPhase phase, double position, double at)
        {
            var room = Rooms().FirstOrDefault(r => ReferenceEquals(r.Device, device));
            if (room == null)
                return;

            if (phase == PlaybackPhase.Playing)
                room.Anchor.Report(position, at);
            else
                room.Anchor.Forget();
        }

        private SyncRoom[] Snapshot() => Rooms().Select(r => r.State()).ToArray();

        public double? StatusOf(IDevice device)
        {
            var snapshot = Snapshot();
            var pace = SyncPlan.PaceMaker(snapshot);
            var id = device.GetDeviceId();
            var room = snapshot.FirstOrDefault(r => r.Id == id);
            return pace == null || room is not { Ready: true } || snapshot.Length < 2 ? null : room.Adjusted - pace.Adjusted;
        }

        public void TrimChanged(string deviceId)
        {
            foreach (var room in Rooms().Where(r => r.Id == deviceId))
                room.SetTrim(TrimSeconds(deviceId));
        }

        public void Tick()
        {
            var now = clock();
            var all = Rooms();
            foreach (var room in all)
            {
                if (!room.Anchor.Ready || now - room.AskedAt >= SecondsBetweenPositions)
                {
                    room.AskedAt = now;
                    room.Device.RequestPosition();
                }

                if (room.Anchor.Ready && !room.StartDelayLearned)
                {
                    room.StartDelayLearned = true;
                    var delay = -room.Anchor.Offset - room.JoinedAt;
                    if (delay is > 0 and < 15)
                        RememberStartDelay(room.Id, delay);
                }
            }

            if (lagThreshold < NoLagControl)
                return;

            var snapshot = Snapshot();
            foreach (var correction in SyncPlan.For(snapshot))
            {
                var room = all.FirstOrDefault(r => r.Id == correction.RoomId);
                if (room == null || !room.Correct(correction))
                    continue;

                logger.Log(string.Format(CultureInfo.InvariantCulture, "sync: [{0}] {1} {2:+0;-0} ms",
                    room.Device.GetHost(), correction.Move == SyncMove.Nudge ? "nudged by" : "moved by", correction.Seconds * 1000));
            }

            ReportNowAndThen(now, snapshot);
        }

        private void ReportNowAndThen(double now, SyncRoom[] snapshot)
        {
            var pace = SyncPlan.PaceMaker(snapshot);
            if (pace == null || snapshot.Count(r => r.Ready) < 2 || now - lastReport < SecondsBetweenReports)
                return;

            lastReport = now;
            var hosts = Rooms().ToDictionary(r => r.Id, r => r.Device.GetHost());
            logger.Log("sync: " + string.Join(", ", snapshot.Where(r => r.Ready).Select(r => string.Format(
                CultureInfo.InvariantCulture, "[{0}] {1:+0;-0;0} ms", hosts.GetValueOrDefault(r.Id, "?"), (r.Adjusted - pace.Adjusted) * 1000))));
        }

        public void FadeOut(double seconds)
        {
            fadeSeconds = Math.Max(0.1, seconds);
            fadeFrom = clock();
        }

        public void FullLevel() => fadeFrom = null;

        public double? PaceLag => SyncPlan.PaceMaker(Snapshot())?.Adjusted;

        public bool Clicks { get; set; }

        private byte[] WithClicks(byte[] pcm, AudioFormat format)
        {
            if (!Clicks)
                return pcm;

            var copy = (byte[])pcm.Clone();
            var width = format.BitsPerSample / 8;
            var from = timeline.Format == format ? timeline.End : 0;
            for (var frame = 0; frame < copy.Length / format.BlockAlign; frame++)
            {
                var into = (from + frame) % format.SampleRate;
                if (into >= format.SampleRate / 200)
                    continue;

                var click = 0.12 * Math.Sin(2 * Math.PI * 1500 * into / format.SampleRate) * (1 - into * 200.0 / format.SampleRate);
                for (var channel = 0; channel < format.Channels; channel++)
                {
                    var sample = copy.AsSpan(frame * format.BlockAlign + channel * width);
                    PcmSamples.Write(sample, format.BitsPerSample,
                        PcmSamples.Read(sample, format.BitsPerSample) * 0.5 + click * FullScale(format.BitsPerSample));
                }
            }

            return copy;
        }

        private static double FullScale(int bits) => Math.Pow(2, bits - 1);

        private byte[] Faded(byte[] pcm, AudioFormat format)
        {
            var from = fadeFrom;
            if (from == null)
                return pcm;

            var gain = Math.Clamp(1 - (clock() - from.Value) / fadeSeconds, 0, 1);
            var copy = (byte[])pcm.Clone();
            PcmSamples.Scale(copy, format.BitsPerSample, gain * gain);
            return copy;
        }

        public void Dispose()
        {
            foreach (var room in Rooms())
                Leave(room);
        }
    }
}
