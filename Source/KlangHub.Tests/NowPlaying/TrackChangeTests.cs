using System;
using KlangHub.Core.NowPlaying;
using Xunit;

namespace KlangHub.Tests.NowPlaying
{
    public class TrackChangeTests
    {
        [Fact]
        public void The_first_thing_we_learn_is_a_new_track()
        {
            var next = new NowPlayingTrack { Title = "Teardrop" };
            Assert.True(TrackChange.IsNewTrack(null, next));
        }

        [Fact]
        public void Knowing_nothing_at_all_is_not_a_track()
        {
            Assert.False(TrackChange.IsNewTrack(null, new NowPlayingTrack()));
        }

        [Fact]
        public void Learning_the_artist_of_a_known_title_is_the_same_track()
        {
            var before = new NowPlayingTrack { Title = "Teardrop" };
            var after = new NowPlayingTrack { Title = "Teardrop", Artist = "Massive Attack" };
            Assert.False(TrackChange.IsNewTrack(before, after));
        }

        [Fact]
        public void Learning_the_album_and_the_length_is_still_the_same_track()
        {
            var before = new NowPlayingTrack { Title = "Teardrop", Artist = "Massive Attack" };
            var after = before with { Album = "Mezzanine", Duration = TimeSpan.FromSeconds(330) };
            Assert.False(TrackChange.IsNewTrack(before, after));
        }

        [Fact]
        public void A_different_title_is_a_different_track()
        {
            var before = new NowPlayingTrack { Title = "Teardrop", Artist = "Massive Attack" };
            var after = new NowPlayingTrack { Title = "Angel", Artist = "Massive Attack" };
            Assert.True(TrackChange.IsNewTrack(before, after));
        }

        [Fact]
        public void A_different_artist_under_the_same_title_is_a_different_track()
        {
            var before = new NowPlayingTrack { Title = "Hurt", Artist = "Nine Inch Nails" };
            var after = new NowPlayingTrack { Title = "Hurt", Artist = "Johnny Cash" };
            Assert.True(TrackChange.IsNewTrack(before, after));
        }

        [Theory]
        [InlineData("Teardrop", "  teardrop  ")]
        [InlineData("Teardrop", "TEARDROP")]
        [InlineData("Massive  Attack", "Massive Attack")]
        public void Spelling_that_only_differs_in_case_or_spacing_is_the_same_track(string before, string after)
        {
            var a = new NowPlayingTrack { Title = before };
            var b = new NowPlayingTrack { Title = after };
            Assert.False(TrackChange.IsNewTrack(a, b));
        }

        [Fact]
        public void A_different_file_is_a_different_track_even_under_the_same_name()
        {
            var before = new NowPlayingTrack { Title = "Teardrop", FilePath = @"D:\Musik\studio\03.flac" };
            var after = new NowPlayingTrack { Title = "Teardrop", FilePath = @"D:\Musik\live\07.flac" };
            Assert.True(TrackChange.IsNewTrack(before, after));
        }

        [Fact]
        public void A_clearly_different_length_is_a_different_track()
        {
            var before = new NowPlayingTrack { Title = "Teardrop", Duration = TimeSpan.FromSeconds(330) };
            var after = new NowPlayingTrack { Title = "Teardrop", Duration = TimeSpan.FromSeconds(512) };
            Assert.True(TrackChange.IsNewTrack(before, after));
        }

        [Fact]
        public void A_length_that_only_wobbles_by_a_second_is_the_same_track()
        {
            var before = new NowPlayingTrack { Title = "Teardrop", Duration = TimeSpan.FromSeconds(330) };
            var after = new NowPlayingTrack { Title = "Teardrop", Duration = TimeSpan.FromMilliseconds(330400) };
            Assert.False(TrackChange.IsNewTrack(before, after));
        }

        [Fact]
        public void Forgetting_everything_is_not_a_new_track()
        {
            var before = new NowPlayingTrack { Title = "Teardrop", Artist = "Massive Attack" };
            Assert.False(TrackChange.IsNewTrack(before, new NowPlayingTrack()));
        }
    }
}
