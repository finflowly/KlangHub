using System;
using System.IO;
using System.Linq;
using KlangHub.Core.Models;

namespace KlangHub.Application.Orchestration
{
    public static class SettingsAdoption
    {
        public const int Generation = 2;

        public static string? Adopt(string ownFile, int generation = Generation)
        {
            if (HasGeneration(ownFile, generation))
                return null;

            var versions = Directory.GetParent(Path.GetDirectoryName(ownFile)!);
            if (versions is not { Exists: true })
                return null;

            var newest = versions.EnumerateDirectories()
                .Select(d => new FileInfo(Path.Combine(d.FullName, Path.GetFileName(ownFile))))
                .Where(f => f.Exists && f.Length > 0)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .FirstOrDefault();

            if (newest == null || string.Equals(newest.FullName, Path.GetFullPath(ownFile), StringComparison.OrdinalIgnoreCase))
                return null;

            Directory.CreateDirectory(Path.GetDirectoryName(ownFile)!);
            if (File.Exists(ownFile))
                File.Copy(ownFile, ownFile + ".before", overwrite: true);
            File.Copy(newest.FullName, ownFile, overwrite: true);
            File.SetLastWriteTimeUtc(ownFile, DateTime.UtcNow);
            return newest.Directory!.Name;
        }

        private static bool HasGeneration(string file, int generation)
        {
            if (!File.Exists(file))
                return false;

            try
            {
                var setting = System.Xml.Linq.XDocument.Load(file).Descendants("setting")
                    .FirstOrDefault(s => (string?)s.Attribute("name") == "Generation");
                return int.TryParse(setting?.Element("value")?.Value, out var written) && written >= generation;
            }
            catch (System.Xml.XmlException)
            {
                return false;
            }
        }

        public static SupportedStreamFormat? FormatAfterUpgrade(SupportedStreamFormat? stored, int generationBefore)
            => generationBefore < Generation && stored == SupportedStreamFormat.Flac ? SupportedStreamFormat.Flac_16bit : stored;
    }
}
