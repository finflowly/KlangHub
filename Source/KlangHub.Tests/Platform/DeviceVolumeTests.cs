using System;
using System.Reflection;
using KlangHub.Application;
using KlangHub.Communication;
using KlangHub.Communication.Classes;
using KlangHub.Communication.Interfaces;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Casting;
using KlangHub.Classes;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class DeviceVolumeTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 9, 5, 20, 0, 0, DateTimeKind.Utc);

        private static (Device device, IDeviceCommunication sent) ADevice(string controlType, float step, float level = 0.5f)
        {
            var device = new Device(Substitute.For<ILogger>(), Substitute.For<ICastHost>());

            var sent = Substitute.For<IDeviceCommunication>();
            typeof(Device)
                .GetField("deviceCommunication", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(device, sent);

            device.OnVolumeUpdate(new Volume { controlType = controlType, level = level, muted = false, stepInterval = step }, T0);
            sent.ClearReceivedCalls();
            return (device, sent);
        }

        [Fact]
        public void A_device_whose_volume_is_fixed_is_never_asked_to_change_it()
        {
            var (device, sent) = ADevice("fixed", step: 0f, level: 0.14f);

            device.VolumeSet(0.5f, T0.AddSeconds(1));

            sent.DidNotReceive().VolumeSet(Arg.Any<Volume>());
        }

        [Fact]
        public void A_device_that_can_change_its_volume_is_asked_to()
        {
            var (device, sent) = ADevice("attenuation", step: 0.05f);

            device.VolumeSet(0.5f, T0.AddSeconds(1));

            sent.Received(1).VolumeSet(Arg.Is<Volume>(v => VolumeLevel.Same(v.level, 0.5f)));
        }

        [Fact]
        public void The_level_sent_is_snapped_to_the_step_the_device_works_in()
        {
            var (device, sent) = ADevice("attenuation", step: 0.02f, level: 0f);

            device.VolumeSet(0.138f, T0.AddSeconds(1));

            sent.Received(1).VolumeSet(Arg.Is<Volume>(v => VolumeLevel.Same(v.level, 0.14f)));
        }

        [Fact]
        public void A_reported_level_a_rounding_error_away_is_taken_as_agreement()
        {
            var (device, _) = ADevice("attenuation", step: 0.02f, level: 0f);
            device.VolumeSet(0.14f, T0.AddSeconds(1));

            VolumeStatus? seen = null;
            device.VolumeChanged += (_, v) => seen = v;
            device.OnVolumeUpdate(
                new Volume { controlType = "attenuation", level = 0.13999999f, muted = false, stepInterval = 0.02f },
                T0.AddSeconds(2));

            Assert.NotNull(seen);
            Assert.True(VolumeLevel.Same(seen!.Value.Level, 0.14f));
            Assert.False(HasPending(device), "the device agreed - nothing should still be outstanding");
        }

        [Fact]
        public void A_device_that_keeps_disagreeing_is_eventually_believed()
        {
            var (device, _) = ADevice("attenuation", step: 0.05f, level: 0.2f);
            device.VolumeSet(0.8f, T0.AddSeconds(1));

            var stubborn = new Volume { controlType = "attenuation", level = 0.2f, muted = false, stepInterval = 0.05f };
            device.OnVolumeUpdate(stubborn, T0.AddSeconds(2));
            Assert.True(HasPending(device), "one disagreement is not yet a reason to give up");

            device.OnVolumeUpdate(stubborn, T0.AddSeconds(1) + Device.PendingVolumePatience.Add(TimeSpan.FromSeconds(1)));
            Assert.False(HasPending(device), "after the patience window the device's own level is the truth");
        }

        [Fact]
        public void Volume_up_and_down_move_by_the_step_the_device_reports()
        {
            var (device, sent) = ADevice("attenuation", step: 0.01f, level: 0.50f);

            device.VolumeUp(T0.AddSeconds(1));

            sent.Received(1).VolumeSet(Arg.Is<Volume>(v => VolumeLevel.Same(v.level, 0.51f)));
        }

        [Fact]
        public void A_fixed_device_reports_itself_as_fixed_to_the_card()
        {
            var (device, _) = ADevice("fixed", step: 0f, level: 0.14f);

            VolumeStatus? seen = null;
            device.VolumeChanged += (_, v) => seen = v;
            device.OnVolumeUpdate(new Volume { controlType = "fixed", level = 0.14f, muted = false, stepInterval = 0f }, T0.AddSeconds(1));

            Assert.NotNull(seen);
            Assert.True(seen!.Value.IsFixed);
        }

        private static bool HasPending(Device device)
            => typeof(Device).GetField("pendingVolume", BindingFlags.NonPublic | BindingFlags.Instance)!
                   .GetValue(device) is float;
    }
}
