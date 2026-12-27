namespace KlangHub.Communication
{
    public enum LaunchFailureReason
    {
        Unknown,

        NotAllowed,

        Cancelled,

        NotAvailable,

        NotFound,

        InvalidRequest
    }

    public static class LaunchFailure
    {
        public static DeviceState NextState(LaunchFailureReason reason) => reason switch
        {
            LaunchFailureReason.NotFound => DeviceState.ReceiverNotFound,
            _ => DeviceState.ReceiverNotAvailable
        };

        public static LaunchFailureReason Parse(string? reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
                return LaunchFailureReason.Unknown;

            return reason.Trim().ToUpperInvariant() switch
            {
                "NOT_ALLOWED" => LaunchFailureReason.NotAllowed,
                "CANCELLED" or "CANCELED" => LaunchFailureReason.Cancelled,
                "NOT_AVAILABLE" => LaunchFailureReason.NotAvailable,
                "NOT_FOUND" => LaunchFailureReason.NotFound,
                "INVALID_PARAMETER" or "INVALID_PARAMS" or "INVALID_REQUEST" => LaunchFailureReason.InvalidRequest,
                _ => LaunchFailureReason.Unknown
            };
        }

        public static string Explain(LaunchFailureReason reason, bool usingCustomReceiver) => reason switch
        {
            LaunchFailureReason.NotAllowed when usingCustomReceiver =>
                "the device refused to run this receiver. While the application is unpublished it loads only on "
                + "devices registered as test devices in the Cast console - check the app id, and check that this "
                + "device is on that list and has been restarted since it was added",

            LaunchFailureReason.NotAllowed =>
                "the device refused to run Google's own receiver. It is usually already busy with another sender, "
                + "or set to refuse casting altogether",

            LaunchFailureReason.NotFound when usingCustomReceiver =>
                "the device does not know this application id. A Cast id is eight characters - check it against "
                + "the Cast console, character for character. This is not the unpublished-app case: registering "
                + "the device changes nothing while the id itself cannot be resolved",

            LaunchFailureReason.NotFound =>
                "the device does not know the application id it was asked for",

            LaunchFailureReason.NotAvailable when usingCustomReceiver =>
                "the device could not fetch this receiver. Its page has to be reachable over https from the device "
                + "itself - a hosting address that answers 404 looks exactly like this",

            LaunchFailureReason.NotAvailable =>
                "the device says this receiver application is not available to it",

            LaunchFailureReason.Cancelled =>
                "the launch was cancelled at the device - usually something else took it over",

            LaunchFailureReason.InvalidRequest when usingCustomReceiver =>
                "the device could not make sense of the launch. A Cast application id is eight characters - check "
                + "the app id for a stray space, a line break or a pasted word",

            LaunchFailureReason.InvalidRequest =>
                "the device could not make sense of the launch request",

            _ when usingCustomReceiver =>
                "the device would not start this receiver and did not say why - check the app id and whether this "
                + "device is a registered test device",

            _ =>
                "the device would not start the receiver and did not say why"
        };
    }
}
