using System;
using System.Security.Cryptography;

namespace KlangHub.Platform.NowPlaying
{
    public static class CurrentCover
    {
        private static byte[]? bytes;
        private static string fingerprint = string.Empty;
        private static readonly object gate = new();

        public static byte[]? Bytes
        {
            get { lock (gate) return bytes; }
        }

        public static string Fingerprint
        {
            get { lock (gate) return fingerprint; }
        }

        public static void Set(byte[]? cover)
        {
            lock (gate)
            {
                if (cover == null || cover.Length == 0)
                {
                    bytes = null;
                    fingerprint = string.Empty;
                    return;
                }

                bytes = cover;
                fingerprint = Convert.ToHexString(SHA256.HashData(cover), 0, 6).ToLowerInvariant();
            }
        }

        public static void Clear() => Set(null);
    }
}
