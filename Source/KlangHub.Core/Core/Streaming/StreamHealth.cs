using System;
using System.Globalization;

namespace KlangHub.Core.Streaming
{
    public sealed class StreamHealth
    {
        private static readonly TimeSpan LongSend = TimeSpan.FromMilliseconds(250);

        private const double ShortfallThreshold = 0.85;

        private readonly long expectedBytesPerSecond;

        private long bytes;
        private TimeSpan longestSend;
        private int sends;

        private bool everCarriedAudio;

        public StreamHealth(long expectedBytesPerSecondIn)
        {
            expectedBytesPerSecond = Math.Max(0, expectedBytesPerSecondIn);
        }

        private bool WeightIsKnowable => expectedBytesPerSecond > 0;

        public void Sent(int byteCount, TimeSpan blocked)
        {
            bytes += byteCount;
            sends++;
            if (byteCount > 0)
                everCarriedAudio = true;
            if (blocked > longestSend)
                longestSend = blocked;
        }

        public string? Report(TimeSpan window)
        {
            var carried = bytes;
            var longest = longestSend;
            var count = sends;

            bytes = 0;
            longestSend = TimeSpan.Zero;
            sends = 0;

            if (window <= TimeSpan.Zero)
                return null;

            var stalled = longest >= LongSend;
            var wentQuiet = everCarriedAudio && carried == 0;
            var expected = expectedBytesPerSecond * window.TotalSeconds;
            var short_ = WeightIsKnowable && everCarriedAudio && carried < expected * ShortfallThreshold;

            if (!stalled && !wentQuiet && !short_)
                return null;

            var howMuch = WeightIsKnowable
                ? string.Format(CultureInfo.InvariantCulture, "{0:0} % of what the music needed, ", carried / expected * 100)
                : string.Empty;

            return string.Format(CultureInfo.InvariantCulture,
                "stream health: {0}{1:0.0} KB in {2:0.0} s over {3} sends, longest single send {4:0} ms",
                howMuch, carried / 1024.0, window.TotalSeconds, count, longest.TotalMilliseconds);
        }
    }
}
