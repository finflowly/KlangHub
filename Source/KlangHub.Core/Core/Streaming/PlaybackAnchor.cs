using System;
using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Core.Streaming
{
    public sealed class PlaybackAnchor
    {
        public const int SamplesNeeded = 4;

        private const int SamplesKept = 24;
        private const double StallSeconds = 0.25;

        private readonly object gate = new();
        private readonly List<double> samples = new();

        public bool Ready { get { lock (gate) return samples.Count >= SamplesNeeded; } }

        public double Offset { get { lock (gate) return TrimmedMean(samples); } }

        public void Report(double position, double at)
        {
            lock (gate)
            {
                samples.Add(position - at);
                if (samples.Count > SamplesKept)
                    samples.RemoveAt(0);

                if (samples.Count < SamplesNeeded * 2)
                    return;

                var usual = TrimmedMean(samples.Take(samples.Count - SamplesNeeded).ToList());
                var latest = samples.Skip(samples.Count - SamplesNeeded).ToList();
                if (latest.All(s => s < usual - StallSeconds) || latest.All(s => s > usual + StallSeconds))
                    samples.RemoveRange(0, samples.Count - SamplesNeeded);
            }
        }

        public void Forget()
        {
            lock (gate)
                samples.Clear();
        }

        private static double TrimmedMean(List<double> values)
        {
            if (values.Count == 0)
                return 0;

            var trim = values.Count / 4;
            return values.OrderBy(v => v).Skip(trim).Take(values.Count - 2 * trim).Average();
        }
    }
}
