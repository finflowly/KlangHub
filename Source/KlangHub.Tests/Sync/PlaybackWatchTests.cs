using System;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class PlaybackWatchTests
    {
        private static PlaybackWatch AfterAMinuteOfMusic(double from = 0)
        {
            var watch = new PlaybackWatch();
            for (var t = 0; t <= 60; t += 5)
                Assert.False(watch.Report(PlaybackPhase.Playing, t, from + t));
            return watch;
        }

        [Fact]
        public void Music_that_runs_with_the_clock_raises_no_alarm() => AfterAMinuteOfMusic();

        [Fact]
        public void Falling_behind_by_more_than_the_jitter_is_a_warning()
        {
            var watch = AfterAMinuteOfMusic();
            Assert.True(watch.Report(PlaybackPhase.Playing, position: 62, at: 65));
        }

        [Fact]
        public void The_jitter_of_a_slow_speaker_is_not_a_warning()
        {
            var watch = AfterAMinuteOfMusic();
            Assert.False(watch.Report(PlaybackPhase.Playing, 64.7, 65));
        }

        [Fact]
        public void A_pause_is_not_a_warning()
        {
            var watch = AfterAMinuteOfMusic();
            Assert.False(watch.Report(PlaybackPhase.Paused, 62, 65));
            Assert.False(watch.Report(PlaybackPhase.Playing, 62, 95));
            Assert.False(watch.Report(PlaybackPhase.Playing, 67, 100));
        }

        [Fact]
        public void The_first_seconds_after_a_start_are_allowed_to_stumble()
        {
            var watch = new PlaybackWatch();
            watch.Report(PlaybackPhase.Playing, 0, 0);
            Assert.False(watch.Report(PlaybackPhase.Playing, 3, 5));
        }

        [Fact]
        public void It_never_asks_for_a_reload_twice_within_five_minutes()
        {
            var watch = AfterAMinuteOfMusic();
            Assert.True(watch.Report(PlaybackPhase.Playing, 60, 65));
            watch.Restarted();
            for (var t = 70; t <= 130; t += 5)
                watch.Report(PlaybackPhase.Playing, t - 70, t);

            Assert.False(watch.Report(PlaybackPhase.Playing, 60, 135));
        }
    }
}
