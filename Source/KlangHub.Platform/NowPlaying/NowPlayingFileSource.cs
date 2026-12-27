using System;
using System.IO;
using System.Threading;
using KlangHub.Core.NowPlaying;

namespace KlangHub.Platform.NowPlaying
{
    public sealed class NowPlayingFileSource : INowPlayingSource
    {
        private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(300);

        private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

        private readonly string path;
        private readonly Action<string> log;
        private FileSystemWatcher? watcher;
        private Timer? debounce;
        private Timer? poll;
        private bool disposed;

        public NowPlayingFileSource(string pathIn, Action<string> logIn)
        {
            path = pathIn;
            log = logIn;
        }

        public MetadataSource Source => MetadataSource.NowPlayingFile;

        public event EventHandler<NowPlayingTrack>? Reported;

        public void Start()
        {
            if (string.IsNullOrWhiteSpace(path))
                return;

            debounce = new Timer(_ => ReadAndReport(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            poll = new Timer(_ => ReadAndReport(), null, PollInterval, PollInterval);

            try
            {
                var folder = Path.GetDirectoryName(Path.GetFullPath(path));
                var fileName = Path.GetFileName(path);
                if (folder != null && Directory.Exists(folder))
                {
                    watcher = new FileSystemWatcher(folder, fileName)
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName,
                        EnableRaisingEvents = true
                    };
                    watcher.Changed += OnFileTouched;
                    watcher.Created += OnFileTouched;
                    watcher.Renamed += OnFileTouched;
                }
            }
            catch (Exception ex)
            {
                log($"now-playing: cannot watch '{path}' ({ex.Message}) - falling back to polling it");
            }

            ReadAndReport();
        }

        private void OnFileTouched(object sender, FileSystemEventArgs e)
        {
            try { debounce?.Change(Debounce, Timeout.InfiniteTimeSpan); } catch (ObjectDisposedException) { }
        }

        private void ReadAndReport()
        {
            if (disposed)
                return;

            var track = NowPlayingFileReader.Read(path);
            if (!track.IsEmpty)
                Reported?.Invoke(this, track);
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;

            try
            {
                if (watcher != null)
                {
                    watcher.EnableRaisingEvents = false;
                    watcher.Changed -= OnFileTouched;
                    watcher.Created -= OnFileTouched;
                    watcher.Renamed -= OnFileTouched;
                    watcher.Dispose();
                }
            }
            catch (Exception ex)
            {
                log($"now-playing: could not stop watching '{path}' ({ex.Message})");
            }

            watcher = null;
            debounce?.Dispose();
            debounce = null;
            poll?.Dispose();
            poll = null;
        }
    }
}
