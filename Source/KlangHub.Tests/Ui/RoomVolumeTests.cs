using System;
using System.Linq;
using KlangHub.Classes;
using Xunit;

namespace KlangHub.Tests.Ui
{
    public class RoomVolumeTests
    {
        private static readonly int[] NoCaps = { 100, 100, 100 };

        [Fact]
        public void Scales_the_mix_instead_of_flattening_it()
        {
            int[] volumes = { 13, 11, 20 };
            Assert.Equal(15, RoomVolume.LevelOf(volumes));

            var doubled = RoomVolume.Scale(volumes, NoCaps, 30);

            Assert.Equal(new[] { 26, 22, 40 }, doubled);
            Assert.Equal(29, RoomVolume.LevelOf(doubled));
        }

        [Fact]
        public void Turning_a_room_down_keeps_the_same_shape()
        {
            int[] volumes = { 40, 20, 10 };
            var quieter = RoomVolume.Scale(volumes, NoCaps, 12);

            Assert.True(quieter[0] > quieter[1] && quieter[1] > quieter[2]);
            Assert.All(quieter, v => Assert.InRange(v, 0, 40));
        }

        [Fact]
        public void A_capped_speaker_stops_at_its_cap()
        {
            int[] volumes = { 20, 20 };
            int[] caps = { 100, 23 };

            var loud = RoomVolume.Scale(volumes, caps, 100);

            Assert.Equal(100, loud[0]);
            Assert.Equal(23, loud[1]);
        }

        [Fact]
        public void A_silent_room_simply_moves_to_the_target()
        {
            var lifted = RoomVolume.Scale(new[] { 0, 0, 0 }, NoCaps, 18);
            Assert.Equal(new[] { 18, 18, 18 }, lifted);
        }

        [Fact]
        public void A_single_silent_speaker_joins_the_room_rather_than_staying_at_zero()
        {
            var raised = RoomVolume.Scale(new[] { 20, 0 }, new[] { 100, 100 }, 30);
            Assert.Equal(60, raised[0]);
            Assert.Equal(30, raised[1]);
        }

        [Fact]
        public void Zero_means_zero_for_everyone()
        {
            var silent = RoomVolume.Scale(new[] { 40, 12, 7 }, NoCaps, 0);
            Assert.All(silent, v => Assert.Equal(0, v));
        }

        [Fact]
        public void Never_leaves_the_valid_range()
        {
            var high = RoomVolume.Scale(new[] { 90, 95 }, new[] { 100, 100 }, 100);
            Assert.All(high, v => Assert.InRange(v, 0, 100));
        }

        [Fact]
        public void An_empty_room_is_a_no_op()
        {
            Assert.Empty(RoomVolume.Scale(Array.Empty<int>(), Array.Empty<int>(), 50));
            Assert.Equal(0, RoomVolume.LevelOf(Array.Empty<int>()));
        }

        [Fact]
        public void Refuses_a_cap_list_that_does_not_match()
        {
            Assert.Throws<ArgumentException>(() => RoomVolume.Scale(new[] { 10, 20 }, new[] { 100 }, 50));
        }
    }
}
