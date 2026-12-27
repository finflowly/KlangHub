using System;
using System.Linq;
using System.Net.Sockets;
using KlangHub.Application.Interfaces;
using KlangHub.Classes;
using KlangHub.Core.Models;
using KlangHub.Platform.Audio;
using KlangHub.Streaming;

namespace KlangHub.Application.Orchestration
{
    public sealed class ChromecastAudioSink : IAudioSink
    {
        private readonly IDevices devices;
        private readonly ILogger logger;

        private const int trbLagMaximumValue = 1000;
        private int reduceLagThreshold = trbLagMaximumValue;
        private IAudioEncoder? encoder = null;

        private readonly object encoderSync = new();

        internal Func<SupportedStreamFormat, AudioFormat, IAudioEncoder>? EncoderFactory { get; set; }
        private volatile SupportedStreamFormat streamFormatSelected = RecommendedDefaults.StreamFormat;

        public ChromecastAudioSink(IDevices devicesIn, ILogger loggerIn)
        {
            devices = devicesIn;
            logger = loggerIn;
        }

        public SupportedStreamFormat StreamFormat => streamFormatSelected;

        public void Write(AudioFrame frame)
        {
            if (devices == null || frame == null)
                return;

            var formatIn = new AudioFormat(frame.SampleRate, frame.BitsPerSample, frame.Channels);
            var dataToSendIn = frame.Data;

            var format = streamFormatSelected;

            if (!StreamCodec.IsWav(format))
            {
                lock (encoderSync)
                {
                    if (encoder == null)
                    {
                        encoder = CreateEncoder(format, formatIn);
                    }
                    encoder.Encode(dataToSendIn);
                    dataToSendIn = encoder.Read();
                }
            }
            if (dataToSendIn.Length > 0)
            {
                devices.OnRecordingDataAvailable(dataToSendIn, formatIn, reduceLagThreshold, format);
            }
        }

        private IAudioEncoder CreateEncoder(SupportedStreamFormat format, AudioFormat formatIn)
        {
            if (EncoderFactory != null)
                return EncoderFactory(format, formatIn);

            return StreamCodec.IsFlac(format)
                ? new FlacEncoder(formatIn, logger)
                : new Mp3Encoder(formatIn, format, logger);
        }

        public void AcceptStreamingConnection(Socket socketIn, string httpRequestIn)
        {
            if (devices == null)
                return;

            if (ArtworkHttp.IsArtworkRequest(httpRequestIn))
            {
                ServeArtwork(socketIn);
                return;
            }

            logger.Log(string.Format("Connection added from {0}", socketIn.RemoteEndPoint));
            devices.AddStreamingConnection(socketIn, httpRequestIn, streamFormatSelected);
        }

        private void ServeArtwork(Socket socketIn)
        {
            try
            {
                var image = Platform.NowPlaying.CurrentCover.Bytes ?? ArtworkImage.Bytes;
                socketIn.SendTimeout = 10000;
                socketIn.Send(ArtworkHttp.BuildImageResponse(image));
            }
            catch (Exception ex)
            {
                logger.Log(ex, "ChromecastAudioSink.ServeArtwork");
            }
            finally
            {
                try { socketIn.Shutdown(SocketShutdown.Both); } catch (Exception) { }
                try { socketIn.Close(); } catch (Exception) { }
            }
        }

        public void SetStreamFormat(SupportedStreamFormat formatIn)
        {
            if (devices == null)
                return;

            if (formatIn != streamFormatSelected)
            {
                logger.Log($"Set stream format to {formatIn}");
                streamFormatSelected = formatIn;
                lock (encoderSync)
                {
                    encoder?.Dispose();
                    encoder = null;
                }

                devices.Stop();
                devices.Start();
            }
        }

        public void ClearEncoder()
        {
            lock (encoderSync)
                encoder = null;
        }

        public void SetLagThreshold(int lagThresholdIn) => reduceLagThreshold = lagThresholdIn;

        public void DisposeEncoder()
        {
            lock (encoderSync)
            {
                encoder?.Dispose();
                encoder = null;
            }
        }
    }
}
