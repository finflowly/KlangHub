using System.Text;
using KlangHub.Core.Audio;
using KlangHub.Core.Models;
using KlangHub.Streaming;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class AudioHeaderTests
    {
        private static readonly AudioFormat Format = new AudioFormat(48000, 16, 2);

        [Theory]
        [InlineData(SupportedStreamFormat.Wav)]
        [InlineData(SupportedStreamFormat.Wav_16bit)]
        [InlineData(SupportedStreamFormat.Wav_24bit)]
        [InlineData(SupportedStreamFormat.Wav_32bit)]
        public void Wav_gets_a_riff_header(SupportedStreamFormat format)
        {
            var header = new AudioHeader().GetStreamHeader(Format, format);

            Assert.True(header.Length > 12);
            Assert.Equal("RIFF", Encoding.ASCII.GetString(header, 0, 4));
            Assert.Equal("WAVE", Encoding.ASCII.GetString(header, 8, 4));
        }

        [Theory]
        [InlineData(SupportedStreamFormat.Mp3_128)]
        [InlineData(SupportedStreamFormat.Mp3_320)]
        [InlineData(SupportedStreamFormat.Flac)]
        public void Self_describing_formats_get_nothing_in_front_of_them(SupportedStreamFormat format)
        {
            Assert.Empty(new AudioHeader().GetStreamHeader(Format, format));
        }

        [Fact]
        public void A_missing_format_never_produces_junk()
        {
            Assert.Empty(new AudioHeader().GetStreamHeader(null!, SupportedStreamFormat.Wav_16bit));
        }
    }
}
