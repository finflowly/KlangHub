using System.Collections.Generic;
using System.Linq;

namespace KlangHub.Platform.Audio
{
    internal static class CaptureOrder
    {
        private const int MostReturns = 5;

        public static IReadOnlyList<string> For(IEnumerable<(string Id, AudioFlow Flow)> present, string? chosen, string? standard)
            => present
                .Where(e => e.Id == chosen || e.Flow == AudioFlow.Render)
                .OrderByDescending(e => e.Id == chosen)
                .ThenByDescending(e => e.Id == standard)
                .Select(e => e.Id)
                .ToList();

        public static bool ShouldReturn(string? used, string? chosen, bool chosenIsPresent, int returnsTried)
            => used != null && !string.IsNullOrEmpty(chosen) && used != chosen && chosenIsPresent && returnsTried < MostReturns;
    }
}
