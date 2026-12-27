using System;
using System.Text;
using System.Net.Sockets;
using NAudio.Wave;
using KlangHub.Streaming.Interfaces;
using KlangHub.Classes;
using KlangHub.Application;
using KlangHub.Communication;
using System.Diagnostics;
using System.Threading;

namespace KlangHub.Streaming
{
    public class StreamingConnection : IStreamingConnection
    {
        private Socket? Socket;
        private IDevice device = null!;
        private ILogger logger = null!;
        private readonly IAudioHeader audioHeader;
        private bool isAudioHeaderSent;
        private int reduceLagCounter = 0;
        public const int StreamBufferBytes = 10_000_000;

        private readonly Thread streamThread;
        private long bytesSent;

        private volatile bool disposed;

        private KlangHub.Core.Streaming.StreamHealth? health;
        private DateTime healthWindowStarted = DateTime.Now;
        private readonly DateTime startedAt = DateTime.Now;
        private BufferBlock bufferCaptured, bufferSend;
        readonly object bufferSwapSync = new();

        public StreamingConnection()
        {
            audioHeader = new AudioHeader();
            isAudioHeaderSent = false;
            bufferCaptured = new BufferBlock() { Data = new byte[StreamBufferBytes] };
            bufferSend = new BufferBlock() { Data = new byte[StreamBufferBytes] };

            streamThread = new Thread(StreamThread)
            {
                Name = "Stream Thread",
                IsBackground = true
            };
            streamThread.Start(new WeakReference<StreamingConnection>(this));
        }

        private static void StreamThread(object? param)
        {
            var thisRef = (WeakReference<StreamingConnection>)param!;
            try
            {
                while (true)
                {
                    if (!thisRef.TryGetTarget(out StreamingConnection? streamer) || streamer == null)
                    {
                        return;
                    }

                    if (streamer.disposed)
                        return;

                    streamer.SwapBuffer();
                    streamer.ReportDroppedAudio();

                    var count = streamer.bufferSend.Used;
                    if (count > 0)
                    {
                        streamer.bufferSend.Used = 0;

                        try
                        {
                            var sendStarted = Stopwatch.GetTimestamp();
                            streamer.Socket?.Send(streamer.bufferSend.Data, 0, count, SocketFlags.None);
                            streamer.bytesSent += count;
                            streamer.RecordSend(count, Stopwatch.GetElapsedTime(sendStarted));
                        }
                        catch (Exception ex)
                        {
                            var deviceState = streamer.device?.GetDeviceState();
                            if (deviceState == DeviceState.Playing ||
                                deviceState == DeviceState.Buffering ||
                                deviceState == DeviceState.Paused)
                            {
                                streamer.Dispose();
                                streamer.logger.Log(ex, $"[{streamer.device!.GetHost()}:{streamer.device.GetPort()}] Disconnected Send after {streamer.Carried()}");
                                streamer.device?.SetDeviceState(DeviceState.ConnectError);
                                streamer.device?.CloseConnection();

                                streamer.device?.ResumeAfterConnectionLoss();
                            }
                        }
                    }

                    streamer.ReportHealth();
                    Thread.Sleep(1);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.ToString());

                if (Debugger.IsAttached)
                {
                    Debugger.Break();
                }
            }
        }

        private void RecordSend(int count, TimeSpan blocked)
        {
            health ??= new KlangHub.Core.Streaming.StreamHealth(expectedBytesPerSecond);
            health.Sent(count, blocked);
        }

        private void ReportHealth()
        {
            if (health == null || disposed)
                return;

            var window = DateTime.Now - healthWindowStarted;
            if (window < TimeSpan.FromSeconds(1))
                return;

            healthWindowStarted = DateTime.Now;
            var line = health.Report(window);
            if (line != null && device != null)
                logger?.Log($"[{device.GetHost()}:{device.GetPort()}] {line}");
        }

        private volatile int expectedBytesPerSecond;

        private DateTime lastDropReport = DateTime.MinValue;
        private long pendingDroppedBytes;

