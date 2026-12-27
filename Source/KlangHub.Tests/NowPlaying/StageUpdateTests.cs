using System;
using KlangHub.Core.NowPlaying;
using Xunit;

namespace KlangHub.Tests.NowPlaying
{
    public class StageUpdateTests
    {
        [Fact]
        public void Carries_what_is_known_about_the_piece()
        {
            var update = StageUpdate.For(
                new NowPlayingTrack { Title = "Teardrop", Artist = "Massive Attack", Album = "Mezzanine" },
                zone: "Wohnzimmer", coverUrl: "http://host/artwork.png", isNewTrack: true);
            Assert.NotNull(update);

            Assert.Equal("Teardrop", update!.Title);
            Assert.Equal("Massive Attack", update!.Artist);
            Assert.Equal("Mezzanine", update!.Album);
            Assert.Equal("Wohnzimmer", update!.Zone);
            Assert.Equal("http://host/artwork.png", update!.Cover);
            Assert.True(update!.NewTrack);
        }

        [Fact]
        public void Says_nothing_about_fields_it_does_not_know()
        {
            var update = StageUpdate.For(new NowPlayingTrack { Title = "Teardrop" }, null, null, false);
            Assert.NotNull(update);

            Assert.Null(update!.Artist);
            Assert.Null(update!.Album);
            Assert.Null(update!.Zone);
            Assert.Null(update!.Cover);
        }

        [Fact]
        public void Builds_the_quality_mark_from_what_the_file_actually_said()
        {
            var update = StageUpdate.For(
                new NowPlayingTrack { Title = "Teardrop", Format = "FLAC", BitDepth = 24, SampleRate = 96000 },
                null, null, false);
            Assert.NotNull(update);

            Assert.Equal("FLAC · 24 Bit · 96 kHz", update!.Quality);
        }

        [Fact]
        public void Leaves_out_the_parts_of_the_quality_mark_it_cannot_prove()
        {
            var update = StageUpdate.For(
                new NowPlayingTrack { Title = "Teardrop", Format = "MP3" }, null, null, false);
            Assert.NotNull(update);

            Assert.Equal("MP3", update!.Quality);
        }

        [Fact]
        public void No_quality_mark_at_all_when_nothing_is_known()
        {
            var update = StageUpdate.For(new NowPlayingTrack { Title = "Teardrop" }, null, null, false);
            Assert.NotNull(update);

            Assert.Null(update!.Quality);
        }

        [Theory]
        [InlineData(44100, "44,1 kHz")]
        [InlineData(48000, "48 kHz")]
        [InlineData(96000, "96 kHz")]
        [InlineData(192000, "192 kHz")]
        public void Writes_sample_rates_the_way_a_listener_reads_them(int hertz, string expected)
        {
            var update = StageUpdate.For(
                new NowPlayingTrack { Title = "Teardrop", SampleRate = hertz }, null, null, false);
            Assert.NotNull(update);

            Assert.Equal(expected, update!.Quality);
        }

        [Fact]
        public void The_length_travels_only_when_it_is_real()
        {
            var known = StageUpdate.For(
                new NowPlayingTrack { Title = "Teardrop", Duration = TimeSpan.FromSeconds(330) }, null, null, false);
            var unknown = StageUpdate.For(new NowPlayingTrack { Title = "Teardrop" }, null, null, false);

            Assert.NotNull(known);
            Assert.NotNull(unknown);

            Assert.Equal(330, known!.Duration);
            Assert.Null(unknown!.Duration);
        }

        [Fact]
        public void An_empty_track_is_not_worth_sending()
        {
            Assert.Null(StageUpdate.For(new NowPlayingTrack(), "Wohnzimmer", null, false));
        }
    }
}
