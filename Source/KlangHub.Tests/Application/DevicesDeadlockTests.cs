using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Communication;
using KlangHub.Core.NowPlaying;
using KlangHub.Discover;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Application
{
    public class DevicesDeadlockTests
    {
        private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

        private static Devices ReadyDevices()
        {
            var devices = new Devices(new Logger());
            devices.SetDependencies(Substitute.For<IMainForm>(), Substitute.For<IApplicationLogic>());
            devices.SetIgnoreIpAddresses(string.Empty);
            return devices;
        }

        private static DiscoveredDevice Speaker(string id = "speaker-1") => new()
        {
            Id = id,
            Name = "Speaker",
            IPAddress = "192.0.2.10",
            Port = 8009,
            Protocol = string.Empty,
            AddedByDeviceInfo = true
        };

        private static bool TheWindowCanStillTalkToTheList(Devices devices)
            => Task.Run(() => devices.SendStageUpdate(new StageUpdate())).Wait(Patience);

        [Fact]
        public void Announcing_a_new_device_never_holds_the_list_while_the_window_answers()
        {
            var devices = ReadyDevices();
            var announced = false;
            var free = false;
            devices.SetCallback(_ =>
            {
                announced = true;
                free = TheWindowCanStillTalkToTheList(devices);
            });

            devices.OnDeviceAvailable(Speaker());

            Assert.True(announced);
            Assert.True(free, "the device list stayed locked while the window was being told about the device");
        }

        [Fact]
        public void Announcing_a_removed_device_never_holds_the_list_while_the_window_answers()
        {
            var devices = ReadyDevices();
            IDevice? added = null;
            devices.SetCallback(d => added = d);
            devices.OnDeviceAvailable(Speaker());
            ((Device)added!).SetDeviceState(DeviceState.Disposed);

            var removed = false;
            var free = false;
            devices.SetRemoveCallback(_ =>
            {
                removed = true;
                free = TheWindowCanStillTalkToTheList(devices);
            });

            devices.OnGetStatus();

            Assert.True(removed);
            Assert.True(free, "the device list stayed locked while the window was being told about the removal");
        }

        [Fact]
        public void The_same_device_found_twice_is_announced_once()
        {
            var devices = ReadyDevices();
            var announced = 0;
            devices.SetCallback(_ => Interlocked.Increment(ref announced));

            Parallel.For(0, 8, _ => devices.OnDeviceAvailable(Speaker()));

            Assert.Equal(1, announced);
        }

        [Fact]
        public void A_caller_no_device_claims_is_hung_up_on()
        {
            using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            listener.Listen(1);
            using var stranger = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            stranger.Connect(listener.LocalEndPoint!);
            using var accepted = listener.Accept();

            ReadyDevices().AddStreamingConnection(accepted, "GET / HTTP/1.1\r\n\r\n", _ => default);

            stranger.ReceiveTimeout = 2000;
            Assert.Equal(0, stranger.Receive(new byte[1]));
        }
    }
}
