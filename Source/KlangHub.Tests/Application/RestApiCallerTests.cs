using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using KlangHub.Application;
using KlangHub.Core.Diagnostics;
using KlangHub.Rest;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Application
{
    public class RestApiCallerTests
    {
        private static (string Answer, IDevice Device) Ask(string headers)
        {
            var device = Substitute.For<IDevice>();
            device.GetFriendlyName().Returns("Speaker");
            var devices = Substitute.For<IDevices>();
            devices.GetDeviceList().Returns(new List<IDevice> { device });

            using var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            listener.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            listener.Listen(1);
            using var caller = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            caller.ReceiveTimeout = 3000;
            caller.Connect(listener.LocalEndPoint!);
            using var accepted = listener.Accept();

            RestApiHandler.Process(accepted, "GET /volume/speaker/5 HTTP/1.1\r\n" + headers + "\r\n",
                devices, Substitute.For<ILogger>(), () => { }, null!);

            var buffer = new byte[4096];
            var read = caller.Receive(buffer);
            return (Encoding.UTF8.GetString(buffer, 0, read), device);
        }

        [Theory]
        [InlineData("Host: 127.0.0.1:27272\r\nSec-Fetch-Site: cross-site\r\n")]
        [InlineData("Host: 127.0.0.1:27272\r\nsec-fetch-site: same-site\r\n")]
        [InlineData("Host: 127.0.0.1:27272\r\nOrigin: https://example.com\r\n")]
        [InlineData("Host: 127.0.0.1:27272\r\nOrigin: null\r\n")]
        [InlineData("Host: 127.0.0.1:27272\r\nReferer: https://example.com/page\r\n")]
        [InlineData("Host: rebound.example.com:27272\r\n")]
        [InlineData("Host: 127.0.0.1.example.com\r\n")]
        public void A_web_page_cannot_reach_the_speakers(string headers)
        {
            var (answer, device) = Ask(headers);

            Assert.StartsWith("HTTP/1.1 403", answer);
            device.DidNotReceiveWithAnyArgs().VolumeSet(default);
        }

        [Theory]
        [InlineData("")]
        [InlineData("Host: 127.0.0.1:27272\r\n")]
        [InlineData("Host: localhost:27272\r\nUser-Agent: curl/8\r\n")]
        [InlineData("Host: [::1]:27272\r\n")]
        [InlineData("Host: 127.0.0.1:27272\r\nSec-Fetch-Site: none\r\n")]
        [InlineData("Host: localhost:27272\r\nOrigin: http://localhost:27272\r\nSec-Fetch-Site: same-origin\r\n")]
        public void A_script_or_an_address_typed_by_hand_still_works(string headers)
        {
            var (answer, device) = Ask(headers);

            Assert.DoesNotContain(" 403 ", answer);
            device.Received(1).VolumeSet(0.05f);
        }
    }
}