        private void ReportDroppedAudio()
        {
            lock (bufferSwapSync)
                pendingDroppedBytes += bufferCaptured.TakeDroppedBytes() + bufferSend.TakeDroppedBytes();

            if (pendingDroppedBytes <= 0 || logger == null)
                return;

            var now = DateTime.Now;
            if ((now - lastDropReport).TotalSeconds < 5)
                return;

            var dropped = pendingDroppedBytes;
            pendingDroppedBytes = 0;
            lastDropReport = now;
            logger.Log($"Disconnected-risk: dropped {dropped} bytes of audio - the send buffer was full. " +
                       "With FLAC or MP3 this breaks the stream for the receiver.");
        }

        private void SwapBuffer()
        {
            lock (bufferSwapSync)
            {
                var tmp = bufferCaptured;
                bufferCaptured = bufferSend;
                bufferSend = tmp;
            }
        }

        public void SendData(byte[] dataToSend, AudioFormat format, int reduceLagThreshold, SupportedStreamFormat streamFormat)
        {
            if (dataToSend == null || dataToSend.Length == 0 || format == null)
                return;

            if (reduceLagThreshold < 1000 && StreamCodec.IsWav(streamFormat))
            {
                reduceLagCounter++;
                if (reduceLagCounter > reduceLagThreshold)
                {
                    reduceLagCounter = 0;
                    return;
                }
            }

            expectedBytesPerSecond = StreamCodec.WireBytesPerSecond(streamFormat, format.SampleRate, format.Channels, format.BitsPerSample);

            if (!isAudioHeaderSent)
            {
                isAudioHeaderSent = true;
                var header = audioHeader.GetStreamHeader(format, streamFormat);
                if (header.Length > 0)
                    Send(header);
            }

            Send(dataToSend);
        }

        public void Send(byte[] data)
        {
            if (!IsConnected() || device == null || logger == null)
                return;

            lock (bufferSwapSync)
            {
                var currentBuffer = bufferCaptured;
                currentBuffer.Add(data, data.Length);
            }
        }

        public void SendStartStreamingResponse(SupportedStreamFormat streamFormat)
        {
            var startStreamingResponse = Encoding.ASCII.GetBytes(GetStartStreamingResponse(streamFormat));
            Send(startStreamingResponse);
        }

        private static string GetStartStreamingResponse(SupportedStreamFormat streamFormat)
        {
            var contentType = StreamCodec.ContentType(streamFormat);
            var fileName = StreamCodec.IsMp3(streamFormat) ? "stream.mp3"
                : StreamCodec.IsFlac(streamFormat) ? "stream.flac"
                : "stream.wav";

            var httpStartStreamingReply = new StringBuilder();

            httpStartStreamingReply.Append("HTTP/1.0 200 OK\r\n");
            httpStartStreamingReply.Append($"Content-Disposition: inline; filename=\"{fileName}\"\r\n");
            httpStartStreamingReply.Append($"Content-Type: {contentType}\r\n");
            httpStartStreamingReply.Append("Connection: keep-alive\r\n");
            httpStartStreamingReply.Append("\r\n");

            return httpStartStreamingReply.ToString();
        }

        public bool IsConnected()
        {
            return Socket != null && Socket.Connected;
        }

        public void Dispose()
        {
            disposed = true;

            try
            {
                if (Socket != null)
                    Socket.LingerState = new LingerOption(true, 0);
            }
            catch (Exception)
            {
            }

            Socket?.Close();
            Socket?.Dispose();
            Socket = null;
        }

        public string Carried()
        {
            var seconds = (DateTime.Now - startedAt).TotalSeconds;
            var megabytes = bytesSent / (1024.0 * 1024.0);
            return $"{megabytes.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)} MB in " +
                   $"{seconds.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)} s";
        }

        public string GetRemoteEndPoint()
        {
            if (Socket == null)
                return string.Empty;

            try
            {
                return (Socket?.RemoteEndPoint?.ToString())!;
            }
            catch (Exception)
            {
            }

            return string.Empty;
        }

        public void SetDependencies(Socket socketIn, IDevice deviceIn, ILogger loggerIn)
        {
            device = deviceIn;
            logger = loggerIn;
            Socket = socketIn;
            Socket.SendTimeout = 10000;
        }
    }
}
