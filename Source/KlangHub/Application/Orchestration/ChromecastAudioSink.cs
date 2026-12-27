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
        private readonly RoomPlayout playout;

        internal Func<SupportedStreamFormat, AudioFormat, IAudioEncoder>? EncoderFactory
        {
            get => playout.EncoderFactory;
            set => playout.EncoderFactory = value;
        }

        internal Func<IDevice, SupportedStreamFormat?> FormatOverride { get; set; } = _ => null;

        internal RoomPlayout Playout => playout;

        private volatile SupportedStreamFormat streamFormatSelected = RecommendedDefaults.StreamFormat;

        public ChromecastAudioSink(IDevices devicesIn, ILogger loggerIn)
        {
            devices = devicesIn;
            logger = loggerIn;
            playout = new RoomPlayout(loggerIn);
        }

        public SupportedStreamFormat StreamFormat => streamFormatSelected;

        public void Write(AudioFrame frame)
        {
            if (devices == null || frame == null)
                return;

            playout.Write(frame, reduceLagThreshold);
        }

        public SupportedStreamFormat FormatFor(IDevice device) => FormatOverride(device) ?? streamFormatSelected;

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
            var device = devices.AddStreamingConnection(socketIn, httpRequestIn, FormatFor);
            if (device == null)
                return;

            playout.StartupSeconds = devices.ExtraBufferInSeconds + 2;
            playout.Join(device, FormatFor(device));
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
                devices.Stop();
                devices.Start();
            }
        }

        public void SetLagThreshold(int lagThresholdIn) => reduceLagThreshold = lagThresholdIn;

        public void DisposeEncoder() => playout.Dispose();
    }
}
