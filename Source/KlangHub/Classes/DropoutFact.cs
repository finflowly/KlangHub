using System.Globalization;
using KlangHub.Core.Casting;
using KlangHub.Core.Streaming;

namespace KlangHub.Classes
{
    public static class DropoutFact
    {
        public static DeviceFact For(DropoutSummary summary)
            => new(DeviceFactKind.Dropouts, string.Format(CultureInfo.CurrentCulture,
                Properties.Strings.Detail_DropoutsFormat_Text,
                summary.Count,
                summary.Played.TotalHours.ToString("0.0", CultureInfo.CurrentCulture),
                summary.PerHour?.ToString("0.0", CultureInfo.CurrentCulture) ?? "–"));
    }
}
