using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace KlangHub.Core.Diagnostics
{
    public sealed class LogBook
    {
        private const int MostRemembered = 500;
        private const int LongestMessage = 300;
        private static readonly TimeSpan SameStatus = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan SameFailure = TimeSpan.FromMinutes(1);

        private static readonly Regex Added = new(@"^Device added: '(?<name>.*)' \((?<ip>[^:()]+):(?<port>\d+)\)", RegexOptions.Compiled);
        private static readonly Regex Address = new(@"(?<!//)(?<![\d.])(?<ip>\d{1,3}(?:\.\d{1,3}){3})(?::(?<port>\d+))?(?![\d.]*\d)", RegexOptions.Compiled);
        private static readonly Regex Hardware = new(@"\b(?<keep>[0-9A-Fa-f]{2}(?::[0-9A-Fa-f]{2}){2})(?::[0-9A-Fa-f]{2}){3}\b", RegexOptions.Compiled);
        private static readonly Regex PlainHardware = new(@"\b(?<keep>[0-9A-Fa-f]{6})[0-9A-Fa-f]{6}(?=@)", RegexOptions.Compiled);
        private static readonly Regex DeviceId = new(@"\b(?<keep>[0-9a-fA-F]{8})(?:-[0-9a-fA-F]{4}){3}-[0-9a-fA-F]{12}\b|\b(?<keep>[0-9a-fA-F]{8})[0-9a-fA-F]{24,}\b", RegexOptions.Compiled);
        private static readonly Regex SixthVersion = new(@"\b[0-9a-fA-F]{1,4}(?::{1,2}[0-9a-fA-F]{1,4}){3,}(?:%\d+)?", RegexOptions.Compiled);
        private static readonly Regex Moving = new(@" t=-?[\d.]+s| #\d+", RegexOptions.Compiled);

        private static readonly string[] Routine =
        {
            "\"type\":\"PING\"", "\"type\":\"PONG\"", "\"type\":\"GET_STATUS\"", "\"type\":\"DEVICE_UPDATED\"", "\"type\":\"MULTIZONE_STATUS\""
        };

        private static readonly string[] OnlyDetails =
        {
            "mDNS", "eureka", "Discover", "stage: ", "Set size", "RestApi", "now-playing: ", "Phone at "
        };

        private sealed class Repeat
        {
            public DateTime Told;
            public int Kept;
        }

        private readonly object gate = new();
        private readonly Dictionary<string, string> names = new();
        private readonly Dictionary<string, (string Text, DateTime Told)> statuses = new();
        private readonly Dictionary<string, Repeat> failures = new();

        public string? Line(string? message, DateTime now, bool details)
        {
            var text = string.Join(' ', LogLine.WithoutSecrets(message).Split('\r', '\n').Select(p => p.Trim()).Where(p => p.Length > 0));
            var wire = text.StartsWith("in [", StringComparison.Ordinal) || text.StartsWith("out [", StringComparison.Ordinal);
            if (text.Length == 0 || wire && Routine.Any(r => text.Contains(r, StringComparison.Ordinal)))
                return null;

            var failure = LogLine.IsFailure(text);
            if (!details && !failure && (wire || OnlyDetails.Any(d => text.StartsWith(d, StringComparison.Ordinal))))
                return null;

            lock (gate)
            {
                text = Named(text);
                text = Shortened(text);
                var line = LogLine.Format(text, now);
                if (failure)
                    return Counted(text, line, now);

                if (wire && !IsNews(LogLine.Summarise(text), now))
                    return null;

                return wire && line.Length > LongestMessage ? line[..LongestMessage] + "…" : line;
            }
        }

        private string Named(string text)
        {
            var added = Added.Match(text);
            if (added.Success)
            {
                var ip = added.Groups["ip"].Value;
                var name = added.Groups["name"].Value;
                names[ip + ":" + added.Groups["port"].Value] = name;
                if (!text.Contains("[group]", StringComparison.Ordinal))
                    names[ip] = name;
                return text;
            }

            if (OnlyDetails.Any(d => text.StartsWith(d, StringComparison.Ordinal)))
                return text;

            return Address.Replace(text, match =>
                names.TryGetValue(match.Value, out var exact) ? exact
                : names.TryGetValue(match.Groups["ip"].Value, out var speaker) ? speaker
                : match.Value);
        }

        private static string Shortened(string text)
        {
            text = Hardware.Replace(text, "${keep}:…");
            text = PlainHardware.Replace(text, "${keep}…");
            text = DeviceId.Replace(text, "${keep}…");
            return SixthVersion.Replace(text, "ipv6");
        }

        private bool IsNews(string summary, DateTime now)
        {
            var kind = summary.Contains("RECEIVER_STATUS", StringComparison.Ordinal) ? "receiver"
                : summary.Contains("MEDIA_STATUS", StringComparison.Ordinal) ? "media" : null;
            if (kind == null)
                return true;

            var key = kind + summary[..(summary.IndexOf(']') + 1)];
            var said = Moving.Replace(summary[(summary.IndexOf(": ", StringComparison.Ordinal) + 1)..], string.Empty);
            if (statuses.TryGetValue(key, out var last) && last.Text == said && now - last.Told < SameStatus)
                return false;

            statuses[key] = (said, now);
            return true;
        }

        private string? Counted(string text, string line, DateTime now)
        {
            var key = Moving.Replace(text, string.Empty);
            if (failures.TryGetValue(key, out var earlier) && now - earlier.Told < SameFailure)
            {
                earlier.Kept++;
                return null;
            }

            if (failures.Count >= MostRemembered)
                failures.Clear();

            failures[key] = new Repeat { Told = now };
            return earlier is { Kept: > 0 }
                ? line + string.Format(CultureInfo.InvariantCulture, "   ({0} more like it)", earlier.Kept)
                : line;
        }
    }
}
