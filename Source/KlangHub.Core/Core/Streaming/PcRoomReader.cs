using System;
using KlangHub.Core.Audio;

namespace KlangHub.Core.Streaming
{
    public sealed class PcRoomReader
    {
        private const double FarOff = 0.3;
        private const double CloseEnough = 0.008;
        private const int ReadsToAverage = 40;

        private readonly Func<PcmTimeline> timeline;
        private readonly AudioFormat format;
        private readonly Func<double?> lag;
        private readonly Func<double> clock;
        private RateNudge nudge;
        private byte[] ready = Array.Empty<byte>();
        private long? cursor;
        private int epoch;
        private double errors;
        private int reads;

        public PcRoomReader(Func<PcmTimeline> timeline, AudioFormat format, Func<double?> lag, Func<double>? clock = null)
        {
            this.timeline = timeline;
            this.format = format;
            this.lag = lag;
            this.clock = clock ?? (() => MonotonicClock.Now);
            nudge = new RateNudge(format);
        }

        public void Read(Span<byte> target, double secondsUntilHeard)
        {
            target.Clear();
            var source = timeline();
            var behind = lag();
            if (behind == null || source.Format != format)
            {
                Forget();
                return;
            }

            var align = format.BlockAlign;
            var wanted = (clock() + secondsUntilHeard - behind.Value) * format.SampleRate;
            if (cursor == null || epoch != source.Epoch || Math.Abs(wanted - Head()) > FarOff * format.SampleRate)
            {
                Forget();
                epoch = source.Epoch;
                cursor = (long)Math.Round(wanted);
            }
            else if (nudge.Pending == 0)
            {
                errors += Head() - wanted;
                if (++reads >= ReadsToAverage)
                {
                    var off = errors / reads;
                    errors = reads = 0;
                    if (Math.Abs(off) > CloseEnough * format.SampleRate)
                        nudge.Request((int)Math.Round(off));
                }
            }

            if (cursor < source.Start || cursor >= source.End)
            {
                cursor = null;
                return;
            }

            while (ready.Length < target.Length)
            {
                var pcm = source.Read(cursor!.Value, Math.Max(256, (target.Length - ready.Length) / align));
                if (pcm.Length == 0)
                    break;

                cursor += pcm.Length / align;
                var shaped = nudge.Process(pcm);
                var joined = new byte[ready.Length + shaped.Length];
                ready.CopyTo(joined, 0);
                shaped.CopyTo(joined, ready.Length);
                ready = joined;
            }

            var count = Math.Min(target.Length, ready.Length);
            ready.AsSpan(0, count).CopyTo(target);
            ready = ready.AsSpan(count).ToArray();
        }

        private double Head() => cursor!.Value - ready.Length / format.BlockAlign;

        private void Forget()
        {
            cursor = null;
            ready = Array.Empty<byte>();
            nudge = new RateNudge(format);
            errors = reads = 0;
        }
    }
}
