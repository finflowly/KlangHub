using System;
using KlangHub.Core.Audio;

namespace KlangHub.Core.Streaming
{
    public sealed class PcmTimeline
    {
        private readonly object gate = new();
        private readonly double seconds;
        private byte[] ring = Array.Empty<byte>();
        private AudioFormat? format;
        private long start;
        private long end;
        private long epochStart;
        private int epoch;

        public PcmTimeline(double seconds) => this.seconds = seconds;

        public AudioFormat? Format { get { lock (gate) return format; } }
        public long Start { get { lock (gate) return start; } }
        public long End { get { lock (gate) return end; } }
        public int Epoch { get { lock (gate) return epoch; } }

        public double SecondsHeld
        {
            get { lock (gate) return format == null ? 0 : (end - start) / (double)format.SampleRate; }
        }

        public void Append(byte[] pcm, AudioFormat formatIn)
        {
            if (pcm == null || formatIn == null || formatIn.BlockAlign <= 0)
                return;

            lock (gate)
            {
                if (format != formatIn)
                {
                    format = formatIn;
                    ring = new byte[(int)Math.Ceiling(formatIn.SampleRate * seconds) * formatIn.BlockAlign];
                    start = end;
                    epochStart = end;
                    epoch++;
                }

                var align = format.BlockAlign;
                var capacity = ring.Length / align;
                var frames = pcm.Length / align;
                var skip = Math.Max(0, frames - capacity);
                end += skip;

                var at = skip * align;
                var left = frames - skip;
                while (left > 0)
                {
                    var slot = (int)((end - epochStart) % capacity);
                    var run = Math.Min(left, capacity - slot);
                    Buffer.BlockCopy(pcm, at, ring, slot * align, run * align);
                    at += run * align;
                    left -= run;
                    end += run;
                }

                start = Math.Max(start, end - capacity);
            }
        }

        public byte[] Read(long from, int maxFrames)
        {
            lock (gate)
            {
                if (format == null)
                    return Array.Empty<byte>();

                from = Math.Clamp(from, start, end);
                var align = format.BlockAlign;
                var capacity = ring.Length / align;
                var frames = (int)Math.Min(maxFrames, end - from);
                var result = new byte[frames * align];
                var done = 0;
                while (done < frames)
                {
                    var slot = (int)((from + done - epochStart) % capacity);
                    var run = Math.Min(frames - done, capacity - slot);
                    Buffer.BlockCopy(ring, slot * align, result, done * align, run * align);
                    done += run;
                }

                return result;
            }
        }

        public void Clear()
        {
            lock (gate)
                start = end;
        }
    }
}
