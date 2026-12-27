using System;
using KlangHub.Core.Audio;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class PcmConverterTests
    {
        private static byte[] Pack24(params int[] samples)
        {
            var bytes = new byte[samples.Length * 3];
            for (var i = 0; i < samples.Length; i++)
            {
                bytes[i * 3] = (byte)samples[i];
                bytes[i * 3 + 1] = (byte)(samples[i] >> 8);
                bytes[i * 3 + 2] = (byte)(samples[i] >> 16);
            }

            return bytes;
        }

        [Fact]
        public void The_same_format_is_handed_through_untouched()
        {
            var format = new AudioFormat(48000, 16, 2);
            var pcm = new byte[] { 1, 2, 3, 4 };

            Assert.Same(pcm, new PcmConverter(format, format).Convert(pcm));
        }

        [Fact]
        public void Sixteen_bit_music_inside_a_24_bit_capture_comes_out_bit_exact()
        {
            var converter = new PcmConverter(new AudioFormat(48000, 24, 2), new AudioFormat(48000, 16, 2));
            var samples = new[] { 0, 1 << 8, -1 << 8, 32767 << 8, -32768 << 8, 1234 << 8 };

            var result = converter.Convert(Pack24(samples));

            for (var i = 0; i < samples.Length; i++)
                Assert.Equal(samples[i] >> 8, BitConverter.ToInt16(result, i * 2));
        }

        [Fact]
        public void Real_24_bit_music_is_dithered_and_never_wraps_at_full_scale()
        {
            var converter = new PcmConverter(new AudioFormat(48000, 24, 2), new AudioFormat(48000, 16, 2));
            var loud = new int[2000];
            Array.Fill(loud, 0x7FFFFF);

            var result = converter.Convert(Pack24(loud));

            for (var i = 0; i < loud.Length; i++)
                Assert.InRange(BitConverter.ToInt16(result, i * 2), (short)32765, short.MaxValue);
        }

        [Fact]
        public void Dither_keeps_the_average_of_a_level_below_one_step()
        {
            var converter = new PcmConverter(new AudioFormat(48000, 24, 2), new AudioFormat(48000, 16, 2));
            var quiet = new int[200_000];
            Array.Fill(quiet, 64);

            var result = converter.Convert(Pack24(quiet));

            double sum = 0;
            for (var i = 0; i < quiet.Length; i++)
                sum += BitConverter.ToInt16(result, i * 2);
            Assert.InRange(sum / quiet.Length, 0.22, 0.28);
        }

        [Fact]
        public void Surround_is_folded_to_stereo_for_a_stereo_codec()
        {
            var converter = new PcmConverter(new AudioFormat(48000, 16, 6), new AudioFormat(48000, 16, 2));
            var frame = new byte[12];
            BitConverter.GetBytes((short)1000).CopyTo(frame, 0);
            BitConverter.GetBytes((short)-1000).CopyTo(frame, 2);

            var result = converter.Convert(frame);

            Assert.Equal(4, result.Length);
            Assert.True(BitConverter.ToInt16(result, 0) > 300);
            Assert.True(BitConverter.ToInt16(result, 2) < -300);
        }
    }
}
