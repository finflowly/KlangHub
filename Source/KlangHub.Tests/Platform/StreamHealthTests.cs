using System;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class StreamHealthTests
    {
        private const int ExpectedBytesPerSecond = 250_000;

        private const int RateUnknown = 0;

        [Fact]
        public void A_healthy_second_is_not_worth_a_word()
        {
            var health = new StreamHealth(ExpectedBytesPerSecond);
            health.Sent(ExpectedBytesPerSecond, TimeSpan.FromMilliseconds(4));

            Assert.Null(health.Report(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Says_so_when_a_send_blocked_for_a_long_time()
        {
            var health = new StreamHealth(ExpectedBytesPerSecond);
            health.Sent(ExpectedBytesPerSecond, TimeSpan.FromMilliseconds(900));

            var report = health.Report(TimeSpan.FromSeconds(1));

            Assert.NotNull(report);
            Assert.Contains("900", report);
        }

        [Fact]
        public void Says_so_when_far_less_went_out_than_the_music_needed()
        {
            var health = new StreamHealth(ExpectedBytesPerSecond);
            health.Sent(ExpectedBytesPerSecond / 2, TimeSpan.FromMilliseconds(3));

            var report = health.Report(TimeSpan.FromSeconds(1));

            Assert.NotNull(report);
            Assert.Contains("%", report);
        }

        [Fact]
        public void A_connection_that_has_never_carried_anything_says_nothing()
        {
            var health = new StreamHealth(ExpectedBytesPerSecond);

            Assert.Null(health.Report(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Music_that_stops_arriving_mid_stream_is_reported()
        {
            var health = new StreamHealth(ExpectedBytesPerSecond);
            health.Sent(ExpectedBytesPerSecond, TimeSpan.FromMilliseconds(4));
            health.Report(TimeSpan.FromSeconds(1));

            Assert.NotNull(health.Report(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void A_stream_with_no_knowable_rate_is_not_judged_by_its_size()
        {
            var health = new StreamHealth(RateUnknown);
            health.Sent(ExpectedBytesPerSecond / 3, TimeSpan.FromMilliseconds(4));

            Assert.Null(health.Report(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void A_blocked_send_is_reported_even_when_the_rate_is_unknown()
        {
            var health = new StreamHealth(RateUnknown);
            health.Sent(1000, TimeSpan.FromMilliseconds(900));

            var report = health.Report(TimeSpan.FromSeconds(1));

            Assert.NotNull(report);
            Assert.Contains("900", report);
            Assert.DoesNotContain("%", report);
        }

        [Fact]
        public void Music_that_stops_arriving_is_reported_even_when_the_rate_is_unknown()
        {
            var health = new StreamHealth(RateUnknown);
            health.Sent(50_000, TimeSpan.FromMilliseconds(4));
            health.Report(TimeSpan.FromSeconds(1));

            Assert.NotNull(health.Report(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Small_wobbles_are_not_worth_reporting()
        {
            var health = new StreamHealth(ExpectedBytesPerSecond);
            health.Sent((int)(ExpectedBytesPerSecond * 0.93), TimeSpan.FromMilliseconds(6));

            Assert.Null(health.Report(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Starts_over_after_every_report()
        {
            var health = new StreamHealth(ExpectedBytesPerSecond);
            health.Sent(0, TimeSpan.FromMilliseconds(900));
            health.Report(TimeSpan.FromSeconds(1));

            health.Sent(ExpectedBytesPerSecond, TimeSpan.FromMilliseconds(4));

            Assert.Null(health.Report(TimeSpan.FromSeconds(1)));
        }

        [Fact]
        public void Names_the_longest_single_send_not_the_total()
        {
            var health = new StreamHealth(ExpectedBytesPerSecond);
            for (var i = 0; i < 10; i++)
                health.Sent(ExpectedBytesPerSecond / 10, TimeSpan.FromMilliseconds(40));

            Assert.Null(health.Report(TimeSpan.FromSeconds(1)));
        }
    }
}
