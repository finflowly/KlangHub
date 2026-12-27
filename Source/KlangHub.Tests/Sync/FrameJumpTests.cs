using System;
using System.Collections.Generic;
using System.Linq;
using KlangHub.Core.Audio;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class FrameJumpTests
    {
        private static readonly AudioFormat Format = new(48000, 24, 2);

        private static byte[] Constant(int frames, int value)
        {
            var bytes = new byte[frames * 6];
            for (var i = 0; i < frames * 2; i++)
            {
                bytes[i * 3] = (byte)value;
                bytes[i * 3 + 1] = (byte)(value >> 8);
                bytes[i * 3 + 2] = (byte)(value >> 16);
            }

            return bytes;
        }

        private static int Sample(byte[] bytes, int frame)
            => (bytes[frame * 6] | bytes[frame * 6 + 1] << 8 | (sbyte)bytes[frame * 6 + 2] << 16);

        [Theory]
        [InlineData(24000)]
        [InlineData(-24000)]
        [InlineData(5)]
        [InlineData(-5)]
        public void The_length_changes_by_exactly_what_was_asked_for(int frames)
        {
            var jump = new FrameJump(Format);
            jump.Request(frames);
            var total = 0;
            for (var i = 0; i < 200; i++)
                total += jump.Process(Constant(480, 1_000_000)).Length / 6;

            Assert.Equal(0, jump.Pending);
            Assert.Equal(96_000 + frames, total);
        }

        [Fact]
        public void Without_a_request_the_block_is_handed_through_untouched()
        {
            var pcm = Constant(480, 7);
            Assert.Same(pcm, new FrameJump(Format).Process(pcm));
        }

        [Fact]
        public void The_music_fades_out_and_in_instead_of_being_cut()
        {
            var jump = new FrameJump(Format);
            jump.Request(2400);
            var output = new List<byte>();
            for (var i = 0; i < 20; i++)
                output.AddRange(jump.Process(Constant(333, 1_000_000)));

            var bytes = output.ToArray();
            var largest = Enumerable.Range(1, bytes.Length / 6 - 1)
                .Max(i => Math.Abs(Sample(bytes, i) - Sample(bytes, i - 1)));
            Assert.True(largest < 5000, "largest step " + largest);
            Assert.Contains(Enumerable.Range(0, bytes.Length / 6), i => Sample(bytes, i) == 0);
        }
    }
}
