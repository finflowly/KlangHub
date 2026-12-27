using System;

namespace KlangHub.Core.Audio
{
    public static class AudioLevel
    {
        private const float QuietestDb = -48f;

        public static float Peak(byte[] pcm, int bitsPerSample)
        {
            int size = bitsPerSample / 8;
            if (size is not (2 or 3 or 4) || pcm == null)
                return 0f;

            float highest = 0f;
            for (int i = 0; i + size <= pcm.Length; i += size)
            {
                int high = (sbyte)pcm[i + size - 1] << 8 | pcm[i + size - 2];
                highest = Math.Max(highest, Math.Abs(high / 32768f));
            }
            return Math.Min(1f, highest);
        }

        public static float ToHeight(float peak)
        {
            if (peak <= 0f)
                return 0f;

            float db = 20f * MathF.Log10(peak);
            return MathF.Pow(Math.Clamp((db - QuietestDb) / -QuietestDb, 0f, 1f), 1.6f);
        }
    }
}
