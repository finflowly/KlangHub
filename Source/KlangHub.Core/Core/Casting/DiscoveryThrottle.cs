using System;
using System.Collections.Generic;

namespace KlangHub.Core.Casting
{
    public sealed class DiscoveryThrottle
    {
        public static readonly TimeSpan DefaultQuietPeriod = TimeSpan.FromSeconds(30);

        private readonly TimeSpan quietPeriod;
        private readonly object sync = new();
        private readonly Dictionary<string, (long WhenMs, string Fingerprint)> seen = new(StringComparer.OrdinalIgnoreCase);

        public DiscoveryThrottle(TimeSpan? quietPeriod = null)
            => this.quietPeriod = quietPeriod ?? DefaultQuietPeriod;

        public bool ShouldAct(string? key, string? fingerprint)
            => ShouldAct(key, fingerprint, Environment.TickCount64);

        public bool ShouldAct(string? key, string? fingerprint, long nowMs)
        {
            if (string.IsNullOrEmpty(key))
                return true;

            lock (sync)
            {
                if (seen.TryGetValue(key!, out var last)
                    && string.Equals(last.Fingerprint, fingerprint ?? string.Empty, StringComparison.Ordinal)
                    && nowMs - last.WhenMs < (long)quietPeriod.TotalMilliseconds)
                    return false;

                seen[key!] = (nowMs, fingerprint ?? string.Empty);
                return true;
            }
        }

        public void ForgetAll()
        {
            lock (sync) { seen.Clear(); }
        }

        public void Forget(string? key)
        {
            if (string.IsNullOrEmpty(key)) return;
            lock (sync) { seen.Remove(key!); }
        }
    }
}
