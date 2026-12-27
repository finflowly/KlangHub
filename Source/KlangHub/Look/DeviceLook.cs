using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace KlangHub.Look
{
    public static class DeviceLook
    {
        private static readonly HashSet<string> Bars = new() { "soundbar", "hw", "beam", "arc" };
        private static readonly HashSet<string> Screens = new()
        {
            "tv", "television", "fernseher", "bravia", "shield", "streamer", "ccwgtv", "chromecast", "projector", "beamer",
        };

        public static Glyph Of(string? name, string? model, bool isGroup)
        {
            if (isGroup)
                return Glyph.Group;

            var words = Regex.Split($"{name} {model}".ToLowerInvariant(), @"[^\p{L}\p{Nd}]+");
            return words.Any(Bars.Contains) ? Glyph.Soundbar
                : words.Any(Screens.Contains) ? Glyph.Television
                : Glyph.Speaker;
        }
    }
}
