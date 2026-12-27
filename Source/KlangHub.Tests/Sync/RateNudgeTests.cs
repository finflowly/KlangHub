using System;
using System.Collections.Generic;
using System.Linq;
using KlangHub.Core.Audio;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class RateNudgeTests
    {
        private static readonly AudioFormat Format = new(48000, 16, 2);

        private static byte[] Sine(int frames, double hertz, int offset = 0)
        {
            var bytes = new byte[frames * 4];
            for (var i = 0; i < frames; i++)
            {
                var value = (short)(Math.Sin(2 * Math.PI * hertz * (i + offset) / 48000) * 12000);
                BitConverter.GetBytes(value).CopyTo(bytes, i * 4);
                BitConverter.GetBytes(value).CopyTo(bytes, i * 4 + 2);
            }

            return bytes;
        }

        private static byte[] Run(RateNudge nudge, byte[] pcm, int framesPerBlock)
        {
            var output = new List<byte>();
            for (var at = 0; at < pcm.Length; at += framesPerBlock * 4)
                output.AddRange(nudge.Process(pcm.AsSpan(at, Math.Min(framesPerBlock * 4, pcm.Length - at)).ToArray()));
            return output.ToArray();
        }

        [Fact]
        public void With_nothing_to_correct_the_music_is_handed_through_untouched()
        {
            var pcm = Sine(480, 1000);

            Assert.Same(pcm, new RateNudge(Format).Process(pcm));
        }

        [Theory]
        [InlineData(480)]
        [InlineData(-480)]
        [InlineData(37)]
        [InlineData(-1)]
        public void Exactly_the_requested_number_of_frames_is_added_or_removed(int frames)
        {
            var nudge = new RateNudge(Format);
            nudge.Request(frames);

            var input = Sine(480_000, 440);
            var output = Run(nudge, input, 441);

            Assert.Equal(0, nudge.Pending);
            Assert.Equal(input.Length / 4 + frames, output.Length / 4);
        }

        [Fact]
        public void After_the_correction_the_music_is_bit_exact_again()
        {
            var nudge = new RateNudge(Format);
            nudge.Request(96);
            var input = Sine(480_000, 440);

            var output = Run(nudge, input, 480);

            Assert.True(input.AsSpan(input.Length - 4000).SequenceEqual(output.AsSpan(output.Length - 4000)));
        }

        [Fact]
        public void The_correction_leaves_no_click_behind()
        {
            var nudge = new RateNudge(Format);
            nudge.Request(200);

            var output = Run(nudge, Sine(240_000, 1000), 480);

            var steps = Enumerable.Range(1, output.Length / 4 - 1)
                .Select(i => Math.Abs(BitConverter.ToInt16(output, i * 4) - BitConverter.ToInt16(output, (i - 1) * 4)))
                .Max();
            Assert.True(steps < 12000 * 2 * Math.PI * 1000 / 48000 * 1.05, "largest step " + steps);
        }

        [Fact]
        public void A_second_request_while_the_first_is_running_adds_up()
        {
            var nudge = new RateNudge(Format);
            nudge.Request(100);
            var first = nudge.Process(Sine(4800, 440));
            nudge.Request(-30);

            var rest = Run(nudge, Sine(480_000, 440, 4800), 480);

            Assert.Equal(484_800 + 70, (first.Length + rest.Length) / 4);
        }
    }
}
