using KlangHub.Core.Models;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class WireRateTests
    {
        [Fact]
        public void Uncompressed_audio_weighs_exactly_what_its_format_says()
        {
            Assert.Equal(192_000, StreamCodec.WireBytesPerSecond(SupportedStreamFormat.Wav_16bit, 48_000, 2, 16));
        }

        [Fact]
        public void A_constant_bitrate_mp3_weighs_its_bitrate_whatever_the_music()
        {
            Assert.Equal(16_000, StreamCodec.WireBytesPerSecond(SupportedStreamFormat.Mp3_128, 48_000, 2, 16));
            Assert.Equal(40_000, StreamCodec.WireBytesPerSecond(SupportedStreamFormat.Mp3_320, 48_000, 2, 16));
        }

        [Fact]
        public void Flac_has_no_knowable_rate()
        {
            Assert.Equal(0, StreamCodec.WireBytesPerSecond(SupportedStreamFormat.Flac, 48_000, 2, 24));
        }

        [Fact]
        public void An_incomplete_format_has_no_knowable_rate_either()
        {
            Assert.Equal(0, StreamCodec.WireBytesPerSecond(SupportedStreamFormat.Wav_16bit, 0, 2, 16));
            Assert.Equal(0, StreamCodec.WireBytesPerSecond(SupportedStreamFormat.Wav_16bit, 48_000, 0, 16));
            Assert.Equal(0, StreamCodec.WireBytesPerSecond(SupportedStreamFormat.Wav_16bit, 48_000, 2, 0));
        }
    }
}
