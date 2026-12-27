using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using KlangHub.Core.Audio;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Models;
using KlangHub.Platform.Audio;
using KlangHub.Streaming;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class LoopbackCaptureLiveTests
    {
        [Theory]
        [InlineData(SupportedStreamFormat.Flac)]
        [InlineData(SupportedStreamFormat.Mp3_320)]
        [InlineData(SupportedStreamFormat.Wav_16bit)]
        public void This_computer_really_hands_over_its_own_sound(SupportedStreamFormat format)
        {
            Assert.SkipUnless(Environment.GetEnvironmentVariable("KLANGHUB_CAPTURE_LIVE") == "1",
                "Set KLANGHUB_CAPTURE_LIVE=1 to let this record what the computer is playing for two seconds.");

            var log = new ConcurrentQueue<string>();
            var logger = Substitute.For<ILogger>();
            logger.When(l => l.Log(Arg.Any<string>())).Do(c => log.Enqueue(c.Arg<string>()));
            logger.When(l => l.Log(Arg.Any<Exception>(), Arg.Any<string>())).Do(c => log.Enqueue("ex " + c.Arg<Exception>()));

            using var engine = new LoopbackCaptureEngine(logger);
            var standard = engine.GetDefaultDevice();
            var silence = new WavGenerator();
            long bytes = 0;
            engine.DataAvailable += (_, frame) => Interlocked.Add(ref bytes, frame.Data.Length);

            silence.PlaySilenceLoop(standard.Name, standard.SampleRate, standard.Channels);
            silence.PlaySilenceLoop(standard.Name, standard.SampleRate, standard.Channels);
            engine.Start(new AudioCaptureSettings(standard.Id, format, false));
            Thread.Sleep(1000);
            engine.Restart();
            Thread.Sleep(1000);
            silence.Dispose();

            Assert.True(!log.Any(l => l.StartsWith("ex ")), string.Join(Environment.NewLine, log));
            Assert.True(Interlocked.Read(ref bytes) > 100_000, $"{bytes} bytes{Environment.NewLine}{string.Join(Environment.NewLine, log)}");
        }
    }
}
