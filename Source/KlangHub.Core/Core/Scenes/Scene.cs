using System;
using System.Collections.Generic;

namespace KlangHub.Core.Scenes
{
    public sealed record SceneRoom(string Id, string Name, int Volume);

    public sealed class Scene
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = string.Empty;
        public List<SceneRoom> Rooms { get; set; } = new();
        public int? StartsAtMinute { get; set; }
        public List<DayOfWeek> Days { get; set; } = new();
    }
}
