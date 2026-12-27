using KlangHub.Communication;

namespace KlangHub.Platform.Casting.Chromecast
{
    internal static class ChromecastStateMapper
    {
        public static PlaybackState ToPlaybackState(DeviceState state) => state switch
        {
            DeviceState.Undefined => PlaybackState.Unknown,
            DeviceState.NotConnected => PlaybackState.Disconnected,
            DeviceState.Closed => PlaybackState.Disconnected,
            DeviceState.Disposed => PlaybackState.Disconnected,
            DeviceState.Connected => PlaybackState.Connected,
            DeviceState.Idle => PlaybackState.Idle,
            DeviceState.LoadCancelled => PlaybackState.Idle,
            DeviceState.LaunchingApplication => PlaybackState.Connecting,
            DeviceState.LaunchedApplication => PlaybackState.Connecting,
            DeviceState.AwaitingUserApproval => PlaybackState.AwaitingApproval,
            DeviceState.LoadingMedia => PlaybackState.Loading,
            DeviceState.LoadingMediaCheckFirewall => PlaybackState.Loading,
            DeviceState.Buffering => PlaybackState.Buffering,
            DeviceState.Playing => PlaybackState.Playing,
            DeviceState.Paused => PlaybackState.Paused,
            DeviceState.ReceiverNotAvailable => PlaybackState.ReceiverUnavailable,
            DeviceState.ReceiverNotFound => PlaybackState.ReceiverNotFound,
            DeviceState.ReceiverIdInvalid => PlaybackState.ReceiverIdInvalid,
            DeviceState.ConnectError => PlaybackState.Error,
            DeviceState.LoadFailed => PlaybackState.Error,
            DeviceState.InvalidRequest => PlaybackState.Error,
            _ => PlaybackState.Unknown
        };
    }
}
