using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace KlangHub.Classes
{
    public static class SpeakerPrefs
    {
        private sealed class Entry
        {
            public int MaxVolume { get; set; } = 100;
            public string? Room { get; set; }
        }

        private static readonly object gate = new object();
        private static Dictionary<string, Entry> map = Load();

        private static bool inMemoryOnly;

        internal static void KeepInMemoryOnly()
        {
            lock (gate)
            {
                inMemoryOnly = true;
                map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            }
        }

        private static string PathFor()
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KlangHub");
            Directory.CreateDirectory(dir);
            return Path.Combine(dir, "speakers.json");
        }

        private static Dictionary<string, Entry> Load()
        {
            try
            {
                var path = PathFor();
                if (!File.Exists(path))
                    return new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
                var json = File.ReadAllText(path);
                var d = JsonSerializer.Deserialize<Dictionary<string, Entry>>(json);
                return d != null ? new Dictionary<string, Entry>(d, StringComparer.OrdinalIgnoreCase)
                                 : new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            }
        }

        private static void Save()
        {
            if (inMemoryOnly) return;
            try { File.WriteAllText(PathFor(), JsonSerializer.Serialize(map)); }
            catch (Exception) {  }
        }

        public static string? GetRoom(string? id)
        {
            if (string.IsNullOrEmpty(id))
                return null;
            lock (gate)
            {
                if (!map.TryGetValue(id!, out var e)) return null;
                var room = e.Room?.Trim();
                return string.IsNullOrEmpty(room) ? null : room;
            }
        }

        public static void SetRoom(string? id, string? room)
        {
            if (string.IsNullOrEmpty(id))
                return;
            room = room?.Trim();
            if (room != null && room.Length > 40) room = room[..40];
            lock (gate)
            {
                if (!map.TryGetValue(id!, out var e)) map[id!] = e = new Entry();
                e.Room = string.IsNullOrEmpty(room) ? null : room;
                Save();
            }
        }

        public static int GetMaxVolume(string? id)
        {
            if (string.IsNullOrEmpty(id))
                return 100;
            lock (gate)
                return map.TryGetValue(id!, out var e) ? Math.Clamp(e.MaxVolume, 1, 100) : 100;
        }

        public static void SetMaxVolume(string? id, int maxVolume)
        {
            if (string.IsNullOrEmpty(id))
                return;
            maxVolume = Math.Clamp(maxVolume, 1, 100);
            lock (gate)
            {
                if (!map.TryGetValue(id!, out var e)) { e = new Entry(); map[id!] = e; }
                e.MaxVolume = maxVolume;
                Save();
            }
        }
    }
}
