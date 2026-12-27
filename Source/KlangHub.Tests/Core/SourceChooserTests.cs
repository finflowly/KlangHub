using System;
using System.Linq;
using KlangHub.Core.Audio;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class SourceChooserTests
    {
        private readonly SourceChooser chooser = new();
        private DateTime now = new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);
        private string? current = "desk";
        private string standard = "desk";
        private string? avoid;

        private static OutputLevel Out(string id, float peak, bool standard, bool calls = false, AudioFlow flow = AudioFlow.Render)
            => new(id, id, flow, standard, calls, peak);

        private int Play(double seconds, float desk, float tv, float headset = 0, float microphone = 0)
        {
            var changes = 0;
            for (var t = 0.0; t < seconds; t += 0.5)
            {
                now = now.AddSeconds(0.5);
                var next = chooser.Choose(new[]
                {
                    Out("desk", desk, standard == "desk"), Out("tv", tv, standard == "tv"),
                    Out("headset", headset, false, calls: true), Out("microphone", microphone, false, flow: AudioFlow.Capture),
                }, current, avoid, now);
                if (next != current) changes++;
                current = next;
            }
            return changes;
        }

        [Fact]
        public void The_output_with_sound_is_found_when_the_current_one_is_silent()
        {
            Play(10, desk: 0, tv: 0.4f);
            Assert.Equal("tv", current);
        }

        [Fact]
        public void Nothing_changes_while_the_current_output_has_sound()
        {
            Assert.Equal(0, Play(60, desk: 0.1f, tv: 0.9f));
        }

        [Fact]
        public void A_short_beep_elsewhere_moves_nothing()
        {
            Play(20, desk: 0, tv: 0);
            Play(1, desk: 0, tv: 0.9f);
            Play(20, desk: 0, tv: 0);
            Assert.Equal("desk", current);
        }

        [Fact]
        public void A_pause_between_two_songs_moves_nothing()
        {
            Play(10, desk: 0.5f, tv: 0.5f);
            Assert.Equal(0, Play(3, desk: 0, tv: 0.5f));
        }

        [Fact]
        public void Silence_everywhere_keeps_the_last_output()
        {
            Play(10, desk: 0, tv: 0.4f);
            Play(600, desk: 0, tv: 0);
            Assert.Equal("tv", current);
        }

        [Fact]
        public void Calls_microphones_and_the_output_this_pc_plays_along_on_are_never_taken()
        {
            avoid = "tv";
            Play(30, desk: 0, tv: 0.9f, headset: 0.9f, microphone: 0.9f);
            Assert.Equal("desk", current);
        }

        [Fact]
        public void A_new_windows_default_is_followed_once_it_has_settled()
        {
            Play(5, desk: 0.5f, tv: 0);
            standard = "tv";
            Assert.Equal(0, Play(1, desk: 0.5f, tv: 0));
            Assert.Equal(1, Play(5, desk: 0, tv: 0.5f));
            Assert.Equal("tv", current);
        }

        [Fact]
        public void A_windows_default_that_flickers_does_not_make_the_music_jump()
        {
            Play(5, desk: 0.5f, tv: 0);
            var changes = 0;
            for (var i = 0; i < 20; i++)
            {
                standard = i % 2 == 0 ? "tv" : "desk";
                changes += Play(1, desk: 0.5f, tv: 0);
            }
            Assert.Equal(0, changes);
        }

        [Fact]
        public void An_output_that_was_unplugged_is_left_at_once()
        {
            Assert.Equal("tv", chooser.Choose(new[] { Out("tv", 0, true) }, "desk", null, now));
            Assert.Equal("desk", chooser.Choose(Array.Empty<OutputLevel>(), "desk", null, now));
        }
    }
}
