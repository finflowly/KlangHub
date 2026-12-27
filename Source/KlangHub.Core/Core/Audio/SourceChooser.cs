using System;
using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Core.Audio
{
    public sealed record OutputLevel(string Id, string Name, AudioFlow Flow, bool IsDefault, bool ForCalls, float Peak);

    public sealed class SourceChooser
    {
        public const float Audible = 0.001f;
        public static readonly TimeSpan QuietBeforeLeaving = TimeSpan.FromSeconds(4);
        public static readonly TimeSpan SoundBeforeSwitching = TimeSpan.FromSeconds(2);
        public static readonly TimeSpan StandardSettles = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(1);

        private readonly Dictionary<string, (DateTime Since, DateTime Last)> heard = new();
        private string? standardSeen, standardUsed;
        private DateTime standardSince;

        public string? Choose(IReadOnlyList<OutputLevel> outputs, string? current, string? avoid, DateTime now)
        {
            foreach (var output in outputs.Where(o => o.Peak > Audible))
            {
                var goesOn = heard.TryGetValue(output.Id, out var span) && now - span.Last <= LongestGap;
                heard[output.Id] = (goesOn ? span.Since : now, now);
            }

            var possible = outputs.Where(o => o.Flow == AudioFlow.Render && !o.ForCalls && o.Id != avoid).ToList();
            var standard = possible.FirstOrDefault(o => o.IsDefault)?.Id;
            if (standard != null && standard != standardSeen)
                (standardSeen, standardSince) = (standard, now);
            standardUsed ??= standard;

            if (possible.All(o => o.Id != current))
            {
                standardUsed = standard ?? standardUsed;
                return standard ?? possible.FirstOrDefault()?.Id ?? current;
            }

            if (standard != null && standard != standardUsed && now - standardSince >= StandardSettles)
                return standardUsed = standard;

            if (heard.TryGetValue(current!, out var own) && now - own.Last < QuietBeforeLeaving)
                return current;

            return possible
                .Where(o => heard.TryGetValue(o.Id, out var span) && now - span.Last <= LongestGap && span.Last - span.Since >= SoundBeforeSwitching)
                .OrderByDescending(o => o.IsDefault).ThenByDescending(o => o.Peak)
                .FirstOrDefault()?.Id ?? current;
        }
    }
}
