using System;
using System.Net;
using System.Net.Sockets;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Streaming;

namespace KlangHub.Rest
{
    public class RestApi : IDisposable
    {
        private const int Port = 27272;

        private static readonly TimeSpan AnswerPatience = TimeSpan.FromSeconds(10);

        private readonly HttpRequestIntake intake = new HttpRequestIntake("RestApi");

        public void StartListening(Action<Socket, string, IDevices, ILogger, Action> onConnectCallback, ILogger logger, IDevices devices, Action restartRecording)
        {
            if (onConnectCallback == null)
                return;

            intake.Listen(new IPEndPoint(IPAddress.Loopback, Port), (socket, request) =>
            {
                using (socket)
                {
                    socket.SendTimeout = (int)AnswerPatience.TotalMilliseconds;
                    logger.Log($"RestApi: {FirstLine(request)}");
                    onConnectCallback(socket, request, devices, logger, restartRecording);
                }
            }, logger);
        }

        public void StopListening() => intake.Stop();

        public void Dispose() => intake.Stop();

        private static string FirstLine(string request)
        {
            var end = request.IndexOfAny(new[] { '\r', '\n' });
            var line = end < 0 ? request : request[..end];
            return line.Length > 200 ? line[..200] : line;
        }
    }
}
