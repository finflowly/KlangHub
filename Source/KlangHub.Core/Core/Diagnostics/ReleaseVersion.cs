using System;

namespace KlangHub.Core.Diagnostics
{
    public static class ReleaseVersion
    {
        public static Version? Parse(string? tag)
        {
            if (string.IsNullOrWhiteSpace(tag))
                return null;

            int start = -1, end = -1;
            for (int i = 0; i < tag!.Length; i++)
            {
                bool part = char.IsDigit(tag[i]) || (tag[i] == '.' && start >= 0);
                if (part && start < 0) start = i;
                if (part) end = i;
                else if (start >= 0) break;
            }

            if (start < 0)
                return null;

            var text = tag[start..(end + 1)].Trim('.');
            return Version.TryParse(text.Contains('.') ? text : text + ".0", out var version) ? version : null;
        }

        public static bool IsNewer(string? latestTag, string? current)
        {
            var latest = Parse(latestTag);
            var running = Parse(current);
            if (latest == null || running == null)
                return false;

            int parts = Math.Max(Fields(latestTag!), Fields(current!));
            return Normalise(latest, parts) > Normalise(running, parts);
        }

        private static int Fields(string tag) => Math.Clamp(tag.Split('.').Length, 2, 4);

        private static Version Normalise(Version v, int parts) => new(
            v.Major,
            v.Minor < 0 ? 0 : v.Minor,
            parts >= 3 ? Math.Max(v.Build, 0) : 0,
            parts >= 4 ? Math.Max(v.Revision, 0) : 0);
    }
}
