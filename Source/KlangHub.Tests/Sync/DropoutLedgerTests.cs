using System;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class DropoutLedgerTests
    {
        private static readonly DateTime Noon = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void Only_the_time_that_music_played_counts()
        {
            var ledger = new DropoutLedger();
            ledger.Playing(true, Noon);
            ledger.Playing(false, Noon.AddHours(1));
            ledger.Playing(true, Noon.AddHours(5));

            Assert.Equal(TimeSpan.FromHours(2), ledger.Summary(Noon.AddHours(6)).Played);
        }

        [Fact]
        public void It_says_how_many_per_hour()
        {
            var ledger = new DropoutLedger();
            ledger.Playing(true, Noon);
            ledger.Dropped(Noon.AddMinutes(1));
            ledger.Dropped(Noon.AddMinutes(2));
            ledger.Dropped(Noon.AddMinutes(3));

            var summary = ledger.Summary(Noon.AddHours(2));

            Assert.Equal(3, summary.Count);
            Assert.Equal(1.5, summary.PerHour!.Value, 6);
        }

        [Fact]
        public void The_error_and_the_closed_connection_that_follows_are_one_dropout()
        {
            var ledger = new DropoutLedger();
            ledger.Playing(true, Noon);
            ledger.Dropped(Noon.AddMinutes(1));
            ledger.Dropped(Noon.AddMinutes(1).AddSeconds(4));

            Assert.Equal(1, ledger.Summary(Noon.AddHours(1)).Count);
        }

        [Fact]
        public void After_a_few_minutes_a_rate_would_be_a_guess()
        {
            var ledger = new DropoutLedger();
            ledger.Playing(true, Noon);
            ledger.Dropped(Noon);

            Assert.Null(ledger.Summary(Noon.AddMinutes(5)).PerHour);
        }
    }
}
