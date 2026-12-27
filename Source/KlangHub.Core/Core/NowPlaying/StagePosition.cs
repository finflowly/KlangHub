using System;

namespace KlangHub.Core.NowPlaying
{
    public sealed record StagePosition(double Seconds, double? Duration, bool Running)
    {
        public static StagePosition? Heard(TimeSpan position, TimeSpan duration, TimeSpan sinceRead, bool running, double secondsBehindLive)
        {
            if (duration <= TimeSpan.Zero)
                return null;

            var at = position.TotalSeconds;
            if (running)
                at += Math.Max(0, sinceRead.TotalSeconds) - Math.Max(0, secondsBehindLive);
            return new StagePosition(Math.Clamp(at, 0, duration.TotalSeconds), duration.TotalSeconds, running);
        }
    }

    public enum PlayerCommand { Toggle, Next, Previous }

    public static class PlayerCommands
    {
        public static PlayerCommand? Parse(string? word) => word switch
        {
            "toggle" => PlayerCommand.Toggle,
            "next" => PlayerCommand.Next,
            "previous" => PlayerCommand.Previous,
            _ => null,
        };
    }
}
