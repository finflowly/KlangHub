using System.Collections.Generic;
using System.Linq;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class SyncPlanTests
    {
        private static SyncRoom Room(string id, double lag, int joined, double trim = 0, double pending = 0, bool ready = true)
            => new(id, joined, ready, lag, trim, pending);

        private static Dictionary<string, SyncCorrection> Plan(params SyncRoom[] rooms)
            => SyncPlan.For(rooms).ToDictionary(c => c.RoomId);

        [Fact]
        public void A_single_room_is_never_touched()
            => Assert.Empty(Plan(Room("a", 13.7, 1)));

        [Fact]
        public void The_room_that_has_played_longest_sets_the_pace()
        {
            var plan = Plan(Room("old", 13.0, 1), Room("new", 14.0, 2));

            Assert.False(plan.ContainsKey("old"));
            Assert.Equal(-1.0, plan["new"].Seconds, 6);
            Assert.Equal(SyncMove.Jump, plan["new"].Move);
        }

        [Fact]
        public void Twenty_milliseconds_are_left_alone()
            => Assert.Empty(Plan(Room("a", 13.0, 1), Room("b", 13.02, 2)));

        [Fact]
        public void A_small_difference_is_closed_without_a_gap()
        {
            var plan = Plan(Room("a", 13.0, 1), Room("b", 12.9, 2));

            Assert.Equal(SyncMove.Nudge, plan["b"].Move);
            Assert.Equal(0.1, plan["b"].Seconds, 6);
        }

        [Fact]
        public void What_is_already_on_its_way_is_not_ordered_twice()
            => Assert.Empty(Plan(Room("a", 13.0, 1), Room("b", 12.9, 2, pending: 0.1)));

        [Fact]
        public void A_delay_the_user_chose_is_kept_and_not_corrected_away()
            => Assert.Empty(Plan(Room("a", 13.0, 1), Room("b", 13.25, 2, trim: 0.25)));

        [Fact]
        public void A_room_that_has_not_been_measured_yet_waits()
            => Assert.Empty(Plan(Room("a", 13.0, 1), Room("b", 11, 2, ready: false)));

        [Fact]
        public void An_unmeasured_old_room_does_not_set_the_pace()
        {
            var plan = Plan(Room("a", 0, 1, ready: false), Room("b", 13, 2), Room("c", 14, 3));
            Assert.Equal(-1.0, plan["c"].Seconds, 6);
            Assert.Single(plan);
        }

        [Fact]
        public void A_room_joins_where_the_others_will_be_when_its_first_sound_comes_out()
        {
            var from = SyncPlan.JoinAt(now: 1000, startDelay: 2, targetLag: 13, trim: 0.5);
            Assert.Equal(1000 + 2 - 13.5, from, 6);
        }
    }
}
