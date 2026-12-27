using System;
using System.Collections.Generic;
using System.Reflection;
using KlangHub.Application;
using KlangHub.Communication;
using KlangHub.Communication.Classes;
using KlangHub.Core.Casting;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Models;
using KlangHub.Core.Streaming;
using KlangHub.ProtocolBuffer;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Communication
{
    public class PlaybackPositionTests
    {
        private sealed class Rig
        {
            public List<string> Log { get; } = new();
            public List<string> Sent { get; } = new();
            public IDevice Device { get; } = Substitute.For<IDevice>();
            public DeviceCommunication Comms { get; }
            public DeviceState State = DeviceState.Playing;

            public Rig()
            {
                var logger = Substitute.For<ILogger>();
                logger.When(l => l.Log(Arg.Any<string>())).Do(c => Log.Add(c.Arg<string>()));
                var host = Substitute.For<ICastHost>();
                host.GetStreamingUrl().Returns("http://192.0.2.1:1/");
                host.GetStreamMediaInfo(Arg.Any<string>()).Returns(new CastMediaMetadata { Title = "KlangHub" });
                Device.IsConnected().Returns(true);
                Device.GetDeviceState().Returns(_ => State);
                Device.When(d => d.SetDeviceState(Arg.Any<DeviceState>(), Arg.Any<string?>())).Do(c => State = c.Arg<DeviceState>());

                Comms = new DeviceCommunication(host, logger);
                Comms.SetCallback(Device, bytes => Sent.Add(System.Text.Encoding.UTF8.GetString(bytes)), () => true);
                Set("userMode", UserMode.Playing);
                Set("lastReceivedMessage", DateTime.Now);
                Set("Connected", true);
                Set("chromeCastDestination", "ours");
            }

            public void Set(string field, object value) => typeof(DeviceCommunication)
                .GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(Comms, value);

            public void Answer(string player, double position, int requestId = 0, string extra = "")
                => Comms.OnReceiveMessage(new CastMessage
                {
                    PayloadUtf8 = "{\"type\":\"MEDIA_STATUS\",\"requestId\":" + requestId + ",\"status\":[{\"mediaSessionId\":1,\"playerState\":\""
                        + player + "\",\"currentTime\":" + position.ToString(System.Globalization.CultureInfo.InvariantCulture) + extra + "}]}"
                });
        }

        [Fact]
        public void The_position_reaches_the_device_with_the_moment_it_was_true()
        {
            var rig = new Rig();
            rig.Comms.RequestPosition();
            var before = MonotonicClock.Now;

            rig.Answer("PLAYING", 123.456, requestId: 1);

            rig.Device.Received(1).OnPlaybackReport(PlaybackPhase.Playing, 123.456,
                Arg.Is<double>(at => at <= MonotonicClock.Now && at > before - 1));
        }

        [Fact]
        public void The_many_small_questions_do_not_fill_the_log()
        {
            var rig = new Rig();
            rig.Log.Clear();

            rig.Comms.RequestPosition();
            rig.Answer("PLAYING", 1, requestId: 1);

            Assert.Empty(rig.Log);
            Assert.Single(rig.Sent);
        }

        [Fact]
        public void A_decoding_error_is_answered_at_once_with_a_new_load_in_the_same_session()
        {
            var rig = new Rig();
            rig.Answer("IDLE", 0, extra: ",\"idleReason\":\"ERROR\"");

            rig.Device.Received(1).OnPlaybackError();
        }

        [Fact]
        public void The_echo_of_an_error_after_the_new_load_is_not_a_second_error()
        {
            var rig = new Rig { State = DeviceState.LoadingMedia };
            rig.Answer("IDLE", 0, extra: ",\"idleReason\":\"ERROR\"");

            rig.Device.DidNotReceive().OnPlaybackError();
        }

        [Fact]
        public void Music_that_was_stopped_is_not_an_error()
        {
            var rig = new Rig();
            rig.Answer("IDLE", 0, extra: ",\"idleReason\":\"CANCELLED\"");

            rig.Device.DidNotReceive().OnPlaybackError();
        }

        [Fact]
        public void Reloading_sends_a_load_and_does_not_tear_the_connection_down()
        {
            var rig = new Rig();
            rig.Set("ourSessionIsInFront", true);

            Assert.True(rig.Comms.ReloadMedia());

            Assert.Contains(rig.Sent, s => s.Contains("\"LOAD\""));
            Assert.Equal(DeviceState.LoadingMedia, rig.State);
        }

        [Fact]
        public void Nothing_is_reloaded_over_somebody_elses_session()
        {
            var rig = new Rig();
            rig.Set("ourSessionIsInFront", false);

            Assert.False(rig.Comms.ReloadMedia());
            Assert.Empty(rig.Sent);
        }

        [Fact]
        public void Nothing_is_reloaded_after_the_user_pressed_stop()
        {
            var rig = new Rig();
            rig.Set("ourSessionIsInFront", true);
            rig.Set("userMode", UserMode.Stopped);

            Assert.False(rig.Comms.ReloadMedia());
        }
    }
}
