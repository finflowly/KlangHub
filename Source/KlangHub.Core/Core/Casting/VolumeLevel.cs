using System;

namespace KlangHub.Core.Casting
{
    public static class VolumeLevel
    {
        public const float Tolerance = 0.005f;

        public static bool IsFixed(string? controlType)
            => string.Equals(controlType, "fixed", StringComparison.OrdinalIgnoreCase);

        public static bool Same(float a, float b)
            => MathF.Abs(a - b) < Tolerance;

        public static float Quantise(float level, float stepInterval)
        {
            if (float.IsNaN(level))
                return 0f;

            if (stepInterval > 0f && float.IsFinite(stepInterval))
                level = MathF.Round(level / stepInterval) * stepInterval;

            return Math.Clamp(level, 0f, 1f);
        }

        public const int MaxCapAttempts = 3;

        public static bool ShouldPushDownToCap(int reportedPercent, int capPercent, bool isFixed, int attemptsSoFar)
            => !isFixed
               && reportedPercent > capPercent
               && attemptsSoFar < MaxCapAttempts;
    }
}
