using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace KlangHub.Core.Diagnostics
{
    public static class DiagnosticsHeader
    {
        public static string Build(IEnumerable<KeyValuePair<string, string?>> values, DateTime now)
        {
            var rows = new List<KeyValuePair<string, string>>();
            foreach (var pair in values)
                if (!string.IsNullOrWhiteSpace(pair.Value))
                    rows.Add(new KeyValuePair<string, string>(pair.Key, pair.Value!.Trim()));

            int width = 0;
            foreach (var row in rows)
                width = Math.Max(width, row.Key.Length);

            var text = new StringBuilder();
            text.Append("=== KlangHub diagnostics ")
                .Append(now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                .AppendLine(" ===");

            foreach (var row in rows)
                text.Append("  ").Append(row.Key.PadRight(width)).Append("  ").AppendLine(row.Value);

            text.AppendLine(new string('=', 48));
            return text.ToString();
        }
    }
}
