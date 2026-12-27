using System;
using System.Threading.Tasks;
using KlangHub.Core.NowPlaying;
using Windows.Media.Control;

namespace KlangHub.Platform.NowPlaying
{
    public sealed class SystemMediaControlsSource : INowPlayingSource
    {
        private readonly Action<string> log;
        private GlobalSystemMediaTransportControlsSessionManager? manager;
        private GlobalSystemMediaTransportControlsSession? session;
        private bool disposed;

        public SystemMediaControlsSource(Action<string> logIn)
        {
            log = logIn;
        }

        public MetadataSource Source => MetadataSource.SystemMediaControls;

        public event EventHandler<NowPlayingTrack>? Reported;

        public void Start()
        {
            _ = Task.Run(StartAsync);
        }

        private async Task StartAsync()
        {
            try
            {
                manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                manager.CurrentSessionChanged += OnCurrentSessionChanged;
                AttachToCurrentSession();
            }
            catch (Exception ex)
            {
                log($"now-playing: Windows session manager unavailable ({ex.Message}) - carrying on without it");
            }
        }

        private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
            => AttachToCurrentSession();

        private void AttachToCurrentSession()
        {
            if (disposed)
                return;

            try
            {
                Detach();

                session = manager?.GetCurrentSession();
                if (session == null)
                    return;

                session.MediaPropertiesChanged += OnMediaPropertiesChanged;
                session.PlaybackInfoChanged += OnPlaybackInfoChanged;
                Report();
            }
            catch (Exception ex)
            {
                log($"now-playing: could not follow the current Windows session ({ex.Message})");
            }
        }

        private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args) => Report();

        private void OnPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args) => Report();

        private void Report()
        {
            _ = ReportAsync();
        }

        private async Task ReportAsync()
        {
            var current = session;
            if (current == null || disposed)
                return;

            try
            {
                var properties = await current.TryGetMediaPropertiesAsync();
                if (properties == null)
                    return;

                var timeline = current.GetTimelineProperties();

                var reading = new SmtcReading
                {
                    Title = properties.Title,
                    Artist = properties.Artist,
                    AlbumTitle = properties.AlbumTitle,
                    AlbumArtist = properties.AlbumArtist,
                    Duration = timeline.EndTime - timeline.StartTime
                };

                var track = reading.ToTrack();
                if (!track.IsEmpty)
                    Reported?.Invoke(this, track);
            }
            catch (Exception ex)
            {
                log($"now-playing: could not read the Windows session ({ex.Message})");
            }
        }

        private void Detach()
        {
            if (session == null)
                return;

            try
            {
                session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
                session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
            }
            catch (Exception ex)
            {
                log($"now-playing: could not let go of the previous Windows session ({ex.Message})");
            }

            session = null;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            Detach();

            try
            {
                if (manager != null)
                    manager.CurrentSessionChanged -= OnCurrentSessionChanged;
            }
            catch (Exception ex)
            {
                log($"now-playing: could not let go of the Windows session manager ({ex.Message})");
            }

            manager = null;
        }
    }
}
