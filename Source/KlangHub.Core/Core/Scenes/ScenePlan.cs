using System;
using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Core.Scenes
{
    public sealed record RoomNow(string Id, bool Playing, int MaxVolume);

    public enum RoomOrder { SetVolume, Start, Stop }

    public sealed record RoomStep(string RoomId, RoomOrder Order, int Volume = 0);

    public static class ScenePlan
    {
        private static readonly TimeSpan LateButStillMeant = TimeSpan.FromMinutes(5);

        public static IReadOnlyList<RoomStep> For(Scene scene, IReadOnlyList<RoomNow> rooms)
        {
            var steps = new List<RoomStep>();
            foreach (var room in rooms.Where(r => r.Playing && scene.Rooms.All(s => s.Id != r.Id)))
                steps.Add(new RoomStep(room.Id, RoomOrder.Stop));

            foreach (var wanted in scene.Rooms)
            {
                var room = rooms.FirstOrDefault(r => r.Id == wanted.Id);
                if (room == null)
                    continue;

                steps.Add(new RoomStep(room.Id, RoomOrder.SetVolume, Math.Clamp(wanted.Volume, 0, room.MaxVolume)));
                if (!room.Playing)
                    steps.Add(new RoomStep(room.Id, RoomOrder.Start));
            }

            return steps;
        }

        public static IReadOnlyList<Scene> Due(IEnumerable<Scene> scenes, DateTime last, DateTime now)
        {
            var from = now - last > LateButStillMeant ? now - LateButStillMeant : last;
            return scenes.Where(s => s.StartsAtMinute is { } minute
                    && (IsBetween(now.Date.AddMinutes(minute), s) || IsBetween(now.Date.AddDays(-1).AddMinutes(minute), s)))
                .ToList();

            bool IsBetween(DateTime at, Scene scene)
                => at > from && at <= now && (scene.Days.Count == 0 || scene.Days.Contains(at.DayOfWeek));
        }
    }
}
