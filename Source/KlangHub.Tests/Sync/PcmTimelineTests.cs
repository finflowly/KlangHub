using System.Linq;
using KlangHub.Core.Audio;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class PcmTimelineTests
    {
        private static readonly AudioFormat Format = new(1000, 16, 2);

        private static byte[] Frames(int first, int count)
        {
            var bytes = new byte[count * 4];
            for (var i = 0; i < count; i++)
                System.BitConverter.GetBytes(first + i).CopyTo(bytes, i * 4);
            return bytes;
        }

        private static int FrameAt(byte[] bytes, int index) => System.BitConverter.ToInt32(bytes, index * 4);

        [Fact]
        public void Every_frame_keeps_its_number_for_good()
        {
            var timeline = new PcmTimeline(seconds: 10);
            timeline.Append(Frames(0, 100), Format);
            timeline.Append(Frames(100, 100), Format);

            var part = timeline.Read(150, 20);

            Assert.Equal(200, timeline.End);
            Assert.Equal(20, part.Length / 4);
            Assert.Equal(150, FrameAt(part, 0));
            Assert.Equal(169, FrameAt(part, 19));
        }

        [Fact]
        public void Old_music_is_forgotten_but_the_numbering_goes_on()
        {
            var timeline = new PcmTimeline(seconds: 1);
            for (var i = 0; i < 50; i++)
                timeline.Append(Frames(i * 100, 100), Format);

            Assert.Equal(5000, timeline.End);
            Assert.InRange(timeline.Start, 3900, 4000);
            Assert.Equal(4500, FrameAt(timeline.Read(4500, 1), 0));
        }

        [Fact]
        public void Reading_across_the_seam_of_the_ring_is_seamless()
        {
            var timeline = new PcmTimeline(seconds: 1);
            for (var i = 0; i < 37; i++)
                timeline.Append(Frames(i * 70, 70), Format);

            var from = timeline.Start;
            var all = timeline.Read(from, (int)(timeline.End - from));

            Assert.Equal(Enumerable.Range((int)from, all.Length / 4),
                         Enumerable.Range(0, all.Length / 4).Select(i => FrameAt(all, i)));
        }

        [Fact]
        public void A_torn_frame_at_the_end_of_a_block_does_not_shift_everything_after_it()
        {
            var timeline = new PcmTimeline(seconds: 10);
            timeline.Append(Frames(0, 10).Concat(new byte[] { 9, 9, 9 }).ToArray(), Format);
            timeline.Append(Frames(10, 10), Format);

            Assert.Equal(20, timeline.End);
            Assert.Equal(10, FrameAt(timeline.Read(10, 1), 0));
        }

        [Fact]
        public void A_new_format_starts_a_new_epoch_and_drops_the_old_music()
        {
            var timeline = new PcmTimeline(seconds: 10);
            timeline.Append(Frames(0, 10), Format);
            var before = timeline.Epoch;

            timeline.Append(new byte[60], new AudioFormat(1000, 24, 2));

            Assert.NotEqual(before, timeline.Epoch);
            Assert.Equal(10, timeline.Start);
            Assert.Equal(20, timeline.End);
        }
    }
}
