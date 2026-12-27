using System.Collections.Generic;
using System.Reflection;
using KlangHub.Application;
using KlangHub.Communication;
using KlangHub.Communication.Classes;
using KlangHub.Communication.Interfaces;
using KlangHub.Core.Casting;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.NowPlaying;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class StageReachabilityTests
    {
        private const string StageNamespace = "urn:x-cast:de.klanghub.stage";
        private const string MediaNamespace = "urn:x-cast:com.google.cast.media";
        private const string Token = "AAAAAAAAAAAAAAAAAAAAAA";
        private const string TheRunningApp = "CC1AD845";

        private static (DeviceCommunication comms, IChromeCastMessages wire) AConnectedDevice()
        {
            var comms = new DeviceCommunication(Substitute.For<ICastHost>(), Substitute.For<ILogger>());

            var device = Substitute.For<IDevice>();
            device.IsConnected().Returns(true);
            device.GetDeviceState().Returns(DeviceState.Playing);
            device.GetFriendlyName().Returns("Wohnzimmer");

            var wire = Substitute.For<IChromeCastMessages>();
            Set(comms, "chromeCastMessages", wire);
            Set(comms, "device", device);
            Set(comms, "Connected", true);
            Set(comms, "stageToken", Token);

            return (comms, wire);
        }

        private static void Set(DeviceCommunication comms, string field, object value)
            => typeof(DeviceCommunication)
                .GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)!
                .SetValue(comms, value);

        private static void DeliverReceiverStatus(DeviceCommunication comms, MessageReceiverStatus message)
            => typeof(DeviceCommunication)
                .GetMethod("OnReceiveReceiverStatus", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(comms, new object[] { message });

        private static MessageReceiverStatus AReceiverRunning(string appId, params string[] namespaces)
        {
            var declared = new List<Namespaces>();
            foreach (var name in namespaces)
                declared.Add(new Namespaces { name = name });

            return new MessageReceiverStatus
            {
                requestId = 1,
                status = new ReceiverStatus
                {
                    applications = new List<KlangHub.Communication.Classes.Application>
                    {
                        new()
                        {
                            appId = appId,
                            transportId = "transport-1",
                            sessionId = "session-1",
                            statusText = "x",
                            namespaces = declared
                        }
                    }
                }
            };
        }

        private static StageUpdate ATrack() => new()
        {
            Title = "Octopus's Garden",
            Artist = "The Beatles",
            NewTrack = true
        };

        [Fact]
        public void A_receiver_that_offers_our_stage_is_spoken_to()
        {
            var (comms, wire) = AConnectedDevice();
            DeliverReceiverStatus(comms, AReceiverRunning(TheRunningApp, MediaNamespace, StageNamespace));

            comms.SendStageUpdate(ATrack());

            wire.Received().GetStageTrackMessage(Arg.Any<StageUpdate>(), Arg.Any<string>(), Arg.Any<string>(), Token);
        }

        [Fact]
        public void A_receiver_that_does_not_offer_our_stage_is_never_sent_one()
        {
            var (comms, wire) = AConnectedDevice();
            DeliverReceiverStatus(comms, AReceiverRunning(TheRunningApp, MediaNamespace));

            comms.SendStageUpdate(ATrack());

            wire.DidNotReceive().GetStageTrackMessage(
                Arg.Any<StageUpdate>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        }

        [Fact]
        public void A_stage_that_has_gone_away_is_not_spoken_to_afterwards()
        {
            var (comms, wire) = AConnectedDevice();
            DeliverReceiverStatus(comms, AReceiverRunning(TheRunningApp, MediaNamespace, StageNamespace));
            DeliverReceiverStatus(comms, AReceiverRunning(TheRunningApp, MediaNamespace));
            wire.ClearReceivedCalls();

            comms.SendStageUpdate(ATrack());

            wire.DidNotReceive().GetStageTrackMessage(
                Arg.Any<StageUpdate>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>());
        }

        [Fact]
        public void The_stage_is_told_what_is_playing_as_soon_as_the_receiver_starts_playing()
        {
            var (comms, wire) = AConnectedDevice();
            var host = (ICastHost)typeof(DeviceCommunication)
                .GetField("applicationLogic", BindingFlags.NonPublic | BindingFlags.Instance)!
                .GetValue(comms)!;
            host.GetStageUpdate().Returns(ATrack());

            DeliverReceiverStatus(comms, AReceiverRunning(TheRunningApp, MediaNamespace, StageNamespace));
            Set(comms, "stageStillNeedsTheTrack", true);

            typeof(DeviceCommunication)
                .GetMethod("OnReceiveMediaStatus", BindingFlags.NonPublic | BindingFlags.Instance)!
                .Invoke(comms, new object[]
                {
                    new MessageMediaStatus
                    {
                        requestId = 1,
                        status = new List<MediaStatus>
                        {
                            new() { mediaSessionId = 1, playerState = "PLAYING" }
                        }
                    }
                });

            wire.Received(1).GetStageTrackMessage(
                Arg.Is<StageUpdate>(u => u.Zone == "Wohnzimmer"), Arg.Any<string>(), Arg.Any<string>(), Token);
        }
    }
}
