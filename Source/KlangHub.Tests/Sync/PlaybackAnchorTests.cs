using System;
using KlangHub.Core.Streaming;
using Xunit;

namespace KlangHub.Tests.Sync
{
    public class PlaybackAnchorTests
    {
        [Fact]
        public void It_is_not_believed_before_it_has_seen_enough()
        {
            var anchor = new PlaybackAnchor();
            for (var i = 0; i < PlaybackAnchor.SamplesNeeded - 1; i++)
                anchor.Report(position: i * 2, at: 100 + i * 2);

            Assert.False(anchor.Ready);
        }

        [Fact]
        public void A_jittery_speaker_is_averaged_out()
        {
            var random = new Random(7);
            var anchor = new PlaybackAnchor();
            for (var i = 0; i < 12; i++)
                anchor.Report(position: i * 2 + (random.NextDouble() - 0.5) * 0.1, at: 100 + i * 2);

            Assert.True(anchor.Ready);
            Assert.InRange(anchor.Offset, -100.025, -99.975);
        }

        [Fact]
        public void A_single_wild_answer_does_not_move_it()
        {
            var anchor = new PlaybackAnchor();
            for (var i = 0; i < 9; i++)
                anchor.Report(i == 4 ? 60 : i * 2, 100 + i * 2);

            Assert.Equal(-100, anchor.Offset, 3);
        }

        [Fact]
        public void After_a_real_stall_the_old_measurements_are_thrown_away()
        {
            var anchor = new PlaybackAnchor();
            for (var i = 0; i < 9; i++)
                anchor.Report(i * 2, 100 + i * 2);
            for (var i = 9; i < 9 + PlaybackAnchor.SamplesNeeded; i++)
                anchor.Report(i * 2 - 3, 100 + i * 2);

            Assert.True(anchor.Ready);
            Assert.Equal(-103, anchor.Offset, 3);
        }

        [Fact]
        public void A_speaker_that_is_still_finding_its_pace_is_not_believed_yet()
        {
            var anchor = new PlaybackAnchor();
            var offsets = new[] { -100.0, -100.3, -100.6, -101.0, -101.4 };
            for (var i = 0; i < offsets.Length; i++)
                anchor.Report(offsets[i] + 100 + i * 2, 100 + i * 2);
            Assert.False(anchor.Ready);

            for (var i = 5; i < 9; i++)
                anchor.Report(-101.5 + 100 + i * 2, 100 + i * 2);
            Assert.True(anchor.Ready);
        }

        [Fact]
        public void A_speaker_that_never_answers_evenly_is_believed_after_a_while()
        {
            var anchor = new PlaybackAnchor();
            for (var i = 0; i < 12; i++)
                anchor.Report(i * 2 + (i % 2) * 0.4, 100 + i * 2);

            Assert.True(anchor.Ready);
        }
    }
}
