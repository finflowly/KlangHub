using System;

namespace KlangHub.Communication
{
    public enum LaunchApprovalStatus
    {
        Unknown,

        Pending,

        Allowed,

        NotAllowed
    }

    public static class LaunchApproval
    {
        public static LaunchApprovalStatus Parse(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return LaunchApprovalStatus.Unknown;

            return status.Trim().ToUpperInvariant() switch
            {
                "USER_PENDING_AUTHORIZATION" => LaunchApprovalStatus.Pending,
                "USER_ALLOWED" => LaunchApprovalStatus.Allowed,
                "USER_NOT_ALLOWED" => LaunchApprovalStatus.NotAllowed,
                _ => LaunchApprovalStatus.Unknown
            };
        }

        public static DeviceState? NextState(LaunchApprovalStatus status) => status switch
        {
            LaunchApprovalStatus.Pending => DeviceState.AwaitingUserApproval,
            LaunchApprovalStatus.Allowed => DeviceState.LaunchingApplication,
            LaunchApprovalStatus.NotAllowed => DeviceState.LoadCancelled,
            _ => null
        };

        public static readonly TimeSpan ApprovalWindow = TimeSpan.FromMinutes(5);

        public static bool HasWaitedTooLong(TimeSpan waited) => waited >= ApprovalWindow;
    }
}
