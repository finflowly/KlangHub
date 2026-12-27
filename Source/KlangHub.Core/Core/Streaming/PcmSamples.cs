using System;

namespace KlangHub.Core.Streaming
{
    public static class PcmSamples
    {
        public static int Read(ReadOnlySpan<byte> bytes, int bitsPerSample) => bitsPerSample switch
        {
            8 => bytes[0] - 128,
            16 => (short)(bytes[0] | bytes[1] << 8),
            24 => bytes[0] | bytes[1] << 8 | (sbyte)bytes[2] << 16,
            _ => bytes[0] | bytes[1] << 8 | bytes[2] << 16 | bytes[3] << 24,
        };

        public static void Write(Span<byte> bytes, int bitsPerSample, double value)
        {
            var top = Math.Pow(2, bitsPerSample - 1);
            var sample = (long)Math.Clamp(Math.Round(value), -top, top - 1);
            switch (bitsPerSample)
            {
                case 8:
                    bytes[0] = (byte)(sample + 128);
                    break;
                case 16:
                    bytes[0] = (byte)sample;
                    bytes[1] = (byte)(sample >> 8);
                    break;
                case 24:
                    bytes[0] = (byte)sample;
                    bytes[1] = (byte)(sample >> 8);
                    bytes[2] = (byte)(sample >> 16);
                    break;
                default:
                    bytes[0] = (byte)sample;
                    bytes[1] = (byte)(sample >> 8);
                    bytes[2] = (byte)(sample >> 16);
                    bytes[3] = (byte)(sample >> 24);
                    break;
            }
        }

        public static void Scale(Span<byte> pcm, int bitsPerSample, double gain)
        {
            var width = bitsPerSample / 8;
            for (var at = 0; at + width <= pcm.Length; at += width)
                Write(pcm[at..], bitsPerSample, Read(pcm[at..], bitsPerSample) * gain);
        }
    }
}
