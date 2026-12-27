using System.Collections.Generic;
using System.Reflection;
using KlangHub.Application;
using KlangHub.Communication;
using KlangHub.Communication.Classes;
using KlangHub.Core.Casting;
using KlangHub.Core.Diagnostics;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class MediaStatusVolumeTests
    {
        private static (DeviceCommunication comms, IDevice device) AConnectedDevice()
        {
            var comms = new DeviceCommunication(Substitute.For<ICastHost>(), Substitute.For<ILogger>());
            var device = Substitute.For<IDevice>();
            device.IsConnected().Returns(true);
            device.GetDeviceState().Returns(DeviceState.Playing);

            typeof(DeviceCommunication)
                .GetField("device", BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(comms, device);

            return (comms, device);
        }

        private static void Deliver(DeviceCommunication comms, MessageMediaStatus message)
            => typeof(DeviceCommunication)
                .GetMethod("OnReceiveMediaStatus", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(comms, new object[] { message });

        private static MessageMediaStatus AMediaStatus(Volume volume) => new()
        {
            requestId = 1,
            status = new List<MediaStatus>
            {
                new() { mediaSessionId = 2, playerState = "PLAYING", volume = volume }
            }
        };

        private static Volume TheMediaVolume() => new()
        {
            level = 1f,
            muted = false,
            controlType = null!,
            stepInterval = 0f
        };

        [Fact]
        public void The_media_volume_is_not_the_devices_volume_and_is_never_reported_as_one()
        {
            var (comms, device) = AConnectedDevice();

            Deliver(comms, AMediaStatus(TheMediaVolume()));

            device.DidNotReceive().OnVolumeUpdate(Arg.Any<Volume>());
        }

        [Fact]
        public void A_media_status_still_says_what_the_player_is_doing()
        {
            var (comms, device) = AConnectedDevice();

            Deliver(comms, AMediaStatus(TheMediaVolume()));

            device.Received().SetDeviceState(DeviceState.Playing, Arg.Any<string?>());
        }
    }
}
