using System;
using System.Collections.Generic;
using System.Linq;
using KlangHub.Core.Scenes;
using Xunit;

namespace KlangHub.Tests.Comfort
{
    public class SceneTests
    {
        private static Scene Evening(int volume = 30) => new()
        {
            Name = "Evening",
            Rooms = { new SceneRoom("a", "A", volume), new SceneRoom("gone", "Gone", 20) },
        };

        [Fact]
        public void The_volume_is_set_before_the_room_starts()
        {
            var steps = ScenePlan.For(Evening(), new[] { new RoomNow("a", false, 100) });

            Assert.Equal(new[] { new RoomStep("a", RoomOrder.SetVolume, 30), new RoomStep("a", RoomOrder.Start) }, steps);
        }

        [Fact]
        public void A_scene_is_never_louder_than_the_limit_of_the_room()
            => Assert.Equal(25, ScenePlan.For(Evening(80), new[] { new RoomNow("a", true, 25) }).Single().Volume);

        [Fact]
        public void Rooms_outside_the_scene_are_stopped_and_a_playing_room_is_not_started_again()
        {
            var steps = ScenePlan.For(Evening(), new[] { new RoomNow("a", true, 100), new RoomNow("b", true, 100), new RoomNow("c", false, 100) });

            Assert.Equal(new[] { new RoomStep("b", RoomOrder.Stop), new RoomStep("a", RoomOrder.SetVolume, 30) }, steps);
        }

        [Fact]
        public void A_scene_starts_once_at_its_time_and_only_on_its_days()
        {
            var monday = new DateTime(2026, 12, 28, 7, 0, 0);
            var scene = Evening();
            scene.StartsAtMinute = 7 * 60;
            scene.Days = new List<DayOfWeek> { DayOfWeek.Monday };

            Assert.Single(ScenePlan.Due(new[] { scene }, monday.AddSeconds(-5), monday));
            Assert.Empty(ScenePlan.Due(new[] { scene }, monday, monday.AddSeconds(5)));
            Assert.Empty(ScenePlan.Due(new[] { scene }, monday.AddDays(1).AddSeconds(-5), monday.AddDays(1)));
        }

        [Fact]
        public void A_computer_that_wakes_up_hours_later_does_not_start_the_morning_music()
        {
            var seven = new DateTime(2026, 12, 28, 7, 0, 0);
            var scene = Evening();
            scene.StartsAtMinute = 7 * 60;

            Assert.Empty(ScenePlan.Due(new[] { scene }, seven.AddHours(-3), seven.AddHours(4)));
            Assert.Single(ScenePlan.Due(new[] { scene }, seven.AddHours(-3), seven.AddMinutes(2)));
        }

        [Fact]
        public void Sleep_fades_early_enough_for_the_rooms_to_be_silent_at_the_end()
        {
            var plan = new SleepPlan(now: 0, minutes: 30, secondsBehindLive: 15);

            Assert.Equal(SleepStep.None, plan.Tick(1700));
            Assert.Equal(SleepStep.FadeOut, plan.Tick(1800 - 45 - 15));
            Assert.Equal(SleepStep.None, plan.Tick(1799));
            Assert.Equal(SleepStep.Stop, plan.Tick(1800));
            Assert.Equal(SleepStep.None, plan.Tick(1900));
            Assert.Equal(2, plan.MinutesLeft(1700));
        }
    }
}
