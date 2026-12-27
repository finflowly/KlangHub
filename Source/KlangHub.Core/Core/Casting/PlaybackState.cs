namespace KlangHub.Core.Casting
{
    public enum PlaybackState
    {
        Unknown,
        Disconnected,
        Connecting,
        Connected,
        Idle,
        Loading,
        Buffering,
        Playing,
        Paused,

        AwaitingApproval,

        ReceiverUnavailable,

        ReceiverNotFound,

        ReceiverIdInvalid,

        Error
    }
}
