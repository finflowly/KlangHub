using System;

namespace KlangHub.Core.Scenes
{
    public enum SleepStep { None, FadeOut, Stop }

    public sealed class SleepPlan
    {
        public const double FadeSeconds = 45;

        private readonly double fadeAt;
        private readonly double stopAt;
        private bool faded;
        private bool stopped;

        public SleepPlan(double now, double minutes, double secondsBehindLive)
        {
            EndsAt = now + minutes * 60;
            fadeAt = Math.Max(now, EndsAt - FadeSeconds - secondsBehindLive);
            stopAt = Math.Max(EndsAt, fadeAt + FadeSeconds + secondsBehindLive);
        }

        public double EndsAt { get; }

        public int MinutesLeft(double now) => Math.Max(0, (int)Math.Ceiling((EndsAt - now) / 60));

        public SleepStep Tick(double now)
        {
            if (!stopped && now >= stopAt)
            {
                stopped = true;
                return SleepStep.Stop;
            }

            if (!faded && now >= fadeAt)
            {
                faded = true;
                return SleepStep.FadeOut;
            }

            return SleepStep.None;
        }
    }
}
