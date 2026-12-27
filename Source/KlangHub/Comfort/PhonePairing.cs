using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace KlangHub.Comfort
{
    public sealed class PhonePairing
    {
        private const int TriesPerCode = 5;
        private static readonly TimeSpan StaysOpen = TimeSpan.FromMinutes(1);

        private readonly string file;
        private readonly Func<DateTime> now;
        private readonly object gate = new();
        private readonly HashSet<string> known;
        private int wrong;
        private int lockouts;
        private DateTime closedUntil = DateTime.MinValue;
        private DateTime openUntil = DateTime.MinValue;

        public PhonePairing(string fileIn, Func<DateTime>? nowIn = null)
        {
            file = fileIn;
            now = nowIn ?? (() => DateTime.UtcNow);
            known = Load();
            Code = NewCode();
        }

        public static string DefaultFile => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KlangHub", "phones.json");

        public string Code { get; private set; }

        public event Action? CodeChanged;

        public void KeepOpen()
        {
            lock (gate)
                openUntil = now() + StaysOpen;
        }

        public string? Pair(string code)
        {
            string? token = null;
            var changed = false;
            lock (gate)
            {
                if (now() < closedUntil || now() >= openUntil)
                    return null;

                if (CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(code), Encoding.UTF8.GetBytes(Code)))
                {
                    token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                    known.Add(Fingerprint(token));
                    lockouts = 0;
                    Save();
                    changed = true;
                }
                else if (++wrong >= TriesPerCode)
                {
                    closedUntil = now() + TimeSpan.FromMinutes(Math.Min(60, 1 << Math.Min(lockouts++, 6)));
                    changed = true;
                }

                if (changed)
                {
                    wrong = 0;
                    Code = NewCode();
                }
            }

            if (changed)
                CodeChanged?.Invoke();
            return token;
        }

        public bool Knows(string? token)
        {
            if (string.IsNullOrEmpty(token))
                return false;
            lock (gate)
                return known.Contains(Fingerprint(token));
        }

        public void ForgetAll()
        {
            lock (gate)
            {
                known.Clear();
                Save();
            }
        }

        private static string Fingerprint(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

        private static string NewCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

        private HashSet<string> Load()
        {
            try
            {
                return File.Exists(file) ? JsonSerializer.Deserialize<HashSet<string>>(File.ReadAllText(file)) ?? new() : new();
            }
            catch (JsonException)
            {
                return new();
            }
        }

        private void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(known));
        }
    }
}
