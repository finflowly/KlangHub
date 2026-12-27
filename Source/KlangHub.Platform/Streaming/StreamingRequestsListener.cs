using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using KlangHub.Streaming.Interfaces;

namespace KlangHub.Streaming
{
    public class StateObject
    {
        public Socket? workSocket = null;
        public const int bufferSize = 2048;
        public byte[] buffer = null!;
        public StringBuilder receiveBuffer = new StringBuilder();
    }

    public class StreamingRequestsListener : IStreamingRequestsListener, IDisposable
    {
        public ManualResetEvent allDone = new ManualResetEvent(false);
        private Action<Socket, string>? onConnectCallback;
        private Socket listener = null!;
        private string? ip;
        private int port;
        private ILogger logger = null!;

        public string GetStreamimgUrl()
        {
            return string.Format($"http://{ip}:{port}/");
        }

        public void StartListening(IPAddress ipAddress, Action<Socket, string> onConnectCallbackIn, ILogger loggerIn)
        {
            if (ipAddress == null || onConnectCallbackIn == null)
                return;

            logger = loggerIn;
            onConnectCallback = onConnectCallbackIn;

            try
            {
                var localEndPoint = new IPEndPoint(ipAddress, 0);
                listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

                listener.Bind(localEndPoint);
                listener.Listen(100);
                var endPoint = (IPEndPoint?)listener.LocalEndPoint;
                if (endPoint != null)
                {
                    ip = endPoint.Address?.ToString();
                    port = endPoint.Port;
                    Console.WriteLine(string.Format("Streaming from {0}:{1}", ip, port));

                    while (true)
                    {
                        allDone.Reset();
                        listener.BeginAccept(new AsyncCallback(AcceptCallback), listener);
                        allDone.WaitOne();
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Log(ex, "StreamingRequestsListener.StartListening");
            }
        }

        public void StopListening()
        {
            try
            {
                listener.Close();
            }
            catch (Exception)
            {
            }
        }

        private void AcceptCallback(IAsyncResult asyncResult)
        {
            if (asyncResult == null || asyncResult.AsyncState == null)
                return;

            try
            {
                allDone.Set();

                var listener = (Socket)asyncResult.AsyncState;
                var handlerSocket = listener.EndAccept(asyncResult);
                var state = new StateObject { workSocket = handlerSocket };

                state.buffer = new byte[StateObject.bufferSize];
                handlerSocket.BeginReceive(state.buffer, 0, StateObject.bufferSize, 0, new AsyncCallback(ReadCallback), state);
            }
            catch (Exception ex)
            {
                logger.Log(ex, "StreamingRequestsListener.AcceptCallback");
            }
        }

        private void ReadCallback(IAsyncResult asyncResult)
        {
            if (asyncResult == null || asyncResult.AsyncState == null || onConnectCallback == null)
                return;

            try
            {
                var state = (StateObject)asyncResult.AsyncState;
                var handlerSocket = state.workSocket!;

                var bytesRead = handlerSocket.EndReceive(asyncResult);
                if (bytesRead > 0)
                {
                    state.receiveBuffer.Append(Encoding.ASCII.GetString(state.buffer, 0, bytesRead));
                    if (state.receiveBuffer.ToString().IndexOf("\r\n\r\n") >= 0)
                    {
                        onConnectCallback?.Invoke(handlerSocket, state.receiveBuffer.ToString());
                    }
                    else
                    {
                        handlerSocket.BeginReceive(state.buffer, 0, StateObject.bufferSize, 0, new AsyncCallback(ReadCallback), state);
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Log(ex, "StreamingRequestsListener.ReadCallback");
            }
        }

        public void Dispose()
        {
            Dispose(true);
        }

        protected virtual void Dispose(bool cleanupAll)
        {
            allDone?.Dispose();
            listener?.Dispose();
        }
    }
}
