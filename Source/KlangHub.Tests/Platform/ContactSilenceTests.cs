using System;
using KlangHub.Communication;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class ContactSilenceTests
    {
        private static readonly DateTime Now = new DateTime(2026, 9, 5, 18, 0, 0);

        [Fact]
        public void An_hour_of_silence_is_longer_than_fifteen_minutes()
        {
            Assert.True(ContactSilence.LongerThan(Now.AddHours(-1), Now, TimeSpan.FromMinutes(15)));
        }

        [Fact]
        public void Ninety_seconds_of_silence_is_longer_than_a_minute()
        {
            Assert.True(ContactSilence.LongerThan(Now.AddSeconds(-90), Now, TimeSpan.FromSeconds(60)));
        }

        [Fact]
        public void A_device_that_answered_a_moment_ago_is_not_silent()
        {
            Assert.False(ContactSilence.LongerThan(Now.AddSeconds(-3), Now, TimeSpan.FromSeconds(60)));
        }

        [Fact]
        public void A_device_that_has_never_answered_is_not_called_silent()
        {
            Assert.False(ContactSilence.LongerThan(DateTime.MinValue, Now, TimeSpan.FromSeconds(60)));
        }

        [Fact]
        public void A_clock_that_jumped_backwards_does_not_invent_silence()
        {
            Assert.False(ContactSilence.LongerThan(Now.AddMinutes(30), Now, TimeSpan.FromSeconds(60)));
        }
    }
}
