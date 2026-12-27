using System;
using System.IO;
using System.Linq;

namespace KlangHub.Platform.NowPlaying
{
    public static class CoverHunt
    {
        private static readonly string[] CoverNames = { "cover", "folder", "front", "artwork", "album" };

        private static readonly string[] PictureExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

        private static bool LooksLikeAPicture(byte[]? data)
        {
            if (data == null || data.Length < 12)
                return false;

            if (data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
                return true;

            if (data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47)
                return true;

            if (data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46)
                return true;

            if (data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46 &&
                data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
                return true;

            return data[0] == 0x42 && data[1] == 0x4D;
        }

        public static byte[]? Find(string? audioFilePath)
        {
            if (string.IsNullOrWhiteSpace(audioFilePath) || !File.Exists(audioFilePath))
                return null;

            return Embedded(audioFilePath) ?? BesideTheFile(audioFilePath);
        }

        private static byte[]? Embedded(string path)
        {
            try
            {
                var track = new ATL.Track(path);
                var picture = track.EmbeddedPictures?.FirstOrDefault();
                var data = picture?.PictureData;
                return LooksLikeAPicture(data) ? data : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static byte[]? BesideTheFile(string path)
        {
            try
            {
                var folder = Path.GetDirectoryName(Path.GetFullPath(path));
                if (folder == null || !Directory.Exists(folder))
                    return null;

                foreach (var name in CoverNames)
                {
                    foreach (var file in Directory.EnumerateFiles(folder))
                    {
                        if (!string.Equals(Path.GetFileNameWithoutExtension(file), name, StringComparison.OrdinalIgnoreCase))
                            continue;

                        if (!PictureExtensions.Contains(Path.GetExtension(file).ToLowerInvariant()))
                            continue;

                        var data = ReadPicture(file);
                        if (data != null)
                            return data;
                    }
                }

                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static byte[]? ReadPicture(string path)
        {
            try
            {
                var data = File.ReadAllBytes(path);
                return LooksLikeAPicture(data) ? data : null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
