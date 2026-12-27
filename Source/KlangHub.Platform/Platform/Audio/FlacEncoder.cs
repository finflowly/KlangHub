using System;
using CUETools.Codecs;
using CUETools.Codecs.FLAKE;

namespace KlangHub.Platform.Audio
{
    public sealed class FlacEncoder : IAudioEncoder
    {
        public const int DefaultCompressionLevel = 5;

        private readonly NonSeekableForwardingStream sink;
        private readonly FlakeWriter writer;
        private readonly AudioPCMConfig pcm;
        private readonly int blockAlign;
        private readonly ILogger logger;
        private bool disposed;

        public FlacEncoder(AudioFormat format, ILogger logger, int compressionLevel = DefaultCompressionLevel)
        {
            this.logger = logger;
            pcm = new AudioPCMConfig(format.BitsPerSample, format.Channels, format.SampleRate);
            blockAlign = pcm.BlockAlign;
            sink = new NonSeekableForwardingStream();
            writer = new FlakeWriter(null, sink, pcm) { CompressionLevel = compressionLevel };
        }

        public void Encode(byte[] pcmBytes)
        {
            if (pcmBytes == null || pcmBytes.Length == 0 || disposed)
                return;

            try
            {
                int frames = pcmBytes.Length / blockAlign;
                if (frames <= 0)
                    return;

                var buffer = new AudioBuffer(pcm, pcmBytes, frames);
                writer.Write(buffer);
            }
            catch (Exception ex)
            {
                logger.Log(ex, "FlacEncoder.Encode");
            }
        }

        public byte[] Read() => sink.Drain();

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            try
            {
                writer.Close();
            }
            catch (Exception ex)
            {
                logger.Log(ex, "FlacEncoder.Dispose");
            }
        }
    }
}
