using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Core.Diagnostics;
using KlangHub.Streaming;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class StreamingRequestsListenerTests
    {
        private static async Task<(StreamingRequestsListener Listener, int Port)> Listening(Action<Socket, string> onRequest)
        {
            var listener = new StreamingRequestsListener();
            _ = Task.Factory.StartNew(
                () => listener.StartListening(IPAddress.Loopback, onRequest, Substitute.For<ILogger>()),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            for (var i = 0; i < 300; i++)
            {
                if (Uri.TryCreate(listener.GetStreamimgUrl(), UriKind.Absolute, out var url) && url.Port > 0)
                    return (listener, url.Port);
                await Task.Delay(10, TestContext.Current.CancellationToken);
            }

            throw new TimeoutException("the listener never opened a port");
        }

        private static async Task<bool> WasHungUpOn(TcpClient client, TimeSpan patience)
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            limit.CancelAfter(patience);
            try
            {
                return await client.GetStream().ReadAsync(new byte[1], limit.Token) == 0;
            }
            catch (OperationCanceledException)
            {
                return false;
            }
            catch (Exception)
            {
                return true;
            }
        }

        [Fact]
        public async Task An_endless_request_is_cut_off()
        {
            var (listener, port) = await Listening((_, _) => { });
            using (listener)
            using (var client = new TcpClient())
            {
                await client.ConnectAsync(IPAddress.Loopback, port, TestContext.Current.CancellationToken);
                try
                {
                    await client.GetStream().WriteAsync(new byte[64 * 1024], TestContext.Current.CancellationToken);
                }
                catch (Exception)
                {
                }

                Assert.True(await WasHungUpOn(client, TimeSpan.FromSeconds(3)));
                listener.StopListening();
            }
        }

        [Fact]
        public async Task A_caller_that_says_nothing_is_not_kept_forever()
        {
            var (listener, port) = await Listening((_, _) => { });
            using (listener)
            using (var client = new TcpClient())
            {
                await client.ConnectAsync(IPAddress.Loopback, port, TestContext.Current.CancellationToken);

                Assert.True(await WasHungUpOn(client, TimeSpan.FromSeconds(15)));
                listener.StopListening();
            }
        }

        [Fact]
        public async Task A_real_request_is_handed_over_and_stays_open()
        {
            var heard = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var (listener, port) = await Listening((_, request) => heard.TrySetResult(request));
            using (listener)
            using (var client = new TcpClient())
            {
                await client.ConnectAsync(IPAddress.Loopback, port, TestContext.Current.CancellationToken);
                await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\n\r\n"), TestContext.Current.CancellationToken);

                Assert.StartsWith("GET /", await heard.Task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken));
                Assert.False(await WasHungUpOn(client, TimeSpan.FromSeconds(12)));
                listener.StopListening();
            }
        }
    }
}
