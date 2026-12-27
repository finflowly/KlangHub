using System;

namespace KlangHub.Core.Casting
{
    public sealed class ReconnectGate
    {
        public static readonly TimeSpan DefaultQuietPeriod = TimeSpan.FromSeconds(20);

        private readonly TimeSpan quietPeriod;
        private readonly object sync = new();

        private long enteredAtMs = long.MinValue;
        private bool occupied;

        public ReconnectGate(TimeSpan? quietPeriod = null)
            => this.quietPeriod = quietPeriod ?? DefaultQuietPeriod;

        public bool TryEnter() => TryEnter(Environment.TickCount64);

        public bool TryEnter(long nowMs)
        {
            lock (sync)
            {
                if (occupied && nowMs - enteredAtMs < (long)quietPeriod.TotalMilliseconds)
                    return false;

                occupied = true;
                enteredAtMs = nowMs;
                return true;
            }
        }

        public void Leave()
        {
            lock (sync) { occupied = false; }
        }

        public void Reset() => Leave();
    }
}
