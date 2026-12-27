using System;
using KlangHub.Core.Audio;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class PcRoomReaderTests
    {
        private static readonly AudioFormat Format = new(8000, 24, 1);
        private double now = 100;
        private double? lag = 95;
        private int written;
        private readonly PcmTimeline timeline = new(30);

        private void Capture(double seconds)
        {
            var frames = (int)Math.Round(seconds * 8000);
            var pcm = new byte[frames * 3];
            for (var i = 0; i < frames; i++, written++)
            {
                pcm[i * 3] = (byte)written;
                pcm[i * 3 + 1] = (byte)(written >> 8);
                pcm[i * 3 + 2] = (byte)(written >> 16);
            }

            timeline.Append(pcm, Format);
        }

        private static int Frame(byte[] pcm, int i) => pcm[i * 3] | pcm[i * 3 + 1] << 8 | pcm[i * 3 + 2] << 16;

        private byte[] Step(PcRoomReader reader)
        {
            var target = new byte[80 * 3];
            reader.Read(target, 0.05);
            now += 0.01;
            Capture(0.01);
            return target;
        }

        [Fact]
        public void The_pc_plays_what_the_rooms_play_at_that_moment()
        {
            Capture(10);
            var reader = new PcRoomReader(() => timeline, Format, () => lag, () => now);

            var first = Step(reader);
            var second = Step(reader);

            Assert.Equal((int)Math.Round((100 + 0.05 - 95) * 8000), Frame(first, 0));
            Assert.Equal(Frame(first, 79) + 1, Frame(second, 0));
        }

        [Fact]
        public void A_small_drift_is_pulled_back_without_a_jump()
        {
            Capture(10);
            var reader = new PcRoomReader(() => timeline, Format, () => lag, () => now);
            Step(reader);
            lag += 0.05;

            var last = Array.Empty<byte>();
            for (var i = 0; i < 4000; i++)
                last = Step(reader);

            var ideal = (now - 0.01 + 0.05 - lag!.Value) * 8000;
            Assert.InRange(Frame(last, 0) - ideal, -100, 100);
        }

        [Fact]
        public void Without_a_playing_room_the_pc_stays_silent()
        {
            Capture(10);
            lag = null;
            var reader = new PcRoomReader(() => timeline, Format, () => lag, () => now);

            Assert.All(Step(reader), b => Assert.Equal(0, b));
        }
    }
}
