using System;
using System.IO;
using System.Reflection;

namespace KlangHub.Classes
{
    public static class ArtworkImage
    {
        private const string ResourceName = "KlangHub.Resources.artwork.png";
        private static byte[]? cached;

        public static byte[] Bytes => ArtworkRenderer.CurrentPng();

        public static byte[] EmbeddedBytes
        {
            get
            {
                if (cached != null)
                    return cached;

                try
                {
                    var asm = Assembly.GetExecutingAssembly();
                    using var stream = asm.GetManifestResourceStream(ResourceName);
                    if (stream == null)
                        return cached = Array.Empty<byte>();

                    using var ms = new MemoryStream();
                    stream.CopyTo(ms);
                    return cached = ms.ToArray();
                }
                catch (Exception)
                {
                    return cached = Array.Empty<byte>();
                }
            }
        }
    }
}
