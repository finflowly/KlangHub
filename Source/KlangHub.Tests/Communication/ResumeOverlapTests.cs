using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using KlangHub.Application;
using KlangHub.Communication;
using KlangHub.Communication.Classes;
using KlangHub.Core.Casting;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Models;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Communication
{
    public class ResumeOverlapTests
    {
        private const string OurApp = "CC1AD845";

        private sealed class Rig
        {
            private readonly List<string> lines = new();
            private volatile int state = (int)DeviceState.Idle;

            public DeviceCommunication Comms { get; }
            public bool StatusTextIsBlank { get; set; } = true;

            public Rig()
            {
                var logger = Substitute.For<ILogger>();
                logger.When(l => l.Log(Arg.Any<string>())).Do(c => { lock (lines) lines.Add(c.Arg<string>()); });

                var host = Substitute.For<ICastHost>();
                host.When(h => h.StartTask(Arg.Any<Action>(), Arg.Any<CancellationTokenSource?>()))
                    .Do(c => { var work = c.Arg<Action>(); _ = Task.Run(work); });
                host.GetStreamingUrl().Returns("http://192.0.2.1:1/");

                host.GetStreamMediaInfo(Arg.Any<string>()).Returns(new CastMediaMetadata { Title = "KlangHub" });

                var device = Substitute.For<IDevice>();
                device.IsConnected().Returns(true);
                device.GetDeviceState().Returns(_ => (DeviceState)state);
                device.When(d => d.SetDeviceState(Arg.Any<DeviceState>(), Arg.Any<string?>()))
                    .Do(c => state = (int)c.Arg<DeviceState>());
                device.IsStatusTextBlank().Returns(_ => StatusTextIsBlank);

                Comms = new DeviceCommunication(host, logger);
                Comms.SetCallback(device, _ => { }, () => true);
                Set("userMode", UserMode.Playing);
                Set("lastReceivedMessage", DateTime.Now);
            }

            public DeviceState State
            {
                get => (DeviceState)state;
                set => state = (int)value;
            }

            public void Set(string field, object value) => typeof(DeviceCommunication)
                .GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(Comms, value);

            public object? Get(string field) => typeof(DeviceCommunication)
                .GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(Comms);

            public void Closes(string from) => Comms.OnReceiveMessage(new KlangHub.ProtocolBuffer.CastMessage
            {
                SourceId = from,
                PayloadUtf8 = "{\"type\":\"CLOSE\"}"
            });

            public void ReceiverReportsNothingRunning() => Comms.OnReceiveMessage(new KlangHub.ProtocolBuffer.CastMessage
            {
                SourceId = "receiver-0",
                PayloadUtf8 = "{\"requestId\":3,\"status\":{\"volume\":{\"level\":0.05}},\"type\":\"RECEIVER_STATUS\"}"
            });

            public int Count(string text)
            {
                lock (lines)
                    return lines.Count(l => l.Contains(text, StringComparison.Ordinal));
            }

            public void ReceiverReports(string appId, string session, string statusText) => typeof(DeviceCommunication)
                .GetMethod("OnReceiveReceiverStatus", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(Comms, new object[]
                {
                    new MessageReceiverStatus
                    {
                        requestId = 1,
                        status = new ReceiverStatus
                        {
                            applications = new List<KlangHub.Communication.Classes.Application>
                            {
                                new() { appId = appId, transportId = session, sessionId = session, statusText = statusText }
                            }
                        }
                    }
                });
        }

        private static async Task<bool> Eventually(Func<bool> condition, double seconds)
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                if (condition())
                    return true;
                await Task.Delay(20, TestContext.Current.CancellationToken);
            }

            return condition();
        }

        [Fact]
        public async Task A_player_that_was_reloaded_during_the_wait_is_left_alone()
        {
            var rig = new Rig();
            rig.Set("reconnectBackoff", new BackoffPolicy(baseSeconds: 0.6, jitterSeconds: 0));

            var poll = Task.Run(rig.Comms.GetStatus, TestContext.Current.CancellationToken);
            await Task.Delay(200, TestContext.Current.CancellationToken);
            rig.Comms.LoadMedia();
            rig.State = DeviceState.Idle;
            await poll;

            Assert.Equal(0, rig.Count("ResumePlaying"));
        }

        [Fact]
        public async Task A_player_that_stayed_idle_is_still_brought_back()
        {
            var rig = new Rig();
            rig.Set("reconnectBackoff", new BackoffPolicy(baseSeconds: 0.2, jitterSeconds: 0));

            await Task.Run(rig.Comms.GetStatus, TestContext.Current.CancellationToken);

            Assert.Equal(1, rig.Count("ResumePlaying"));
        }

        [Fact]
        public void Two_resumes_never_run_on_top_of_each_other()
        {
            var rig = new Rig();

            rig.Comms.ResumePlaying();
            rig.Comms.ResumePlaying();
            rig.Comms.ResumeAfterConnectionLoss();

            Assert.Equal(1, rig.Count("ResumePlaying"));
        }

        [Fact]
        public async Task Our_own_session_showing_a_track_title_does_not_lock_us_out()
        {
            var rig = new Rig { State = DeviceState.LaunchingApplication };
            rig.ReceiverReports(OurApp, "ours", string.Empty);
            rig.ReceiverReports(OurApp, "ours", "Casting: Some Title");
            rig.State = DeviceState.Closed;
            rig.StatusTextIsBlank = false;

            rig.Comms.ResumePlaying();

            Assert.True(await Eventually(() => rig.Count("launching ") > 0, 7),
                "the speaker still showed our own track title and was never launched again");
        }

        [Fact]
        public async Task Somebody_elses_session_is_not_taken_over()
        {
            var rig = new Rig { State = DeviceState.LaunchingApplication };
            rig.ReceiverReports(OurApp, "ours", string.Empty);
            rig.ReceiverReports(OurApp, "theirs", "Casting: Their Title");
            rig.State = DeviceState.Closed;
            rig.StatusTextIsBlank = false;

            rig.Comms.ResumePlaying();

            Assert.False(await Eventually(() => rig.Count("launching ") > 0, 5.5));
        }

        [Theory]
        [InlineData(DeviceState.LaunchingApplication)]
        [InlineData(DeviceState.LaunchedApplication)]
        public void The_farewell_of_the_old_player_does_not_cancel_the_launch_of_the_new_one(DeviceState during)
        {
            var rig = new Rig { State = during };

            rig.Closes("old-player");

            Assert.Equal(during, rig.State);
        }

        [Fact]
        public void A_farewell_from_a_player_we_no_longer_talk_to_is_ignored()
        {
            var rig = new Rig { State = DeviceState.LaunchingApplication };
            rig.ReceiverReports(OurApp, "ours", string.Empty);
            rig.State = DeviceState.Playing;

            rig.Closes("old-player");
            Assert.Equal(DeviceState.Playing, rig.State);

            rig.Closes("ours");
            Assert.Equal(DeviceState.Closed, rig.State);
        }

        [Fact]
        public void A_speaker_without_a_running_player_hears_nothing_about_tracks()
        {
            var rig = new Rig { State = DeviceState.Connected };
            rig.Set("stageIsOnTheOtherEnd", true);

            rig.ReceiverReportsNothingRunning();

            Assert.False((bool)rig.Get("stageIsOnTheOtherEnd")!);
        }
    }
}
