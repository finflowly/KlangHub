using System;
using System.IO;
using System.Text;
using KlangHub.Core.NowPlaying;

namespace KlangHub.Platform.NowPlaying
{
    public static class NowPlayingFileReader
    {
        private const int LargestSensibleFile = 64 * 1024;

        public static NowPlayingTrack Read(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return new NowPlayingTrack();

            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length == 0 || file.Length > LargestSensibleFile)
                    return new NowPlayingTrack();

                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete);

                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);

                return NowPlayingText.Parse(reader.ReadToEnd());
            }
            catch (Exception)
            {
                return new NowPlayingTrack();
            }
        }
    }
}
