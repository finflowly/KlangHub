using System;
using KlangHub.Core.Audio;

namespace KlangHub.Core.Streaming
{
    public sealed class PcmConverter
    {
        private const double CentreAndSurround = 0.7071;

        private readonly AudioFormat from;
        private readonly AudioFormat to;
        private uint noise = 0x9E3779B9;

        public PcmConverter(AudioFormat fromIn, AudioFormat toIn)
        {
            from = fromIn;
            to = toIn;
        }

        public byte[] Convert(byte[] pcm)
        {
            if (from == to || pcm.Length == 0)
                return pcm;

            var frames = pcm.Length / from.BlockAlign;
            var result = new byte[frames * to.BlockAlign];
            var inWidth = from.BitsPerSample / 8;
            var outWidth = to.BitsPerSample / 8;
            var scale = Math.Pow(2, to.BitsPerSample - from.BitsPerSample);

            for (var frame = 0; frame < frames; frame++)
            {
                var source = pcm.AsSpan(frame * from.BlockAlign, from.BlockAlign);
                for (var channel = 0; channel < to.Channels; channel++)
                {
                    var value = Channel(source, channel, inWidth) * scale;
                    if (scale < 1 && value != Math.Floor(value))
                        value += NextUnit() - NextUnit();
                    PcmSamples.Write(result.AsSpan(frame * to.BlockAlign + channel * outWidth), to.BitsPerSample, value);
                }
            }

            return result;
        }

        private double Channel(ReadOnlySpan<byte> frame, int channel, int width)
        {
            double At(ReadOnlySpan<byte> f, int c) =>
                c < from.Channels ? PcmSamples.Read(f[(c * width)..], from.BitsPerSample) : 0;

            if (from.Channels == 1)
                return At(frame, 0);
            if (to.Channels != 2 || from.Channels == 2)
                return At(frame, channel);

            var sum = At(frame, channel);
            var weight = 1.0;
            if (from.Channels >= 6)
            {
                sum += CentreAndSurround * At(frame, 2);
                weight += CentreAndSurround;
                for (var surround = 4 + channel; surround < from.Channels; surround += 2)
                {
                    sum += CentreAndSurround * At(frame, surround);
                    weight += CentreAndSurround;
                }
            }
            else
            {
                for (var other = 2 + channel; other < from.Channels; other += 2)
                {
                    sum += CentreAndSurround * At(frame, other);
                    weight += CentreAndSurround;
                }
            }

            return sum / weight;
        }

        private double NextUnit()
        {
            noise ^= noise << 13;
            noise ^= noise >> 17;
            noise ^= noise << 5;
            return noise / 4294967296.0;
        }
    }
}
