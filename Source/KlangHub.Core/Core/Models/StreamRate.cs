using System;
using KlangHub.Core.Audio;

namespace KlangHub.Core.Models
{
    public static class StreamRate
    {
        public const double FlacCompressionRatio = 0.7;

        public static double BytesPerSecond(AudioFormat format, SupportedStreamFormat streamFormat)
        {
            if (format == null)
                return 40000;

            switch (streamFormat)
            {
                case SupportedStreamFormat.Mp3_320:
                    return 320_000 / 8.0;
                case SupportedStreamFormat.Mp3_128:
                    return 128_000 / 8.0;
                case SupportedStreamFormat.Flac:
                    return Math.Max(1, format.AverageBytesPerSecond * FlacCompressionRatio);
                case SupportedStreamFormat.Flac_16bit:
                    return Math.Max(1, format.SampleRate * format.Channels * 2 * FlacCompressionRatio);
                default:
                    return Math.Max(1, format.AverageBytesPerSecond);
            }
        }

        public static double BytesForSeconds(AudioFormat format, SupportedStreamFormat streamFormat, double seconds) =>
            BytesPerSecond(format, streamFormat) * Math.Max(0, seconds);
    }
}
