namespace KlangHub.Communication
{
    public enum ResumeAction
    {
        None,

        Reconnect,

        RelaunchAfterBackoff
    }

    public static class ResumeDecision
    {
        public static ResumeAction ForState(DeviceState state)
        {
            switch (state)
            {
                case DeviceState.NotConnected:
                case DeviceState.Disposed:
                case DeviceState.ConnectError:
                case DeviceState.LoadFailed:
                case DeviceState.LoadCancelled:
                case DeviceState.InvalidRequest:
                case DeviceState.Closed:
                case DeviceState.Connected:
                    return ResumeAction.Reconnect;

                case DeviceState.LaunchingApplication:
                case DeviceState.LaunchedApplication:
                case DeviceState.Idle:
                    return ResumeAction.RelaunchAfterBackoff;

                case DeviceState.AwaitingUserApproval:
                case DeviceState.ReceiverNotAvailable:
                case DeviceState.ReceiverNotFound:
                case DeviceState.ReceiverIdInvalid:
                case DeviceState.LoadingMedia:
                case DeviceState.LoadingMediaCheckFirewall:
                case DeviceState.Buffering:
                case DeviceState.Playing:
                case DeviceState.Paused:
                default:
                    return ResumeAction.None;
            }
        }
    }
}
