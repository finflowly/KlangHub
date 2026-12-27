using KlangHub.Core.Audio;
using KlangHub.Core.Models;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class Flac16Tests
    {
        private static readonly AudioFormat Captured = new(48000, 24, 6);

        [Fact]
        public void It_is_flac_in_every_respect()
        {
            Assert.True(StreamCodec.IsFlac(SupportedStreamFormat.Flac_16bit));
            Assert.True(StreamCodec.IsLossless(SupportedStreamFormat.Flac_16bit));
            Assert.Equal("audio/flac", StreamCodec.ContentType(SupportedStreamFormat.Flac_16bit));
        }

        [Fact]
        public void What_goes_over_the_wire_follows_the_codec_and_not_the_capture()
        {
            Assert.Equal(new AudioFormat(48000, 16, 6), StreamCodec.WireFormat(SupportedStreamFormat.Flac_16bit, Captured));
            Assert.Equal(Captured, StreamCodec.WireFormat(SupportedStreamFormat.Flac, Captured));
            Assert.Equal(new AudioFormat(48000, 16, 2), StreamCodec.WireFormat(SupportedStreamFormat.Mp3_320, Captured));
            Assert.Equal(Captured, StreamCodec.WireFormat(SupportedStreamFormat.Wav_24bit, Captured));
        }

        [Fact]
        public void It_is_lighter_than_the_24_bit_stream()
        {
            var format = new AudioFormat(48000, 24, 2);
            Assert.True(StreamRate.BytesPerSecond(format, SupportedStreamFormat.Flac_16bit)
                        < StreamRate.BytesPerSecond(format, SupportedStreamFormat.Flac));
        }

        [Fact]
        public void Mp3_arrives_later_than_it_was_sent_because_the_codec_adds_silence()
        {
            Assert.Equal(1105 / 48000.0, StreamCodec.DelaySeconds(SupportedStreamFormat.Mp3_320, 48000), 9);
            Assert.Equal(0, StreamCodec.DelaySeconds(SupportedStreamFormat.Flac_16bit, 48000));
        }
    }
}
