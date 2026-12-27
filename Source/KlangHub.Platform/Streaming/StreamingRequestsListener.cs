using System;
using System.Net;
using System.Net.Sockets;
using KlangHub.Streaming.Interfaces;

namespace KlangHub.Streaming
{
    public class StreamingRequestsListener : IStreamingRequestsListener, IDisposable
    {
        private readonly HttpRequestIntake intake = new HttpRequestIntake("StreamingRequestsListener");

        public string GetStreamimgUrl()
        {
            var endPoint = intake.EndPoint;
            return $"http://{endPoint?.Address}:{endPoint?.Port ?? 0}/";
        }

        public void StartListening(IPAddress ipAddress, Action<Socket, string> onConnectCallbackIn, ILogger loggerIn)
        {
            if (ipAddress == null || onConnectCallbackIn == null)
                return;

            intake.Listen(new IPEndPoint(ipAddress, 0), onConnectCallbackIn, loggerIn);
        }

        public void StopListening() => intake.Stop();

        public void Dispose() => intake.Stop();
    }
}
