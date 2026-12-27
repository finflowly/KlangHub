using System;
using KlangHub.Application;
using KlangHub.Core.Casting;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class DeviceReconnectGateTests
    {
        private static BackoffPolicy NoJitter() =>
            new BackoffPolicy(baseSeconds: 15, maxSeconds: 60, jitterSeconds: 0, jitter: () => 0);

        private static readonly DateTime T0 = new DateTime(2026, 7, 5, 13, 0, 0, DateTimeKind.Utc);

        [Fact]
        public void Healthy_device_always_polls_and_keeps_backoff_reset()
        {
            var backoff = NoJitter();
            var next = T0.AddSeconds(999);

            Assert.True(Device.ShouldRunPoll(false, T0, ref next, backoff));
            Assert.Equal(DateTime.MinValue, next);
        }

        [Fact]
        public void ConnectError_polls_then_skips_within_the_window_then_polls_after_the_delay()
        {
            var backoff = NoJitter();
            var next = DateTime.MinValue;

            Assert.True(Device.ShouldRunPoll(true, T0, ref next, backoff));
            Assert.Equal(T0.AddSeconds(15), next);

            Assert.False(Device.ShouldRunPoll(true, T0.AddSeconds(5), ref next, backoff));
            Assert.False(Device.ShouldRunPoll(true, T0.AddSeconds(14), ref next, backoff));

            var t1 = T0.AddSeconds(15);
            Assert.True(Device.ShouldRunPoll(true, t1, ref next, backoff));
            Assert.Equal(t1.AddSeconds(30), next);
        }

        [Fact]
        public void Recovery_resets_the_cadence_to_base()
        {
            var backoff = NoJitter();
            var next = DateTime.MinValue;

            Device.ShouldRunPoll(true, T0, ref next, backoff);
            Device.ShouldRunPoll(true, T0.AddSeconds(15), ref next, backoff);

            Assert.True(Device.ShouldRunPoll(false, T0.AddSeconds(50), ref next, backoff));

            var t1 = T0.AddSeconds(60);
            Assert.True(Device.ShouldRunPoll(true, t1, ref next, backoff));
            Assert.Equal(t1.AddSeconds(15), next);
        }
    }
}
