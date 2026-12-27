using System;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Communication;
using KlangHub.Core.Diagnostics;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Communication
{
    public class DeviceConnectionFirstMessageTests
    {
        private static X509Certificate2 ADeviceCertificate()
        {
            using var key = RSA.Create(2048);
            var request = new CertificateRequest("CN=device", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
            return X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pfx), null);
        }

        [Fact]
        public async Task The_message_that_opened_the_connection_is_sent_without_waiting_for_a_second_one()
        {
            var token = TestContext.Current.CancellationToken;
            using var certificate = ADeviceCertificate();
            var device = new TcpListener(IPAddress.Loopback, 0);
            device.Start();
            var port = ((IPEndPoint)device.LocalEndpoint).Port;

            var received = Task.Run(async () =>
            {
                using var socket = await device.AcceptTcpClientAsync(token);
                using var tls = new SslStream(socket.GetStream());
                await tls.AuthenticateAsServerAsync(certificate);
                var buffer = new byte[3];
                await tls.ReadExactlyAsync(buffer, token);
                return buffer;
            }, token);

            using var connection = new DeviceConnection(Substitute.For<ILogger>());
            connection.SetCallback(() => "127.0.0.1", () => port, (_, _) => { }, _ => { }, action => Task.Run(action));

            connection.SendMessage(new byte[] { 1, 2, 3 });

            Assert.Equal(new byte[] { 1, 2, 3 }, await received.WaitAsync(TimeSpan.FromSeconds(15), token));
            device.Stop();
        }
    }
}
