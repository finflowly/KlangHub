using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using KlangHub.Core.Audio;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Models;
using KlangHub.Platform.Audio;
using NAudio.Wave;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class CaptureGapTests
    {
        private static readonly AudioCaptureSettings Settings = new(null!, SupportedStreamFormat.Flac_16bit, false);

        private static bool Within(double seconds, Func<bool> condition)
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                if (condition())
                    return true;
                Thread.Sleep(10);
            }

            return condition();
        }

        private static LoopbackCaptureEngine NewEngine(Func<LoopbackCaptureEngine, bool> start)
        {
            var engine = new LoopbackCaptureEngine(Substitute.For<ILogger>())
            {
                DeviceLister = () => new List<AudioCaptureDevice> { new("a", "Output", AudioFlow.Render, 48000, 2) },
                DefaultFinder = () => null
            };
            engine.CaptureStarter = () => start(engine);
            return engine;
        }

        [Fact]
        public void An_output_that_goes_away_is_picked_up_again_within_a_second()
        {
            var starts = 0;
            using var engine = NewEngine(e => { Interlocked.Increment(ref starts); e.PretendToRecord(new WaveFormat(48000, 16, 2)); return true; });
            engine.Start(Settings);

            engine.LoseTheOutput();

            Assert.True(Within(1, () => Volatile.Read(ref starts) == 2), "the capture was not started again");
        }

        [Fact]
        public void An_output_that_is_not_back_yet_is_tried_again()
        {
            var starts = 0;
            using var engine = NewEngine(e =>
            {
                var attempt = Interlocked.Increment(ref starts);
                if (attempt is 2 or 3)
                    return false;
                e.PretendToRecord(new WaveFormat(48000, 16, 2));
                return true;
            });
            engine.Start(Settings);

            engine.LoseTheOutput();

            Assert.True(Within(4, () => Volatile.Read(ref starts) >= 4), "it gave up after a failed attempt");
        }

        [Fact]
        public void A_capture_that_was_stopped_on_purpose_stays_stopped()
        {
            var starts = 0;
            using var engine = NewEngine(e => { Interlocked.Increment(ref starts); e.PretendToRecord(new WaveFormat(48000, 16, 2)); return true; });
            engine.Start(Settings);

            engine.Stop();

            Assert.False(Within(1, () => Volatile.Read(ref starts) > 1));
        }

        [Fact]
        public void The_stream_keeps_its_pace_while_nothing_is_captured()
        {
            using var engine = NewEngine(e => { e.PretendToRecord(new WaveFormat(48000, 16, 2)); return true; });
            long bytes = 0;
            engine.DataAvailable += (_, frame) => Interlocked.Add(ref bytes, frame.Data.Length);
            var clock = Stopwatch.StartNew();
            engine.Start(Settings);
            Thread.Sleep(2500);

            var seconds = Interlocked.Read(ref bytes) / (48000.0 * 4);

            Assert.InRange(seconds, clock.Elapsed.TotalSeconds - 0.8, clock.Elapsed.TotalSeconds);
        }
    }
}
