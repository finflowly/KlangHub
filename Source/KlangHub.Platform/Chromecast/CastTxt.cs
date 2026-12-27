using System;
using System.Collections.Generic;
using System.Text.Json;

namespace KlangHub.Application
{
    public static class CastTxt
    {
        public static IReadOnlyDictionary<string, string> Parse(string? headers)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(headers))
                return map;

            foreach (var entry in Entries(headers!))
            {
                int eq = entry.IndexOf('=');
                if (eq <= 0)
                    continue;

                var key = entry[..eq].Trim();
                if (key.Length != 0 && !map.ContainsKey(key))
                    map[key] = entry[(eq + 1)..].Trim();
            }

            return map;
        }

        private static IEnumerable<string> Entries(string headers)
        {
            var trimmed = headers.TrimStart();
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                string[]? parsed = null;
                try { parsed = JsonSerializer.Deserialize<string[]>(trimmed); }
                catch (JsonException) { }
                if (parsed != null)
                    return parsed;
            }

            return headers.Split(new[] { '"', ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
        }

        public static string? Value(string? headers, string key)
            => Parse(headers).TryGetValue(key, out var v) && v.Length != 0 ? v : null;

        private static readonly string[] IdentityKeys = { "id", "md", "fn", "ca", "ve", "ic" };

        public static string IdentityFingerprint(string? headers)
        {
            var txt = Parse(headers);
            var parts = new List<string>(IdentityKeys.Length);
            foreach (var key in IdentityKeys)
                parts.Add(txt.TryGetValue(key, out var value) ? value : string.Empty);
            return string.Join("|", parts);
        }
    }
}
