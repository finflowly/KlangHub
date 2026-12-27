using System;
using KlangHub.Communication;
using KlangHub.Core.Casting;
using KlangHub.Core.NowPlaying;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class StageMessageTests
    {
        private const string Namespace = "urn:x-cast:de.klanghub.stage";

        private const string Token = "tOkEn-for-a-test-0123";

        [Fact]
        public void A_track_message_travels_on_our_own_namespace()
        {
            var msg = new ChromeCastMessages().GetStageTrackMessage(
                StageUpdate.For(new NowPlayingTrack { Title = "Teardrop" }, null, null, true)!, "client-1", "web-1", Token);

            Assert.Equal(Namespace, msg.Namespace);
        }

        [Fact]
        public void A_track_message_carries_the_piece()
        {
            var update = StageUpdate.For(
                new NowPlayingTrack { Title = "Teardrop", Artist = "Massive Attack", Album = "Mezzanine" },
                "Wohnzimmer", "http://host/artwork.png", true)!;

            var payload = new ChromeCastMessages().GetStageTrackMessage(update, "client-1", "web-1", Token).PayloadUtf8;

            Assert.Contains("\"type\":\"track\"", payload);
            Assert.Contains("\"title\":\"Teardrop\"", payload);
            Assert.Contains("\"artist\":\"Massive Attack\"", payload);
            Assert.Contains("\"album\":\"Mezzanine\"", payload);
            Assert.Contains("\"zone\":\"Wohnzimmer\"", payload);
            Assert.Contains("\"newTrack\":true", payload);
        }

        [Fact]
        public void Fields_we_do_not_know_are_left_out_entirely()
        {
            var update = StageUpdate.For(new NowPlayingTrack { Title = "Teardrop" }, null, null, false)!;

            var payload = new ChromeCastMessages().GetStageTrackMessage(update, "client-1", "web-1", Token).PayloadUtf8;

            Assert.DoesNotContain("artist", payload);
            Assert.DoesNotContain("album", payload);
            Assert.DoesNotContain("null", payload);
        }

        [Fact]
        public void A_position_message_is_small_because_it_is_sent_often()
        {
            var payload = new ChromeCastMessages().GetStagePositionMessage(134.5, 330, "client-1", "web-1", Token).PayloadUtf8;

            Assert.Contains("\"type\":\"position\"", payload);
            Assert.Contains("134.5", payload);
            Assert.Contains("330", payload);
            Assert.DoesNotContain("title", payload);
        }

        [Fact]
        public void A_state_message_says_only_whether_it_is_playing()
        {
            var payload = new ChromeCastMessages().GetStageStateMessage(false, "client-1", "web-1", Token).PayloadUtf8;

            Assert.Contains("\"type\":\"state\"", payload);
            Assert.Contains("\"playing\":false", payload);
        }

        [Fact]
        public void Stage_messages_go_to_the_receiver_application_not_the_platform()
        {
            var msg = new ChromeCastMessages().GetStageStateMessage(true, "client-8123", "web-42", Token);

            Assert.Equal("client-8123", msg.SourceId);
            Assert.Equal("web-42", msg.DestinationId);
        }

        [Theory]
        [InlineData("track")]
        [InlineData("position")]
        [InlineData("state")]
        public void Every_stage_message_carries_the_session_token(string kind)
        {
            var messages = new ChromeCastMessages();
            var payload = kind switch
            {
                "track" => messages.GetStageTrackMessage(
                    StageUpdate.For(new NowPlayingTrack { Title = "Teardrop" }, null, null, true)!,
                    "client-1", "web-1", Token).PayloadUtf8,
                "position" => messages.GetStagePositionMessage(12, 330, "client-1", "web-1", Token).PayloadUtf8,
                _ => messages.GetStageStateMessage(true, "client-1", "web-1", Token).PayloadUtf8
            };

            Assert.Contains("\"token\":\"" + Token + "\"", payload);
        }

        [Fact]
        public void A_stage_message_without_a_token_is_never_built()
        {
            var messages = new ChromeCastMessages();
            var update = StageUpdate.For(new NowPlayingTrack { Title = "Teardrop" }, null, null, true)!;

            Assert.Throws<ArgumentException>(() => messages.GetStageTrackMessage(update, "client-1", "web-1", ""));
            Assert.Throws<ArgumentException>(() => messages.GetStagePositionMessage(1, 2, "client-1", "web-1", null!));
            Assert.Throws<ArgumentException>(() => messages.GetStageStateMessage(true, "client-1", "web-1", "  "));
        }

        [Fact]
        public void The_load_hands_the_receiver_the_token_it_will_have_to_see()
        {
            var meta = new KlangHub.Core.Casting.CastMediaMetadata
            {
                Title = "KlangHub",
                Subtitle = "",
                Album = "KlangHub",
                ImageUrl = "http://192.168.1.5:8080/artwork.png",
                ContentType = "audio/mpeg"
            };

            var payload = new ChromeCastMessages()
                .GetLoadMessage("http://192.168.1.5:8080/", "client-1", "web-1", 7, meta, Token).PayloadUtf8;

            using var load = System.Text.Json.JsonDocument.Parse(payload);
            Assert.Equal(Token, load.RootElement.GetProperty("customData").GetProperty("stageToken").GetString());
        }

        [Fact]
        public void The_token_is_not_part_of_the_media_every_sender_is_told_about()
        {
            var meta = new KlangHub.Core.Casting.CastMediaMetadata { Title = "KlangHub", ContentType = "audio/mpeg" };

            var payload = new ChromeCastMessages()
                .GetLoadMessage("http://192.168.1.5:8080/", "client-1", "web-1", 7, meta, Token).PayloadUtf8;

            using var load = System.Text.Json.JsonDocument.Parse(payload);
            Assert.DoesNotContain(Token, load.RootElement.GetProperty("media").GetRawText());
        }

        [Fact]
        public void A_token_is_unguessable_and_belongs_to_one_session_only()
        {
            var first = StageToken.Create();
            var second = StageToken.Create();

            Assert.NotEqual(first, second);
            Assert.True(first.Length >= 20, "128 bits, base64url: " + first.Length + " characters is not that");
            Assert.Matches("^[A-Za-z0-9_-]+$", first);
        }

        [Fact]
        public void A_blank_token_is_not_a_token()
        {
            Assert.False(StageToken.IsUsable(null));
            Assert.False(StageToken.IsUsable(""));
            Assert.False(StageToken.IsUsable("   "));
            Assert.False(StageToken.IsUsable("short"));
            Assert.True(StageToken.IsUsable(StageToken.Create()));
        }
    }
}
