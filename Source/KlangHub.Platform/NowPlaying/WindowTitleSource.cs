using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using KlangHub.Core.NowPlaying;

namespace KlangHub.Platform.NowPlaying
{
    public sealed class WindowTitleSource : INowPlayingSource
    {
        private static readonly string[] Players =
        {
            "clementine", "foobar2000", "aimp", "musicbee", "winamp", "deadbeef",
            "audacious", "quodlibet", "strawberry", "mpc-hc64", "mpc-hc", "mpc-be64", "mpc-be", "vlc"
        };

        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

        private readonly Action<string> log;
        private Timer? timer;
        private string lastTitle = string.Empty;
        private bool disposed;

        public WindowTitleSource(Action<string> logIn)
        {
            log = logIn;
        }

        public MetadataSource Source => MetadataSource.WindowTitle;

        public event EventHandler<NowPlayingTrack>? Reported;

        public void Start()
        {
            timer = new Timer(_ => Look(), null, TimeSpan.Zero, Interval);
        }

        private void Look()
        {
            if (disposed)
                return;

            try
            {
                foreach (var name in Players)
                {
                    var process = Process.GetProcessesByName(name).FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.MainWindowTitle));
                    if (process == null)
                        continue;

                    var title = process.MainWindowTitle;
                    if (title == lastTitle)
                        return;

                    lastTitle = title;

                    var track = PlayerWindowTitle.Parse(name, title);
                    if (!track.IsEmpty)
                        Reported?.Invoke(this, track);

                    return;
                }
            }
            catch (Exception ex)
            {
                log($"now-playing: could not read a player's window title ({ex.Message})");
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            timer?.Dispose();
            timer = null;
        }
    }
}
