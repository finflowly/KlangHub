using System;
using System.Threading;
using KlangHub.Communication;
using KlangHub.Core.Models;
using KlangHub.Core.Streaming;

namespace KlangHub.Application.Orchestration
{
    internal sealed class RoomFeed : IDisposable
    {
        private readonly object gate = new();
        private readonly object syncGate = new();
        private readonly SupportedStreamFormat codec;
        private readonly AudioFormat captured;
        private readonly AudioFormat wire;
        private readonly PcmTimeline timeline;
        private readonly IAudioEncoder? encoder;
        private readonly PcmConverter converter;
        private readonly FrameJump jump;
        private readonly RateNudge nudge;
        private readonly long from;
        private long next;
        private long shift;
        private int jumpOrdered;
        private int nudgeOrdered;
        private double trim;
        private bool disposed;

        public RoomFeed(IDevice device, string id, SupportedStreamFormat codecIn, AudioFormat capturedIn, PcmTimeline timelineIn,
                        long fromIn, IAudioEncoder? encoderIn, double joinedAt, long order, double trimIn)
        {
            Device = device;
            Id = id;
            codec = codecIn;
            captured = capturedIn;
            timeline = timelineIn;
            Epoch = timelineIn.Epoch;
            from = fromIn;
            next = fromIn;
            encoder = encoderIn;
            wire = StreamCodec.WireFormat(codecIn, capturedIn);
            converter = new PcmConverter(capturedIn, wire);
            jump = new FrameJump(capturedIn);
            nudge = new RateNudge(capturedIn);
            JoinedAt = joinedAt;
            Order = order;
            trim = trimIn;
        }

        public IDevice Device { get; }
        public string Id { get; }
        public int Epoch { get; }
        public double JoinedAt { get; }
        public long Order { get; }
        public PlaybackAnchor Anchor { get; } = new();
        public double AskedAt { get; set; } = double.NegativeInfinity;
        public bool StartDelayLearned { get; set; }

        public SyncRoom State()
        {
            lock (syncGate)
            {
                var rate = (double)captured.SampleRate;
                var lag = (shift - from) / rate - Anchor.Offset + StreamCodec.DelaySeconds(codec, captured.SampleRate);
                return new SyncRoom(Id, Order, Anchor.Ready, lag, trim, 0);
            }
        }

        public bool Correct(SyncCorrection correction)
        {
            var frames = (int)Math.Round(correction.Seconds * captured.SampleRate);
            if (frames == 0)
                return false;

            lock (syncGate)
            {
                shift += frames;
                if (correction.Move == SyncMove.Jump)
                    jumpOrdered += frames;
                else
                    nudgeOrdered += frames;
            }

            return true;
        }

        public void SetTrim(double seconds)
        {
            double change;
            lock (syncGate)
            {
                change = seconds - trim;
                trim = seconds;
            }

            Correct(new SyncCorrection(Id, change, SyncMove.Jump));
        }

        public void Pump(int lagThreshold)
        {
            if (!Monitor.TryEnter(gate))
                return;

            try
            {
                while (!disposed)
                {
                    var end = timeline.End;
                    if (next >= end || timeline.Epoch != Epoch)
                        return;

                    if (Device.GetDeviceState() is DeviceState.Paused or DeviceState.NotConnected)
                    {
                        SkipTo(end);
                        return;
                    }

                    if (next < timeline.Start)
                        SkipTo(timeline.Start);

                    var pcm = timeline.Read(next, captured.SampleRate / 2);
                    next += pcm.Length / captured.BlockAlign;
                    Send(Shaped(pcm), lagThreshold);
                }
            }
            finally
            {
                Monitor.Exit(gate);
            }
        }

        private void SkipTo(long frame)
        {
            lock (syncGate)
                shift -= frame - next;
            next = frame;
        }

        private byte[] Shaped(byte[] pcm)
        {
            lock (syncGate)
            {
                if (jumpOrdered != 0)
                    jump.Request(jumpOrdered);
                if (nudgeOrdered != 0)
                    nudge.Request(nudgeOrdered);
                jumpOrdered = nudgeOrdered = 0;
            }

            return converter.Convert(nudge.Process(jump.Process(pcm)));
        }

        private void Send(byte[] pcm, int lagThreshold)
        {
            if (encoder != null)
            {
                encoder.Encode(pcm);
                pcm = encoder.Read();
            }

            if (pcm is { Length: > 0 })
                Device.OnRecordingDataAvailable(pcm, wire, lagThreshold, codec);
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;

                disposed = true;
                encoder?.Dispose();
            }
        }
    }
}
