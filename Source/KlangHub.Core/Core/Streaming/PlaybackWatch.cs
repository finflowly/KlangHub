namespace KlangHub.Core.Streaming
{
    public enum PlaybackPhase { Playing, Buffering, Paused, Stopped }

    public sealed class PlaybackWatch
    {
        public const double SetbackSeconds = 0.4;
        public const double GraceSeconds = 20;
        public const double SecondsBetweenReloads = 300;

        private readonly object gate = new();
        private double? lastPosition;
        private double lastAt;
        private double playingSince;
        private double? reloadedAt;

        public double LastSetback { get; private set; }

        public bool Report(PlaybackPhase phase, double position, double at)
        {
            lock (gate)
            {
                if (phase is PlaybackPhase.Paused or PlaybackPhase.Stopped)
                {
                    lastPosition = null;
                    return false;
                }

                if (phase == PlaybackPhase.Buffering)
                    return false;

                if (lastPosition == null)
                {
                    playingSince = at;
                    lastPosition = position;
                    lastAt = at;
                    return false;
                }

                var behind = lastPosition.Value + (at - lastAt) - position;
                lastPosition = position;
                lastAt = at;

                if (behind <= SetbackSeconds || at - playingSince < GraceSeconds)
                    return false;

                LastSetback = behind;
                if (reloadedAt != null && at - reloadedAt < SecondsBetweenReloads)
                    return false;

                reloadedAt = at;
                return true;
            }
        }

        public void Restarted()
        {
            lock (gate)
                lastPosition = null;
        }
    }
}
