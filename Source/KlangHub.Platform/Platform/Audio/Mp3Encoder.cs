using KlangHub.Classes;

namespace KlangHub.Platform.Audio
{
    public sealed class Mp3Encoder : IAudioEncoder
    {
        private readonly Mp3Stream inner;

        public Mp3Encoder(AudioFormat format, SupportedStreamFormat streamFormat, ILogger logger)
        {
            inner = new Mp3Stream(format.ToWaveFormat(), streamFormat, logger);
        }

        public void Encode(byte[] wav) => inner.Encode(wav);

        public byte[] Read() => inner.Read();

        public void Dispose() => inner.Dispose();
    }
}
