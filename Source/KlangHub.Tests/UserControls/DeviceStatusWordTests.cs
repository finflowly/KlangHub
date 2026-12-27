using KlangHub.Core.Casting;
using KlangHub.UserControls;
using Xunit;

namespace KlangHub.Tests.UserControls
{
    public class DeviceStatusWordTests
    {
        private static string Connected => KlangHub.Properties.Strings.Card_Status_Connected_Text;

        [Fact]
        public void A_device_in_an_unknown_state_does_not_claim_to_be_connected()
        {
            Assert.NotEqual(Connected, DeviceControl.StatusWord(PlaybackState.Unknown));
        }

        [Fact]
        public void A_disconnected_device_does_not_claim_to_be_connected()
        {
            Assert.NotEqual(Connected, DeviceControl.StatusWord(PlaybackState.Disconnected));
        }

        [Fact]
        public void Unknown_and_disconnected_read_the_same()
        {
            Assert.Equal(DeviceControl.StatusWord(PlaybackState.Disconnected),
                         DeviceControl.StatusWord(PlaybackState.Unknown));
        }

        [Fact]
        public void A_device_that_is_connected_and_idle_says_connected()
        {
            Assert.Equal(Connected, DeviceControl.StatusWord(PlaybackState.Connected));
            Assert.Equal(Connected, DeviceControl.StatusWord(PlaybackState.Idle));
        }

        [Fact]
        public void Every_state_has_a_word_of_its_own_meaning()
        {
            foreach (PlaybackState state in System.Enum.GetValues<PlaybackState>())
            {
                var word = DeviceControl.StatusWord(state);
                Assert.False(string.IsNullOrWhiteSpace(word), $"{state} has no word");
                if (state != PlaybackState.Connected && state != PlaybackState.Idle)
                    Assert.NotEqual(Connected, word);
            }
        }
    }
}
