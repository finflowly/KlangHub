using System;
using System.IO;
using System.Linq;
using KlangHub.Core.Diagnostics;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class LogReplayTests
    {
        [Fact]
        public void A_recorded_log_reads_well()
        {
            var path = Environment.GetEnvironmentVariable("KLANGHUB_REPLAY_LOG");
            if (string.IsNullOrEmpty(path))
                Assert.Skip("set KLANGHUB_REPLAY_LOG to a recorded log to see how it would be told today");

            foreach (var details in new[] { true, false })
            {
                var book = new LogBook();
                var told = File.ReadLines(path!)
                    .Where(l => l.Length > 13 && TimeSpan.TryParse(l[..12], out _))
                    .Select(l => book.Line(l[13..], DateTime.Today + TimeSpan.Parse(l[..12]), details))
                    .Where(l => l != null);
                File.WriteAllLines(path + (details ? ".details.txt" : ".short.txt"), told!);
            }
        }
    }
}
