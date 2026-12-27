using System;
using System.Linq;
using System.Text;
using KlangHub.Core.Streaming;

namespace KlangHub.Streaming
{
    public static class ArtworkHttp
    {
        public static bool IsArtworkRequest(string httpRequest)
        {
            if (string.IsNullOrEmpty(httpRequest))
                return false;

            var firstLine = httpRequest.Split('\n').FirstOrDefault() ?? string.Empty;
            var parts = firstLine.Split(' ');
            if (parts.Length < 2)
                return false;

            var target = parts[1];
            var path = target;
            var query = string.Empty;
            var split = target.IndexOf('?');
            if (split >= 0)
            {
                path = target.Substring(0, split);
                query = target.Substring(split + 1);
            }

            if (!path.StartsWith("/artwork", StringComparison.OrdinalIgnoreCase))
                return false;

            return SessionSecret.Matches(ValueOf(query, "k"));
        }

        private static string? ValueOf(string query, string name)
        {
            foreach (var pair in query.Split('&'))
            {
                var equals = pair.IndexOf('=');
                if (equals < 0)
                    continue;

                if (string.Equals(pair.Substring(0, equals), name, StringComparison.Ordinal))
                    return pair.Substring(equals + 1);
            }

            return null;
        }

        public static string SecretQuery => "k=" + SessionSecret.Value;

        private static string ContentTypeOf(byte[] image)
        {
            if (image.Length >= 3 && image[0] == 0xFF && image[1] == 0xD8 && image[2] == 0xFF)
                return "image/jpeg";

            if (image.Length >= 3 && image[0] == 0x47 && image[1] == 0x49 && image[2] == 0x46)
                return "image/gif";

            if (image.Length >= 12 && image[0] == 0x52 && image[1] == 0x49 && image[2] == 0x46 && image[3] == 0x46 &&
                image[8] == 0x57 && image[9] == 0x45 && image[10] == 0x42 && image[11] == 0x50)
                return "image/webp";

            return "image/png";
        }

        public static byte[] BuildImageResponse(byte[] png)
        {
            png ??= Array.Empty<byte>();

            var header = new StringBuilder();
            header.Append("HTTP/1.0 200 OK\r\n");
            header.Append($"Content-Type: {ContentTypeOf(png)}\r\n");
            header.Append($"Content-Length: {png.Length}\r\n");
            header.Append("Cache-Control: no-cache\r\n");
            header.Append("Access-Control-Allow-Origin: *\r\n");
            header.Append("Connection: close\r\n");
            header.Append("\r\n");

            var headerBytes = Encoding.ASCII.GetBytes(header.ToString());
            var response = new byte[headerBytes.Length + png.Length];
            Buffer.BlockCopy(headerBytes, 0, response, 0, headerBytes.Length);
            Buffer.BlockCopy(png, 0, response, headerBytes.Length, png.Length);
            return response;
        }
    }
}
