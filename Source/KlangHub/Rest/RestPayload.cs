using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace KlangHub.Rest
{
    public readonly record struct RestDevice(string Name, string State, string Volume, string Ip, string Port, string IsGroup);

    public static class RestPayload
    {
        private static readonly JsonSerializerOptions Compact = new() { WriteIndented = false };

        public static string Done(string action)
            => JsonSerializer.Serialize(new
            {
                data = new { type = "done", id = "1", attributes = new { action } }
            }, Compact);

        public static string DeviceList(IEnumerable<RestDevice> devices)
            => JsonSerializer.Serialize(new
            {
                data = devices.Select(d => new
                {
                    type = "device",
                    attributes = new
                    {
                        name = d.Name,
                        state = d.State,
                        volume = d.Volume,
                        ip = d.Ip,
                        port = d.Port,
                        isgroup = d.IsGroup
                    }
                }).ToArray()
            }, Compact);

        public static string Error(string status, string id, string? title = null)
            => JsonSerializer.Serialize(new
            {
                errors = title == null
                    ? (object)new { status, id }
                    : new { status, id, title }
            }, Compact);

        public static byte[] Http(bool ok, string body) => Http(ok ? "200 OK" : "400 Bad Request", body);

        public static byte[] Http(string status, string body)
        {
            var bodyBytes = Encoding.UTF8.GetBytes(body);
            var head = Encoding.UTF8.GetBytes(
                $"HTTP/1.1 {status}\r\n" +
                $"Content-Length: {bodyBytes.Length}\r\n" +
                "Content-Type: application/json; charset=utf-8\r\n" +
                "Connection: close\r\n" +
                "\r\n");

            var wire = new byte[head.Length + bodyBytes.Length];
            head.CopyTo(wire, 0);
            bodyBytes.CopyTo(wire, head.Length);
            return wire;
        }
    }
}
