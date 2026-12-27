using KlangHub.Application;
using KlangHub.Communication;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace KlangHub.Discover
{
    public class DiscoveredDevice
    {
        private const string GroupIdentifier = "\"md=Google Cast Group\"";

        public string Name { get; set; } = null!;
        public string IPAddress { get; set; } = null!;

        [XmlIgnore]
        public List<string> Addresses { get; set; } = new List<string>();
        public int Port { get; set; }
        public string Protocol { get; set; } = null!;
        public string Usn { get; set; } = null!;
        public string Headers { get; set; } = null!;
        public bool AddedByDeviceInfo { get; set; }
        [XmlIgnore]
        public DeviceEureka Eureka { get; set; } = null!;
        [XmlIgnore]
        public Group Group { get; set; } = null!;
        public DeviceState DeviceState { get; set; }
        public bool IsGroup {
            get
            {
                if (Headers != null && Headers.IndexOf(GroupIdentifier) >= 0)
                    return true;

                if (Port != 8009)
                    return true;

                return false;
            }
            set
            {
                if (value)
                    Headers = GroupIdentifier;
            }
        }

        [XmlIgnore]
        public string? ModelName
        {
            get
            {
                var mf = Eureka?.DeviceInfo?.Manufacturer?.Trim();
                var md = Eureka?.DeviceInfo?.Model_name?.Trim();
                if (!string.IsNullOrEmpty(md))
                    return !string.IsNullOrEmpty(mf)
                           && md!.IndexOf(mf!, System.StringComparison.OrdinalIgnoreCase) < 0
                        ? $"{mf} {md}"
                        : md;

                return ParseModel(Headers);
            }
        }

        internal static string? ParseModel(string? headers)
        {
            if (string.IsNullOrEmpty(headers))
                return null;

            int i = headers!.IndexOf("md=", System.StringComparison.OrdinalIgnoreCase);
            if (i < 0)
                return null;

            i += 3;
            int end = headers.IndexOfAny(new[] { '"', ';', '\n', '\r' }, i);
            var model = (end < 0 ? headers[i..] : headers[i..end]).Trim();
            if (model.Length == 0 || model.Equals("Google Cast Group", System.StringComparison.OrdinalIgnoreCase))
                return null;

            return model;
        }

        public string MACAddress { get; set; } = null!;
        public string Id { get; set; } = null!;
    }
}
