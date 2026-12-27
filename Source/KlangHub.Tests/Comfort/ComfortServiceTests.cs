using System;
using System.IO;
using System.Linq;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Application.Orchestration;
using KlangHub.Classes;
using KlangHub.Comfort;
using KlangHub.Communication;
using KlangHub.Core.Casting;
using KlangHub.Core.Diagnostics;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Comfort
{
    [Collection("SpeakerPrefs")]
    public sealed class ComfortServiceTests : IDisposable
    {
        private readonly string folder = Directory.CreateTempSubdirectory("klanghub-comfort").FullName;
        private readonly IDevice a = ARoom("a", DeviceState.Playing, 0.3f);
        private readonly IDevice b = ARoom("b", DeviceState.Closed, 0.1f);
        private readonly ComfortService service;

        public ComfortServiceTests()
        {
            SpeakerPrefs.UseFile(Path.Combine(folder, "speakers.json"));
            var devices = Substitute.For<IDevices>();
            devices.GetDeviceList().Returns(_ => new() { a, b });
            service = new ComfortService(devices, new RoomPlayout(Substitute.For<ILogger>()), Substitute.For<ILogger>(),
                new SceneStore(Path.Combine(folder, "scenes.json")), new PhonePairing(Path.Combine(folder, "phones.json")));
        }

        public void Dispose()
        {
            service.Dispose();
            SpeakerPrefs.UseFile(null);
            Directory.Delete(folder, true);
        }

        private static IDevice ARoom(string id, DeviceState state, float volume)
        {
            var device = Substitute.For<IDevice, IPlaybackSession>();
            device.GetDeviceId().Returns(id);
            device.GetFriendlyName().Returns("Room " + id);
            device.GetDeviceState().Returns(state);
            ((IPlaybackSession)device).Volume.Returns(new VolumeStatus(volume, false, 0.05f, false));
            return device;
        }

        [Fact]
        public void A_saved_scene_brings_back_rooms_and_volumes_and_survives_a_restart()
        {
            service.SaveScene("Evening");

            var stored = new SceneStore(Path.Combine(folder, "scenes.json")).All.Single();
            Assert.Equal(("a", 30), (stored.Rooms.Single().Id, stored.Rooms.Single().Volume));

            a.GetDeviceState().Returns(DeviceState.Closed);
            b.GetDeviceState().Returns(DeviceState.Playing);
            Assert.True(service.StartScene("evening"));

            a.Received(1).VolumeSet(0.3f);
            a.Received(1).ResumePlaying();
            b.Received(1).Stop(true);
        }

        [Fact]
        public void Silence_is_not_a_scene()
        {
            a.GetDeviceState().Returns(DeviceState.Closed);

            Assert.Null(service.SaveScene("Nothing"));
            Assert.Empty(service.Scenes.All);
        }

        [Fact]
        public void The_phone_cannot_go_over_the_limit_of_a_room()
        {
            SpeakerPrefs.SetMaxVolume("a", 40);

            service.SetVolume("a", 100);

            a.Received(1).VolumeSet(0.4f);
        }

        [Fact]
        public void The_sleep_timer_can_be_set_and_cancelled()
        {
            service.Sleep(30);
            Assert.Equal(30, service.SleepMinutes);
            service.Sleep(0);
            Assert.Null(service.SleepMinutes);
        }
    }
}
