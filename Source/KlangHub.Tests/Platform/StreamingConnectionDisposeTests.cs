using System;
using System.Reflection;
using System.Threading;
using KlangHub.Application;
using KlangHub.Communication;
using KlangHub.Core.Diagnostics;
using KlangHub.Streaming;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class StreamingConnectionDisposeTests
    {
        private static T Field<T>(StreamingConnection connection, string name)
            => (T)typeof(StreamingConnection)
                .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!
                .GetValue(connection)!;

        private static void SetField(StreamingConnection connection, string name, object? value)
            => typeof(StreamingConnection)
                .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(connection, value);

        private static void ReportHealth(StreamingConnection connection)
            => typeof(StreamingConnection)
                .GetMethod("ReportHealth", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(connection, null);

        private static (StreamingConnection connection, ILogger logger) AConnectionThatHasCarriedAudio()
        {
            var connection = new StreamingConnection();
            var logger = Substitute.For<ILogger>();
            var device = Substitute.For<IDevice>();
            device.GetHost().Returns("host");
            device.GetPort().Returns(8009);

            SetField(connection, "device", device);
            SetField(connection, "logger", logger);

            var health = new KlangHub.Core.Streaming.StreamHealth(0);
            health.Sent(4096, TimeSpan.Zero);
            health.Report(TimeSpan.FromSeconds(1));
            SetField(connection, "health", health);

            return (connection, logger);
        }

        private static void MakeAReportDue(StreamingConnection connection)
            => SetField(connection, "healthWindowStarted", DateTime.Now.AddSeconds(-1));

        [Fact]
        public void A_live_connection_that_has_gone_quiet_still_says_so()
        {
            var (connection, logger) = AConnectionThatHasCarriedAudio();

            MakeAReportDue(connection);
            ReportHealth(connection);

            logger.Received().Log(Arg.Is<string>(s => s.Contains("stream health")));
        }

        [Fact]
        public void A_disposed_connection_stops_reporting_on_a_stream_it_no_longer_carries()
        {
            var (connection, logger) = AConnectionThatHasCarriedAudio();

            connection.Dispose();

            MakeAReportDue(connection);
            ReportHealth(connection);

            logger.DidNotReceive().Log(Arg.Any<string>());
        }

        [Fact]
        public void A_disposed_connection_lets_its_send_thread_end()
        {
            var (connection, _) = AConnectionThatHasCarriedAudio();
            var thread = Field<Thread>(connection, "streamThread");

            connection.Dispose();

            Assert.True(thread.Join(TimeSpan.FromSeconds(5)),
                "the send thread was still running five seconds after the connection was disposed");
        }
    }
}
