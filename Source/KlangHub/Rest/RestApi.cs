using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Streaming;

namespace KlangHub.Rest
{
    public class RestApi : IDisposable
    {
        public ManualResetEvent allDone = new ManualResetEvent(false);
        private Action<Socket, string, IDevices, ILogger, Action>? onConnectCallback;
        private Socket listener = null!;
        private string? ip;
        private int port;
        private ILogger logger = null!;
        private IDevices devices = null!;
        private Action restartRecording = null!;

        public void StartListening(IPAddress ipAddress, Action<Socket, string, IDevices, ILogger, Action> onConnectCallbackIn, ILogger loggerIn, IDevices devicesIn, Action restartRecordingIn)
        {
            if (ipAddress == null || onConnectCallbackIn == null)
                return;

            logger = loggerIn;
            onConnectCallback = onConnectCallbackIn;
            devices = devicesIn;
            restartRecording = restartRecordingIn;

            try
            {
                var localEndPoint = new IPEndPoint(IPAddress.Loopback, 27272);
                listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);

                listener.Bind(localEndPoint);
                listener.Listen(100);
                var endPoint = (IPEndPoint?)listener.LocalEndPoint;
                if (endPoint != null)
                {
                    ip = endPoint.Address?.ToString();
                    port = endPoint.Port;
                    logger.Log(string.Format("RestApi from {0}:{1}", ip, port));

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
                logger.Log(ex, "RestApi.StartListening");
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

        private static readonly TimeSpan RequestPatience = TimeSpan.FromSeconds(10);

        private const int LargestSensibleRequest = 16 * 1024;

        private static string FirstLine(string request)
        {
            var end = request.IndexOfAny(new[] { '\r', '\n' });
            var line = end < 0 ? request : request[..end];
            return line.Length > 200 ? line[..200] : line;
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

                handlerSocket.ReceiveTimeout = (int)RequestPatience.TotalMilliseconds;
                handlerSocket.SendTimeout = (int)RequestPatience.TotalMilliseconds;

                var state = new StateObject { workSocket = handlerSocket };

                state.buffer = new byte[StateObject.bufferSize];
                handlerSocket.BeginReceive(state.buffer, 0, StateObject.bufferSize, 0, new AsyncCallback(ReadCallback), state);
            }
            catch (Exception ex)
            {
                logger.Log(ex, "RestApi.AcceptCallback");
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
                if (bytesRead <= 0)
                {
                    handlerSocket.Close();
                    return;
                }

                state.receiveBuffer.Append(Encoding.ASCII.GetString(state.buffer, 0, bytesRead));
                if (state.receiveBuffer.ToString().IndexOf("\r\n\r\n") >= 0)
                {
                    logger.Log($"RestApi: {FirstLine(state.receiveBuffer.ToString())}");
                    onConnectCallback?.Invoke(handlerSocket, state.receiveBuffer.ToString(), devices, logger, restartRecording);
                    handlerSocket.Close();
                }
                else if (state.receiveBuffer.Length > LargestSensibleRequest)
                {
                    handlerSocket.Close();
                }
                else
                {
                    handlerSocket.BeginReceive(state.buffer, 0, StateObject.bufferSize, 0, new AsyncCallback(ReadCallback), state);
                }
            }
            catch (Exception ex)
            {
                logger.Log(ex, "RestApi.ReadCallback");
                try { ((StateObject)asyncResult.AsyncState).workSocket?.Close(); } catch (Exception) { }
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
