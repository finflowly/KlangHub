using System.IO;
using System.Text;
using KlangHub.Streaming.Interfaces;
using KlangHub.Classes;
using KlangHub.Platform.Audio;

namespace KlangHub.Streaming
{
    public class AudioHeader : IAudioHeader
    {
        public byte[] GetRiffHeader(AudioFormat format, uint dataSize = 0)
        {
            if (format == null)
                return new byte[0];

            uint chunkSize = dataSize;
            uint factChunkSize = 4;
            uint numberOfSamples = (uint)(dataSize * 8 / format.BitsPerSample / format.Channels);

            var riffHeaderStream = new MemoryStream();
            var writer = new BinaryWriter(riffHeaderStream, Encoding.UTF8);

            writer.Write(Encoding.UTF8.GetBytes("RIFF"));
            writer.Write(chunkSize);
            writer.Write(Encoding.UTF8.GetBytes("WAVE"));
            writer.Write(Encoding.UTF8.GetBytes("fmt "));
            format.ToWaveFormat().Serialize(writer);
            writer.Write(Encoding.UTF8.GetBytes("fact"));
            writer.Write(factChunkSize);
            writer.Write(numberOfSamples);
            writer.Write(Encoding.UTF8.GetBytes("data"));
            writer.Write(dataSize);

            return riffHeaderStream.ToArray();
        }

        public byte[] GetStreamHeader(AudioFormat format, SupportedStreamFormat streamFormat)
        {
            if (format == null || !StreamCodec.IsWav(streamFormat))
                return System.Array.Empty<byte>();

            return GetRiffHeader(format);
        }
    }
}
