using System.Diagnostics;

namespace KlangHub.Core.Streaming
{
    public static class MonotonicClock
    {
        public static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
    }
}
