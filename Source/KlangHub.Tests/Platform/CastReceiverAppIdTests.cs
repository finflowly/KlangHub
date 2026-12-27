using KlangHub.Communication;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class CastReceiverAppIdTests
    {
        private const string ExampleAppId = "A1B2C3D4";

        [Fact]
        public void No_id_configured_means_googles_default_receiver()
        {
            Assert.True(CastReceiver.Matches(string.Empty, ChromeCastMessages.DefaultReceiverAppId));
        }

        [Fact]
        public void A_configured_id_is_the_one_we_look_for()
        {
            Assert.True(CastReceiver.Matches("A1B2C3D4", "A1B2C3D4"));
        }

        [Fact]
        public void A_configured_id_no_longer_answers_to_the_default_receiver()
        {
            Assert.False(CastReceiver.Matches("A1B2C3D4", ChromeCastMessages.DefaultReceiverAppId));
        }

        [Theory]
        [InlineData("a1b2c3d4", "A1B2C3D4")]
        [InlineData("  A1B2C3D4  ", "A1B2C3D4")]
        public void Forgives_how_the_id_was_pasted(string configured, string reported)
        {
            Assert.True(CastReceiver.Matches(configured, reported));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void An_application_without_an_id_is_never_ours(string? reported)
        {
            Assert.False(CastReceiver.Matches("A1B2C3D4", reported));
        }
    }
}
