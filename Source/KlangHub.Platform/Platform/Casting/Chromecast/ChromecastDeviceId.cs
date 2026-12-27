using KlangHub.Discover;

namespace KlangHub.Platform.Casting.Chromecast
{
    internal static class ChromecastDeviceId
    {
        private const string PlaceholderMac = "00:00:00:00:00:00";

        public static string From(DiscoveredDevice device)
        {
            if (device == null) return string.Empty;
            if (!string.IsNullOrEmpty(device.Usn)) return device.Usn;
            if (!string.IsNullOrEmpty(device.MACAddress) && device.MACAddress != PlaceholderMac)
                return device.MACAddress;
            if (!string.IsNullOrEmpty(device.IPAddress)) return $"{device.IPAddress}:{device.Port}";
            return device.Id ?? string.Empty;
        }
    }
}
