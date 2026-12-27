using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using KlangHub.Core.Scenes;

namespace KlangHub.Comfort
{
    public sealed class SceneStore
    {
        private readonly string file;
        private readonly object gate = new();
        private readonly List<Scene> scenes;

        public SceneStore(string fileIn)
        {
            file = fileIn;
            scenes = Load();
        }

        public static string DefaultFile => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KlangHub", "scenes.json");

        public IReadOnlyList<Scene> All { get { lock (gate) return scenes.ToArray(); } }

        public Scene? Find(string idOrName) => All.FirstOrDefault(s => s.Id == idOrName)
            ?? All.FirstOrDefault(s => string.Equals(s.Name, idOrName, StringComparison.OrdinalIgnoreCase));

        public void Add(Scene scene) => Change(() => scenes.Add(scene));

        public void Remove(string id) => Change(() => scenes.RemoveAll(s => s.Id == id));

        public void Change(Action change)
        {
            lock (gate)
            {
                change();
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllText(file, JsonSerializer.Serialize(scenes));
            }
        }

        private List<Scene> Load()
        {
            try
            {
                return File.Exists(file) ? JsonSerializer.Deserialize<List<Scene>>(File.ReadAllText(file)) ?? new() : new();
            }
            catch (JsonException)
            {
                File.Copy(file, file + ".unreadable", overwrite: true);
                return new();
            }
        }
    }
}
