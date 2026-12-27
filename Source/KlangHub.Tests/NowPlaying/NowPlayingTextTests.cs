using KlangHub.Core.NowPlaying;
using Xunit;

namespace KlangHub.Tests.NowPlaying
{
    public class NowPlayingTextTests
    {
        [Fact]
        public void Reads_the_common_single_line()
        {
            var track = NowPlayingText.Parse("Massive Attack - Teardrop");

            Assert.Equal("Massive Attack", track.Artist);
            Assert.Equal("Teardrop", track.Title);
        }

        [Fact]
        public void A_lone_line_without_a_separator_is_a_title()
        {
            var track = NowPlayingText.Parse("Teardrop");

            Assert.Equal("Teardrop", track.Title);
            Assert.Null(track.Artist);
        }

        [Fact]
        public void Splits_a_single_line_at_the_first_separator_only()
        {
            var track = NowPlayingText.Parse("U2 - Sunday Bloody Sunday - Live");

            Assert.Equal("U2", track.Artist);
            Assert.Equal("Sunday Bloody Sunday - Live", track.Title);
        }

        [Fact]
        public void A_hyphen_without_spaces_is_part_of_the_name()
        {
            var track = NowPlayingText.Parse("Jay-Z");

            Assert.Equal("Jay-Z", track.Title);
            Assert.Null(track.Artist);
        }

        [Fact]
        public void Reads_three_plain_lines_as_artist_title_album()
        {
            var track = NowPlayingText.Parse("Massive Attack\nTeardrop\nMezzanine");

            Assert.Equal("Massive Attack", track.Artist);
            Assert.Equal("Teardrop", track.Title);
            Assert.Equal("Mezzanine", track.Album);
        }

        [Theory]
        [InlineData("artist: Massive Attack\ntitle: Teardrop\nalbum: Mezzanine")]
        [InlineData("ARTIST=Massive Attack\nTITLE=Teardrop\nALBUM=Mezzanine")]
        [InlineData("$artist: Massive Attack\n$title: Teardrop\n$album: Mezzanine")]
        public void Reads_labelled_lines_however_they_are_written(string content)
        {
            var track = NowPlayingText.Parse(content);

            Assert.Equal("Massive Attack", track.Artist);
            Assert.Equal("Teardrop", track.Title);
            Assert.Equal("Mezzanine", track.Album);
        }

        [Fact]
        public void Labelled_lines_may_arrive_in_any_order_and_incomplete()
        {
            var track = NowPlayingText.Parse("title: Teardrop\nfile: D:\\Musik\\03.flac");

            Assert.Equal("Teardrop", track.Title);
            Assert.Equal("D:\\Musik\\03.flac", track.FilePath);
            Assert.Null(track.Artist);
        }

        [Fact]
        public void A_file_path_is_worth_having_on_its_own()
        {
            var track = NowPlayingText.Parse("file=D:\\Musik\\Massive Attack - Mezzanine\\03 Teardrop.flac");

            Assert.Equal("D:\\Musik\\Massive Attack - Mezzanine\\03 Teardrop.flac", track.FilePath);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\n\n\n")]
        public void Nothing_written_means_nothing_known(string content)
        {
            Assert.True(NowPlayingText.Parse(content).IsEmpty);
        }

        [Fact]
        public void An_unfilled_template_is_not_a_track()
        {
            Assert.True(NowPlayingText.Parse("$artist - $title").IsEmpty);
        }

        [Fact]
        public void Ignores_blank_lines_around_the_content()
        {
            var track = NowPlayingText.Parse("\r\n Massive Attack \r\n Teardrop \r\n\r\n");

            Assert.Equal("Massive Attack", track.Artist);
            Assert.Equal("Teardrop", track.Title);
        }

        [Fact]
        public void Two_plain_lines_are_artist_and_title()
        {
            var track = NowPlayingText.Parse("Massive Attack\nTeardrop");

            Assert.Equal("Massive Attack", track.Artist);
            Assert.Equal("Teardrop", track.Title);
            Assert.Null(track.Album);
        }
    }
}
