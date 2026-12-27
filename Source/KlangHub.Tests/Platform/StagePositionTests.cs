using System;
using System.IO;
using System.Reflection;
using KlangHub.ProtocolBuffer;
using KlangHub.Communication;
using KlangHub.Core.Casting;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.NowPlaying;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class StagePositionTests
    {
        private const string Token = "AAAAAAAAAAAAAAAAAAAAAA";

        [Fact]
        public void The_television_shows_what_it_plays_and_not_what_the_pc_already_plays()
            => Assert.Equal(100 + 3 - 15, StagePosition.Heard(TimeSpan.FromSeconds(100), TimeSpan.FromSeconds(300), TimeSpan.FromSeconds(3), true, 15)!.Seconds);

        [Fact]
        public void A_paused_player_stands_still()
            => Assert.Equal(100, StagePosition.Heard(TimeSpan.FromSeconds(100), TimeSpan.FromSeconds(300), TimeSpan.FromSeconds(30), false, 15)!.Seconds);

        [Fact]
        public void The_position_stays_inside_the_track()
        {
            Assert.Equal(0, StagePosition.Heard(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(300), TimeSpan.Zero, true, 15)!.Seconds);
            Assert.Equal(300, StagePosition.Heard(TimeSpan.FromSeconds(299), TimeSpan.FromSeconds(300), TimeSpan.FromSeconds(60), true, 0)!.Seconds);
        }

        [Fact]
        public void Radio_has_no_position()
            => Assert.Null(StagePosition.Heard(TimeSpan.FromSeconds(2), TimeSpan.Zero, TimeSpan.Zero, true, 15));

        private static ICastHost Hear(string token, string command, string from = "urn:x-cast:de.klanghub.stage")
        {
            var host = Substitute.For<ICastHost>();
            var comms = new DeviceCommunication(host, Substitute.For<ILogger>());
            Set(comms, "device", Substitute.For<KlangHub.Application.IDevice>());
            Set(comms, "stageToken", Token);
            comms.OnReceiveMessage(new CastMessage
            {
                Namespace = from,
                PayloadUtf8 = $"{{\"type\":\"STAGE_COMMAND\",\"token\":\"{token}\",\"command\":\"{command}\"}}",
            });
            return host;
        }

        private static void Set(DeviceCommunication comms, string field, object value)
            => typeof(DeviceCommunication).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(comms, value);

        [Theory]
        [InlineData("toggle", PlayerCommand.Toggle)]
        [InlineData("next", PlayerCommand.Next)]
        [InlineData("previous", PlayerCommand.Previous)]
        public void The_remote_of_the_television_reaches_the_player_on_the_pc(string word, PlayerCommand command)
            => Hear(Token, word).Received(1).OnStageCommand(command);

        [Theory]
        [InlineData("BBBBBBBBBBBBBBBBBBBBBB", "next", "urn:x-cast:de.klanghub.stage")]
        [InlineData(Token, "louder", "urn:x-cast:de.klanghub.stage")]
        [InlineData(Token, "next", "urn:x-cast:com.google.cast.media")]
        public void Anything_else_is_ignored(string token, string word, string from)
            => Hear(token, word, from).DidNotReceive().OnStageCommand(Arg.Any<PlayerCommand>());

        [Fact]
        public void The_pause_of_the_app_itself_is_recognisable_on_the_receiver()
        {
            Assert.Contains($"\"customData\":{{\"stageToken\":\"{Token}\"}}", new ChromeCastMessages().GetPauseMessage("s", 1, 2, "a", "b", Token).PayloadUtf8);
            Assert.DoesNotContain("customData", new ChromeCastMessages().GetPauseMessage("s", 1, 2, "a", "b").PayloadUtf8);
        }

        [Fact]
        public void The_receiver_hands_keys_to_the_pc_only_when_the_pc_can_do_something_with_them()
        {
            var html = File.ReadAllText(Path.Combine(Root(), "receiver", "index.html"));

            Assert.Contains("if (!remoteReady || !sessionToken || !thePc || isOurs(request)) return request;", html);
            Assert.Contains("MessageType.QUEUE_UPDATE", html);
            Assert.Contains("type: 'STAGE_COMMAND'", html);
            Assert.Contains("sendCustomMessage(NAMESPACE, thePc,", html);
            Assert.DoesNotContain("sendCustomMessage(NAMESPACE, undefined", html);
        }

        private static string Root()
        {
            var folder = new DirectoryInfo(AppContext.BaseDirectory);
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "receiver")))
                folder = folder.Parent;
            return folder!.FullName;
        }
    }
}
