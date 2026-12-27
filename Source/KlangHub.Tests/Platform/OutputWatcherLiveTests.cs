using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using KlangHub.Core.Audio;
using KlangHub.Core.Diagnostics;
using KlangHub.Platform.Audio;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class OutputWatcherLiveTests
    {
        [Fact]
        public void The_levels_of_this_computer_can_be_read_without_recording()
        {
            Assert.SkipUnless(Environment.GetEnvironmentVariable("KLANGHUB_LEVELS_LIVE") == "1",
                "Set KLANGHUB_LEVELS_LIVE=1 to let this read the output levels for four seconds.");
            var logger = Substitute.For<ILogger>();
            var seen = new List<IReadOnlyList<OutputLevel>>();
            using (new OutputWatcher(levels => { lock (seen) seen.Add(levels); }, logger) { Closely = true })
                Thread.Sleep(4000);

            logger.DidNotReceiveWithAnyArgs().Log(default(Exception)!, default!);
            lock (seen)
            {
                TestContext.Current.SendDiagnosticMessage(string.Join(" | ", seen[^1].Select((o, i) =>
                    $"{o.Flow} default={o.IsDefault} calls={o.ForCalls} max={seen.Max(s => s.Count > i ? s[i].Peak : 0):F4}")));
                Assert.True(seen.Count > 20, $"{seen.Count} readings");
                Assert.Single(seen[^1], o => o.IsDefault);
            }
        }
    }
}
