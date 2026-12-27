using System;
using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Core.Streaming
{
    public enum SyncMove { Nudge, Jump }

    public sealed record SyncRoom(string Id, long Joined, bool Ready, double Lag, double Trim, double Pending)
    {
        public double Adjusted => Lag + Pending - Trim;
    }

    public sealed record SyncCorrection(string RoomId, double Seconds, SyncMove Move);

    public static class SyncPlan
    {
        public const double LeaveAlone = 0.0201;
        public const double NudgeUpTo = 0.3;

        public static SyncRoom? PaceMaker(IEnumerable<SyncRoom> rooms)
            => rooms.Where(r => r.Ready).OrderBy(r => r.Joined).FirstOrDefault();

        public static IReadOnlyList<SyncCorrection> For(IReadOnlyCollection<SyncRoom> rooms)
        {
            var pace = PaceMaker(rooms);
            if (pace == null)
                return Array.Empty<SyncCorrection>();

            return rooms
                .Where(r => r.Ready && r.Id != pace.Id)
                .Select(r => (r.Id, Error: pace.Adjusted - r.Adjusted))
                .Where(r => Math.Abs(r.Error) > LeaveAlone)
                .Select(r => new SyncCorrection(r.Id, r.Error, Math.Abs(r.Error) <= NudgeUpTo ? SyncMove.Nudge : SyncMove.Jump))
                .ToList();
        }

        public static double JoinAt(double now, double startDelay, double targetLag, double trim)
            => now + startDelay - (targetLag + trim);
    }
}
