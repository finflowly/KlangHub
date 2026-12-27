using System;

namespace KlangHub.Core.Casting
{
    public sealed class BackoffPolicy
    {
        private const double FloorSeconds = 0.1;

        private readonly double baseSeconds;
        private readonly double maxSeconds;
        private readonly double jitterSeconds;
        private readonly Func<double> jitter;
        private readonly Random random = new Random(12345);
        private int failures;

        public BackoffPolicy(double baseSeconds = 1.0, double maxSeconds = 30.0, double jitterSeconds = 0.5, Func<double>? jitter = null)
        {
            this.baseSeconds = baseSeconds;
            this.maxSeconds = maxSeconds;
            this.jitterSeconds = jitterSeconds;
            this.jitter = jitter ?? DefaultJitter;
        }

        public int FailureCount => failures;

        public TimeSpan NextDelay()
        {
            var exponential = baseSeconds * Math.Pow(2, failures);
            var capped = Math.Min(maxSeconds, exponential);
            failures++;

            var seconds = Math.Max(FloorSeconds, capped + jitterSeconds * jitter());
            return TimeSpan.FromSeconds(seconds);
        }

        public void Reset() => failures = 0;

        private double DefaultJitter() => (random.NextDouble() * 2.0) - 1.0;
    }
}
