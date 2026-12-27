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
            public string? Format { get; set; }
            public int DelayMs { get; set; }
            public double? StartDelay { get; set; }
        }

        private static readonly object gate = new object();
        private static Dictionary<string, Entry> map = Load();

        private static string? pathForTests;

        internal static void UseFile(string? path)
        {
            lock (gate)
            {
                pathForTests = path;
                map = Load();
            }
        }

        private static string PathFor()
        {
            if (pathForTests != null)
                return pathForTests;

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
            try { File.WriteAllText(PathFor(), JsonSerializer.Serialize(map)); }
            catch (Exception) {  }
        }

        public const int MaxDelayMs = 5000;

        public static event Action<string>? FormatChanged;
        public static event Action<string>? DelayChanged;

        public static SupportedStreamFormat? GetFormat(string? id)
            => Enum.TryParse<SupportedStreamFormat>(Read(id, e => e.Format), out var format) ? format : null;

        public static void SetFormat(string? id, SupportedStreamFormat? format) => Change(id, e => e.Format = format?.ToString(), () => FormatChanged?.Invoke(id!));

        public static int GetDelayMs(string? id) => Math.Clamp(Read(id, e => e.DelayMs), 0, MaxDelayMs);

        public static void SetDelayMs(string? id, int milliseconds)
            => Change(id, e => e.DelayMs = Math.Clamp(milliseconds, 0, MaxDelayMs), () => DelayChanged?.Invoke(id!));

        public static double? GetStartDelay(string? id) => Read(id, e => e.StartDelay);

        public static void SetStartDelay(string? id, double seconds) => Change(id, e => e.StartDelay = Math.Round(seconds, 3));

        private static T? Read<T>(string? id, Func<Entry, T?> read)
        {
            if (string.IsNullOrEmpty(id))
                return default;
            lock (gate)
                return map.TryGetValue(id!, out var e) ? read(e) : default;
        }

        private static void Change(string? id, Action<Entry> change, Action? tell = null)
        {
            if (string.IsNullOrEmpty(id))
                return;
            lock (gate)
            {
                if (!map.TryGetValue(id!, out var e))
                    map[id!] = e = new Entry();
                var before = JsonSerializer.Serialize(e);
                change(e);
                if (JsonSerializer.Serialize(e) == before)
                    return;
                Save();
            }

            tell?.Invoke();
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
