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
        private const int TriesPerPause = 5;
        private const int TriesPerCode = 20;
        private static readonly TimeSpan RestAfterGuessing = TimeSpan.FromSeconds(30);
        private static readonly TimeSpan StaysOpen = TimeSpan.FromMinutes(1);

        private readonly string file;
        private readonly Func<DateTime> now;
        private readonly object gate = new();
        private readonly HashSet<string> known;
        private sealed class Guesses
        {
            public int Wrong;
            public int Pauses;
            public DateTime ClosedUntil = DateTime.MinValue;
        }

        private readonly Dictionary<string, Guesses> guesses = new();
        private DateTime openUntil = DateTime.MinValue;
        private DateTime restingUntil = DateTime.MinValue;
        private int wrongForThisCode;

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

        public string? Pair(string code, string from = "")
        {
            string? token = null;
            var changed = false;
            lock (gate)
            {
                if (now() >= openUntil || now() < restingUntil)
                    return null;

                if (!guesses.TryGetValue(from, out var caller))
                    guesses[from] = caller = new Guesses();
                if (now() < caller.ClosedUntil)
                    return null;

                if (CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(code), Encoding.UTF8.GetBytes(Code)))
                {
                    token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
                    known.Add(Fingerprint(token));
                    guesses.Remove(from);
                    Save();
                    changed = true;
                }
                else
                {
                    if (++caller.Wrong >= TriesPerPause)
                    {
                        caller.Wrong = 0;
                        caller.ClosedUntil = now() + TimeSpan.FromMinutes(Math.Min(60, 1 << Math.Min(caller.Pauses++, 6)));
                    }

                    if (++wrongForThisCode >= TriesPerCode)
                    {
                        restingUntil = now() + RestAfterGuessing;
                        changed = true;
                    }
                }

                if (changed)
                {
                    Code = NewCode();
                    wrongForThisCode = 0;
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
