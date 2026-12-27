using System;
using System.Security.Cryptography;

namespace KlangHub.Core.Casting
{
    public static class StageToken
    {
        public static string Create()
        {
            var bytes = RandomNumberGenerator.GetBytes(16);
            return Convert.ToBase64String(bytes)
                          .Replace('+', '-')
                          .Replace('/', '_')
                          .TrimEnd('=');
        }

        public static bool IsUsable(string? token) =>
            !string.IsNullOrWhiteSpace(token) && token!.Trim().Length >= ShortestUseful;

        public const int ShortestUseful = 8;
    }
}
