using KlangHub.Core.Audio;
using KlangHub.Platform.Audio;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class CaptureOrderTests
    {
        private static readonly (string, AudioFlow)[] Present =
        {
            ("microphone", AudioFlow.Capture), ("tv", AudioFlow.Render), ("headphones", AudioFlow.Render)
        };

        [Fact]
        public void The_chosen_one_comes_first_and_then_the_standard()
            => Assert.Equal(new[] { "tv", "headphones" }, CaptureOrder.For(Present, "tv", "headphones"));

        [Fact]
        public void A_missing_output_is_never_replaced_by_a_microphone()
        {
            Assert.Equal(new[] { "headphones", "tv" }, CaptureOrder.For(Present, "gone", "headphones"));
            Assert.Empty(CaptureOrder.For(new[] { ("microphone", AudioFlow.Capture) }, "gone", null));
        }

        [Fact]
        public void Somebody_who_picks_an_input_gets_it()
            => Assert.Equal("microphone", CaptureOrder.For(Present, "microphone", "headphones")[0]);

        [Theory]
        [InlineData("tv", "tv", true, 0, false)]
        [InlineData("headphones", "tv", true, 0, true)]
        [InlineData("headphones", "tv", false, 0, false)]
        [InlineData("headphones", "tv", true, 5, false)]
        [InlineData("headphones", null, true, 0, false)]
        public void A_substitute_gives_way_when_the_chosen_one_is_back(string used, string? chosen, bool present, int tried, bool expected)
            => Assert.Equal(expected, CaptureOrder.ShouldReturn(used, chosen, present, tried));
    }
}
