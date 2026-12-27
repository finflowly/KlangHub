using System;
using System.Security.Cryptography;

namespace KlangHub.Core.Streaming
{
    public static class SessionSecret
    {
        public static string Value { get; } = Create();

        private static string Create()
        {
            var bytes = RandomNumberGenerator.GetBytes(16);
            return Convert.ToBase64String(bytes)
                          .Replace('+', '-')
                          .Replace('/', '_')
                          .TrimEnd('=');
        }

        public static bool Matches(string? candidate)
        {
            if (string.IsNullOrEmpty(candidate) || candidate.Length != Value.Length)
                return false;

            var difference = 0;
            for (var i = 0; i < Value.Length; i++)
                difference |= Value[i] ^ candidate[i];

            return difference == 0;
        }
    }
}
