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
        private string? lastTitle;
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
                lastTitle = track.Title;
                if (!track.IsEmpty)
                    Reported?.Invoke(this, track);
            }
            catch (Exception ex)
            {
                log($"now-playing: could not read the Windows session ({ex.Message})");
            }
        }

        public StagePosition? PositionOf(NowPlayingTrack shown, double secondsBehindLive)
        {
            var current = session;
            if (current == null || disposed || !string.Equals(lastTitle, shown.Title, StringComparison.OrdinalIgnoreCase))
                return null;

            try
            {
                var timeline = current.GetTimelineProperties();
                var running = current.GetPlaybackInfo().PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                return StagePosition.Heard(timeline.Position - timeline.StartTime, timeline.EndTime - timeline.StartTime,
                                           DateTimeOffset.Now - timeline.LastUpdatedTime, running, secondsBehindLive);
            }
            catch (Exception ex)
            {
                log($"now-playing: could not read the position ({ex.Message})");
                return null;
            }
        }

        public void Send(PlayerCommand command)
        {
            var current = session;
            if (current == null || disposed)
                return;

            _ = SendAsync(current, command);
        }

        private async Task SendAsync(GlobalSystemMediaTransportControlsSession current, PlayerCommand command)
        {
            try
            {
                var done = command switch
                {
                    PlayerCommand.Next => await current.TrySkipNextAsync(),
                    PlayerCommand.Previous => await current.TrySkipPreviousAsync(),
                    _ => await current.TryTogglePlayPauseAsync(),
                };
                log($"now-playing: {command} from the television {(done ? "done" : "refused by the player")}");
            }
            catch (Exception ex)
            {
                log($"now-playing: {command} from the television failed ({ex.Message})");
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
