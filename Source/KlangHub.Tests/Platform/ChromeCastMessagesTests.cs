using KlangHub.Communication;
using KlangHub.Core.Casting;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class ChromeCastMessagesTests
    {
        private static CastMediaMetadata Meta(string contentType = "audio/flac") => new CastMediaMetadata
        {
            Title = "Wohnzimmer",
            Subtitle = "Live vom PC",
            Album = "KlangHub",
            ImageUrl = "http://192.168.1.5:8080/artwork.png",
            ContentType = contentType
        };

        [Theory]
        [InlineData("audio/wav")]
        [InlineData("audio/mpeg")]
        [InlineData("audio/flac")]
        public void GetLoadMessage_uses_the_supplied_content_type(string contentType)
        {
            var msg = new ChromeCastMessages().GetLoadMessage("http://192.168.1.5:8080/", "client-1", "web-1", 42, Meta(contentType), "token-for-a-test");

            Assert.Contains($"\"contentType\":\"{contentType}\"", msg.PayloadUtf8);
        }

        [Fact]
        public void GetLoadMessage_carries_music_track_metadata()
        {
            var msg = new ChromeCastMessages().GetLoadMessage("http://192.168.1.5:8080/", "client-1", "web-1", 7, Meta(), "token-for-a-test");

            var payload = msg.PayloadUtf8;
            Assert.Contains("\"metadataType\":3", payload);
            Assert.Contains("\"title\":\"Wohnzimmer\"", payload);
            Assert.Contains("\"artist\":\"Live vom PC\"", payload);
            Assert.Contains("\"albumName\":\"KlangHub\"", payload);
        }

        [Fact]
        public void GetLoadMessage_includes_the_artwork_image_url()
        {
            var msg = new ChromeCastMessages().GetLoadMessage("http://192.168.1.5:8080/", "client-1", "web-1", 7, Meta(), "token-for-a-test");

            var payload = msg.PayloadUtf8;
            Assert.Contains("\"url\":\"http://192.168.1.5:8080/artwork.png\"", payload);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void An_empty_id_still_launches_googles_default_receiver(string configured)
        {
            var messages = new ChromeCastMessages { ReceiverAppId = configured };

            var payload = messages.GetLaunchMessage(3).PayloadUtf8;

            Assert.Contains("\"appId\":\"CC1AD845\"", payload);
        }

        [Fact]
        public void A_configured_id_is_the_one_that_goes_out_in_the_launch()
        {
            var messages = new ChromeCastMessages { ReceiverAppId = "  a1b2c3d4  " };

            var payload = messages.GetLaunchMessage(3).PayloadUtf8;

            Assert.Contains("\"appId\":\"a1b2c3d4\"", payload);
        }
}
}
