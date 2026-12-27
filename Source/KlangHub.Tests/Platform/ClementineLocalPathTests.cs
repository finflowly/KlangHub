using KlangHub.Platform.Clementine;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class ClementineLocalPathTests
    {
        [Fact]
        public void A_local_file_becomes_a_local_path()
            => Assert.Equal(@"D:\Musik\Aquanote\03 Nowhere.flac",
                            ClementineSong.LocalPath("file:///D:/Musik/Aquanote/03%20Nowhere.flac"));

        [Fact]
        public void A_path_on_another_machine_is_refused()
        {
            Assert.Null(ClementineSong.LocalPath("file://somewhere-else/share/x.flac"));
            Assert.Null(ClementineSong.LocalPath(@"\\somewhere-else\share\x.flac"));
        }

        [Theory]
        [InlineData("http://stream.example.invalid/live")]
        [InlineData("https://stream.example.invalid/live")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("not a url at all")]
        public void Anything_that_is_not_a_local_file_yields_nothing(string? url)
            => Assert.Null(ClementineSong.LocalPath(url));
    }
}
