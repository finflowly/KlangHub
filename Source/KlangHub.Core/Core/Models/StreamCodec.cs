namespace KlangHub.Core.Models
{
    public static class StreamCodec
    {
        public static bool IsWav(SupportedStreamFormat format)
        {
            switch (format)
            {
                case SupportedStreamFormat.Wav:
                case SupportedStreamFormat.Wav_16bit:
                case SupportedStreamFormat.Wav_24bit:
                case SupportedStreamFormat.Wav_32bit:
                    return true;
                default:
                    return false;
            }
        }

        public static bool IsMp3(SupportedStreamFormat format)
        {
            return format == SupportedStreamFormat.Mp3_128 || format == SupportedStreamFormat.Mp3_320;
        }

        public static bool IsFlac(SupportedStreamFormat format)
        {
            return format == SupportedStreamFormat.Flac;
        }

        public static bool IsLossless(SupportedStreamFormat format)
        {
            return IsWav(format) || IsFlac(format);
        }

        public static int WireBytesPerSecond(SupportedStreamFormat format, int sampleRate, int channels, int bitsPerSample)
        {
            if (format == SupportedStreamFormat.Mp3_128)
                return 128_000 / 8;
            if (format == SupportedStreamFormat.Mp3_320)
                return 320_000 / 8;
            if (!IsWav(format))
                return 0;

            if (sampleRate <= 0 || channels <= 0 || bitsPerSample <= 0)
                return 0;

            return sampleRate * channels * (bitsPerSample / 8);
        }

        public static string ContentType(SupportedStreamFormat format)
        {
            if (IsMp3(format))
                return "audio/mpeg";
            if (IsFlac(format))
                return "audio/flac";
            return "audio/wav";
        }
    }
}
