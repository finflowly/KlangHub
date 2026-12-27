using System;

namespace KlangHub.Communication
{
    public static class CastReceiver
    {
        private static string appId = string.Empty;

        public static string AppId
        {
            get => appId;
            set => appId = (value ?? string.Empty).Trim();
        }

        public static bool Matches(string? configuredAppId, string? reportedAppId)
        {
            if (string.IsNullOrWhiteSpace(reportedAppId))
                return false;

            var wanted = string.IsNullOrWhiteSpace(configuredAppId)
                ? ChromeCastMessages.DefaultReceiverAppId
                : configuredAppId.Trim();

            return string.Equals(wanted, reportedAppId.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsEmpty(string? appId) => string.IsNullOrWhiteSpace(appId);

        public static bool IsWellFormed(string? appId)
        {
            if (IsEmpty(appId))
                return false;

            var id = appId!.Trim();
            if (id.Length != Length)
                return false;

            foreach (var c in id)
            {
                if (!char.IsAsciiLetterOrDigit(c))
                    return false;
            }

            return true;
        }

        public const int Length = 8;

        public static bool IsOurApplication(string? reportedAppId) => Matches(AppId, reportedAppId);
    }
}
