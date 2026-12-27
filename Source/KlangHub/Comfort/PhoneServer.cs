using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using KlangHub.Application;
using KlangHub.Streaming;

namespace KlangHub.Comfort
{
    public sealed class PhoneServer : IDisposable
    {
        public const int Port = 27273;

        private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        private readonly IRoomsRemote rooms;
        private readonly PhonePairing pairing;
        private readonly ILogger logger;
        private readonly HttpRequestIntake intake = new("PhoneServer");

        public PhoneServer(IRoomsRemote roomsIn, PhonePairing pairingIn, ILogger loggerIn)
        {
            rooms = roomsIn;
            pairing = pairingIn;
            logger = loggerIn;
        }

        public void Start(IPAddress address)
        {
            new Thread(() => intake.Listen(new IPEndPoint(address, Port), (socket, request) =>
            {
                using (socket)
                {
                    socket.SendTimeout = 10000;
                    var from = (socket.RemoteEndPoint as IPEndPoint)?.Address ?? IPAddress.None;
                    socket.Send(Answer(request, from));
                }
            }, logger)) { IsBackground = true, Name = "Phone Server" }.Start();
        }

        public byte[] Answer(string request, IPAddress from)
        {
            var lines = request.Split("\r\n");
            var first = lines[0].Split(' ');
            if (first.Length < 2 || !IsHome(from))
                return Reply("403 Forbidden", "{}");

            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in lines.Skip(1).TakeWhile(l => l.Length > 0))
            {
                var colon = line.IndexOf(':');
                if (colon > 0)
                    headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
            }

            if (!IsAddressed(headers.GetValueOrDefault("Host")))
                return Reply("403 Forbidden", "{}");

            var (method, path) = (first[0], first[1]);
            if (method == "GET" && path == "/")
                return Page(CultureOf(headers.GetValueOrDefault("Accept-Language")));

            if (method == "POST" && path == "/pair")
            {
                var token = pairing.Pair(headers.GetValueOrDefault("X-Code") ?? string.Empty, from.ToString());
                logger.Log(token == null ? $"Phone at {from}: wrong code." : $"Phone at {from}: connected.");
                return token == null ? Reply("403 Forbidden", "{}") : Reply("200 OK", JsonSerializer.Serialize(new { token }, Json));
            }

            if (!pairing.Knows(headers.GetValueOrDefault("X-Token")))
                return Reply("401 Unauthorized", "{}");

            if (method == "GET" && path == "/state")
                return Reply("200 OK", JsonSerializer.Serialize(rooms.State(), Json));

            return method == "POST" && Act(path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(WebUtility.UrlDecode).ToArray()!)
                ? Reply("200 OK", "{}")
                : Reply("404 Not Found", "{}");
        }

        private bool Act(string[] parts)
        {
            switch (parts)
            {
                case ["start", var id]: return rooms.StartRoom(id);
                case ["stop", var id]: return rooms.StopRoom(id);
                case ["stop"]: rooms.StopAll(); return true;
                case ["scene", var id]: return rooms.StartScene(id);
                case ["volume", var id, var level] when int.TryParse(level, out var percent) && percent is >= 0 and <= 100:
                    return rooms.SetVolume(id, percent);
                case ["sleep", var minutes] when int.TryParse(minutes, out var wanted) && wanted is >= 0 and <= 600:
                    rooms.Sleep(wanted);
                    return true;
                default: return false;
            }
        }

        internal static bool IsHome(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();
            if (IPAddress.IsLoopback(address))
                return true;
            var b = address.GetAddressBytes();
            return b.Length == 4 && (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] is >= 16 and <= 31
                                     || b[0] == 169 && b[1] == 254);
        }

        private static bool IsAddressed(string? host)
            => host != null && Uri.TryCreate("http://" + host, UriKind.Absolute, out var uri)
               && IPAddress.TryParse(uri.Host, out var ip) && IsHome(ip);

        private static CultureInfo CultureOf(string? accepted)
        {
            foreach (var wish in (accepted ?? string.Empty).Split(','))
            {
                var code = wish.Split(';')[0].Trim().Split('-')[0].ToLowerInvariant();
                if (MainForm.SupportedCultures.Contains(code))
                    return new CultureInfo(code);
            }

            return Properties.Strings.Culture ?? CultureInfo.CurrentUICulture;
        }

        private static byte[] Page(CultureInfo culture)
        {
            string Text(string key) => Properties.Strings.ResourceManager.GetString(key, culture) ?? key;
            var texts = JsonSerializer.Serialize(new
            {
                code = Text("Phone_Code_Text"),
                connect = Text("Phone_Connect_Text"),
                wrong = Text("Phone_WrongCode_Text"),
                offline = Text("Phone_Offline_Text"),
                scenes = Text("Comfort_Scenes_Text"),
                sleep = Text("Comfort_Sleep_Text"),
                minutes = Text("Comfort_SleepMinutes_Text"),
                running = Text("Comfort_SleepRunning_Text"),
                cancel = Text("Comfort_Cancel_Text"),
                stop = Text("Comfort_Stop_Text"),
                start = Text("Comfort_Start_Text"),
            });
            return Reply("200 OK", PhonePage.Html.Replace("%LANG%", culture.TwoLetterISOLanguageName).Replace("%TEXTS%", texts),
                         "text/html; charset=utf-8");
        }

        private static byte[] Reply(string status, string body, string type = "application/json; charset=utf-8")
        {
            var content = Encoding.UTF8.GetBytes(body);
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: {type}\r\nContent-Length: {content.Length}\r\n"
                + "Cache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Options: DENY\r\nReferrer-Policy: no-referrer\r\n"
                + "Content-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src 'self'\r\n"
                + "Connection: close\r\n\r\n");
            return head.Concat(content).ToArray();
        }

        public void Dispose() => intake.Stop();
    }
}
