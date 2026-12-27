using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace KlangHub.Streaming
{
    public sealed class HttpRequestIntake
    {
        private const int LargestSensibleRequest = 16 * 1024;
        private const int MostWaitingCallers = 64;

        private static readonly TimeSpan RequestPatience = TimeSpan.FromSeconds(10);

        private readonly string name;
        private volatile Socket? listener;
        private volatile IPEndPoint? endPoint;
        private int waiting;

        public HttpRequestIntake(string nameIn)
        {
            name = nameIn;
        }

        public IPEndPoint? EndPoint => endPoint;

        public void Listen(IPEndPoint address, Action<Socket, string> onRequest, ILogger logger)
        {
            var own = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                own.Bind(address);
                own.Listen(100);
                endPoint = (IPEndPoint?)own.LocalEndPoint;
                listener = own;
                logger.Log($"{name}: listening on {endPoint}");
            }
            catch (Exception ex)
            {
                logger.Log(ex, $"{name}.Listen");
                own.Dispose();
                return;
            }

            while (ReferenceEquals(listener, own))
            {
                try
                {
                    var caller = own.Accept();
                    if (Interlocked.Increment(ref waiting) > MostWaitingCallers)
                    {
                        Interlocked.Decrement(ref waiting);
                        caller.Close();
                        continue;
                    }

                    _ = Receive(caller, onRequest, logger);
                }
                catch (Exception ex)
                {
                    if (!ReferenceEquals(listener, own))
                        return;

                    logger.Log(ex, $"{name}.Accept");
                    Thread.Sleep(100);
                }
            }
        }

        public void Stop()
        {
            var own = listener;
            listener = null;
            own?.Close();
        }

        private async Task Receive(Socket caller, Action<Socket, string> onRequest, ILogger logger)
        {
            string? request = null;
            try
            {
                request = await ReadHead(caller).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                logger.Log($"{name}: a caller never finished its request - hanging up.");
            }
            catch (Exception ex)
            {
                logger.Log(ex, $"{name}.Receive");
            }
            finally
            {
                Interlocked.Decrement(ref waiting);
            }

            if (request == null)
            {
                caller.Close();
                return;
            }

            try
            {
                onRequest(caller, request);
            }
            catch (Exception ex)
            {
                logger.Log(ex, $"{name}.OnRequest");
                caller.Close();
            }
        }

        private static async Task<string?> ReadHead(Socket caller)
        {
            using var deadline = new CancellationTokenSource(RequestPatience);
            var head = new StringBuilder();
            var buffer = new byte[2048];

            while (head.Length <= LargestSensibleRequest)
            {
                var count = await caller.ReceiveAsync(buffer, SocketFlags.None, deadline.Token).ConfigureAwait(false);
                if (count == 0)
                    return null;

                var from = Math.Max(0, head.Length - 3);
                head.Append(Encoding.ASCII.GetString(buffer, 0, count));
                if (head.ToString(from, head.Length - from).Contains("\r\n\r\n", StringComparison.Ordinal))
                    return head.ToString();
            }

            return null;
        }
    }
}
