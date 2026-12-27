using System;
using System.Net;

namespace KlangHub.Rest
{
    public static class RestCaller
    {
        public static bool MayControlTheSpeakers(string request)
        {
            var lines = request.Split("\r\n");
            for (var i = 1; i < lines.Length && lines[i].Length > 0; i++)
            {
                var colon = lines[i].IndexOf(':');
                if (colon <= 0)
                    continue;

                var name = lines[i][..colon].Trim().ToLowerInvariant();
                var value = lines[i][(colon + 1)..].Trim();

                var fine = name switch
                {
                    "host" => IsThisComputer("http://" + value),
                    "origin" or "referer" => IsThisComputer(value),
                    "sec-fetch-site" => value.Equals("none", StringComparison.OrdinalIgnoreCase)
                        || value.Equals("same-origin", StringComparison.OrdinalIgnoreCase),
                    _ => true
                };

                if (!fine)
                    return false;
            }

            return true;
        }

        private static bool IsThisComputer(string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var uri))
                return false;

            if (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
                return true;

            return IPAddress.TryParse(uri.Host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip);
        }
    }
}
