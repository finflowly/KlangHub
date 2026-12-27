using System;

namespace KlangHub.Core.Streaming
{
    public sealed record DropoutSummary(int Count, TimeSpan Played, double? PerHour);

    public sealed class DropoutLedger
    {
        private static readonly TimeSpan EnoughForARate = TimeSpan.FromMinutes(20);

        private readonly object gate = new();
        private TimeSpan played;
        private DateTime? playingSince;
        private static readonly TimeSpan OneEvent = TimeSpan.FromSeconds(10);
        private DateTime lastDrop = DateTime.MinValue;
        private int count;

        public void Playing(bool playing, DateTime now)
        {
            lock (gate)
            {
                if (playing)
                {
                    playingSince ??= now;
                }
                else if (playingSince != null)
                {
                    played += now - playingSince.Value;
                    playingSince = null;
                }
            }
        }

        public void Dropped(DateTime now)
        {
            lock (gate)
            {
                if (now - lastDrop < OneEvent)
                    return;

                lastDrop = now;
                count++;
            }
        }

        public DropoutSummary Summary(DateTime now)
        {
            lock (gate)
            {
                var total = played + (playingSince == null ? TimeSpan.Zero : now - playingSince.Value);
                return new DropoutSummary(count, total, total < EnoughForARate ? null : count / total.TotalHours);
            }
        }
    }
}
