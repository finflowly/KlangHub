using System;
using System.IO;
using System.Text;
using KlangHub.Platform.NowPlaying;
using Xunit;

namespace KlangHub.Tests.NowPlaying
{
    public class NowPlayingFileReaderTests : IDisposable
    {
        private readonly string folder = Path.Combine(Path.GetTempPath(), "klanghub-nowplaying-" + Guid.NewGuid().ToString("N"));

        public NowPlayingFileReaderTests() => Directory.CreateDirectory(folder);

        public void Dispose()
        {
            try { Directory.Delete(folder, recursive: true); } catch {  }
        }

        private string WriteFile(string name, string content, Encoding encoding)
        {
            var path = Path.Combine(folder, name);
            File.WriteAllText(path, content, encoding);
            return path;
        }

        [Fact]
        public void Reads_utf8_without_a_byte_order_mark()
        {
            var path = WriteFile("np.txt", "Björk - Jóga", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            var track = NowPlayingFileReader.Read(path);

            Assert.Equal("Björk", track.Artist);
            Assert.Equal("Jóga", track.Title);
        }

        [Fact]
        public void Reads_utf8_with_a_byte_order_mark()
        {
            var path = WriteFile("np.txt", "Björk - Jóga", new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

            var track = NowPlayingFileReader.Read(path);

            Assert.Equal("Björk", track.Artist);
            Assert.Equal("Jóga", track.Title);
        }

        [Fact]
        public void Reads_utf16()
        {
            var path = WriteFile("np.txt", "Björk - Jóga", new UnicodeEncoding(bigEndian: false, byteOrderMark: true));

            var track = NowPlayingFileReader.Read(path);

            Assert.Equal("Björk", track.Artist);
            Assert.Equal("Jóga", track.Title);
        }

        [Fact]
        public void A_file_that_is_not_there_says_nothing()
        {
            var track = NowPlayingFileReader.Read(Path.Combine(folder, "does-not-exist.txt"));

            Assert.True(track.IsEmpty);
        }

        [Fact]
        public void An_empty_file_says_nothing()
        {
            var path = WriteFile("np.txt", string.Empty, Encoding.UTF8);

            Assert.True(NowPlayingFileReader.Read(path).IsEmpty);
        }

        [Fact]
        public void Reads_a_file_the_writer_still_has_open()
        {
            var path = WriteFile("np.txt", "Massive Attack - Teardrop", Encoding.UTF8);

            using var _ = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

            Assert.Equal("Teardrop", NowPlayingFileReader.Read(path).Title);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void No_path_says_nothing(string? path)
        {
            Assert.True(NowPlayingFileReader.Read(path).IsEmpty);
        }
    }
}
