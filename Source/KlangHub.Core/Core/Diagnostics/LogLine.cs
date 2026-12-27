using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace KlangHub.Core.Diagnostics
{
    public static class LogLine
    {
        private static readonly Regex EmbeddedTime = new(
            @"^(?<lead>(in|out|ex)?\s*)\[\d{1,2}[:.]\d{2}[:.]\d{2}\]\s*",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static readonly Regex PlayerState = new("\"playerState\":\"(?<v>[A-Z_]+)\"", RegexOptions.Compiled);
        private static readonly Regex CurrentTime = new("\"currentTime\":(?<v>-?[0-9.]+)", RegexOptions.Compiled);
        private static readonly Regex VolumeLevel = new("\"level\":(?<v>-?[0-9.eE+-]+)", RegexOptions.Compiled);
        private static readonly Regex VolumeMuted = new("\"muted\":(?<v>true|false)", RegexOptions.Compiled);
        private static readonly Regex DisplayName = new("\"displayName\":\"(?<v>[^\"]*)\"", RegexOptions.Compiled);
        private static readonly Regex Session = new("\"sessionId\":\"(?<v>[^\"]*)\"", RegexOptions.Compiled);
        private static readonly Regex Request = new("\"requestId\":(?<v>\\d+)", RegexOptions.Compiled);
        private static readonly Regex ErrorCode = new("\"detailedErrorCode\":(?<v>\\d+)", RegexOptions.Compiled);

        private static readonly Regex ApplicationId = new("\"appId\":\"(?<v>[^\"]*)\"", RegexOptions.Compiled);

        private static readonly Regex SessionToken = new("\"(?<n>stageToken|token)\":\"[^\"]*\"", RegexOptions.Compiled);
        private static readonly Regex AddressSecret = new(@"(?<lead>(?:[?&]|\\u0026)k=)[A-Za-z0-9_\-.~%+/=]+", RegexOptions.Compiled);

        public enum Severity { Info, Warning, Error }

        public static string Format(string? message, DateTime now)
        {
            var text = WithoutSecrets((message ?? string.Empty).Trim());
            text = EmbeddedTime.Replace(text, "${lead}");

            var marker = SeverityOf(text) switch
            {
                Severity.Error => " ERR ",
                Severity.Warning => " WRN ",
                _ => "     ",
            };

            return now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + marker + Summarise(text);
        }

        public static string WithoutSecrets(string? message)
        {
            var text = message ?? string.Empty;
            if (text.Length == 0)
                return text;

            text = SessionToken.Replace(text, "\"${n}\":\"<redacted>\"");
            text = AddressSecret.Replace(text, "${lead}<redacted>");
            return ApplicationId.Replace(text, match => "\"appId\":\"" + DescribeAppId(match.Groups["v"].Value) + "\"");
        }

        public static string DescribeAppId(string? appId)
        {
            var id = (appId ?? string.Empty).Trim();
            if (id.Length == 0)
                return string.Empty;

            if (string.Equals(id, DefaultReceiverAppId, StringComparison.OrdinalIgnoreCase))
                return DefaultReceiverAppId;

            if (id.StartsWith("<custom, ", StringComparison.Ordinal) && id.EndsWith(">", StringComparison.Ordinal))
                return id;

            return "<custom, " + id.Length + " chars>";
        }

        private const string DefaultReceiverAppId = "CC1AD845";

        public static bool IsFailure(string? message) => SeverityOf(message) != Severity.Info;

        public static Severity SeverityOf(string? message)
        {
            var text = message ?? string.Empty;
            if (text.StartsWith("ex ", StringComparison.Ordinal) || text.StartsWith("ex:", StringComparison.Ordinal))
                return Severity.Error;

            if (text.Contains("\"type\":\"ERROR\"", StringComparison.Ordinal)
                || text.StartsWith("NO AUDIO", StringComparison.Ordinal))
                return Severity.Error;

            if (text.Contains("\"type\":\"LAUNCH_ERROR\"", StringComparison.Ordinal)
                || text.Contains("LAUNCH_ERROR", StringComparison.Ordinal) && text.Contains("\"reason\"", StringComparison.Ordinal))
                return Severity.Error;

            if (text.Contains("[ConnectError]", StringComparison.Ordinal)
                || text.Contains("Disconnected", StringComparison.Ordinal)
                || text.Contains("Connection closed", StringComparison.Ordinal)
                || text.Contains("LoadFailed", StringComparison.Ordinal)
                || text.Contains("loading the stream again", StringComparison.Ordinal)
                || text.StartsWith("Capture lost", StringComparison.Ordinal))
                return Severity.Warning;

            return Severity.Info;
        }

        public static string? ExplainErrorCode(int code) => code switch
        {
            100 => "the receiver could not identify the problem",
            101 => "playback was aborted",
            102 => "the receiver could not decode the stream - a broken or unsupported bitstream",
            103 => "the receiver lost the connection to the stream",
            104 => "the receiver does not support this format",
            110 => "the receiver's own buffer failed",
            905 => "loading was interrupted",
            906 => "loading failed",
            _ => null,
        };

        public static string Summarise(string message)
        {
            var error = ErrorCode.Match(message);
            if (error.Success && int.TryParse(error.Groups["v"].Value, out var code))
            {
                var meaning = ExplainErrorCode(code);
                return meaning == null ? message : message + "   <- " + meaning;
            }

            if (message.Contains("\"type\":\"MEDIA_STATUS\"", StringComparison.Ordinal))
            {
                var head = HeadOf(message);
                var state = PlayerState.Match(message);
                if (!state.Success)
                    return head + "MEDIA_STATUS (empty)" + RequestOf(message);

                var position = CurrentTime.Match(message);
                var seconds = position.Success
                    && double.TryParse(position.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var t)
                        ? " t=" + t.ToString("F1", CultureInfo.InvariantCulture) + "s"
                        : string.Empty;

                return head + "MEDIA_STATUS " + state.Groups["v"].Value + seconds + VolumeOf(message) + RequestOf(message);
            }

            if (message.Contains("\"type\":\"RECEIVER_STATUS\"", StringComparison.Ordinal))
                return HeadOf(message) + "RECEIVER_STATUS" + ApplicationOf(message) + VolumeOf(message) + RequestOf(message);

            return message;
        }

        private static string ApplicationOf(string message)
        {
            var id = ApplicationId.Match(message);
            if (!id.Success)
                return string.Empty;

            var name = DisplayName.Match(message);
            var session = Session.Match(message);
            return " app=" + (name.Success ? name.Groups["v"].Value : id.Groups["v"].Value)
                + (session.Success ? " session=" + session.Groups["v"].Value : string.Empty);
        }

        private static string HeadOf(string message)
        {
            int brace = message.IndexOf('{');
            return brace <= 0 ? string.Empty : message[..brace].TrimEnd() + " ";
        }

        private static string VolumeOf(string message)
        {
            var level = VolumeLevel.Match(message);
            if (!level.Success)
                return string.Empty;

            var text = double.TryParse(level.Groups["v"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)
                ? " vol=" + v.ToString("F2", CultureInfo.InvariantCulture)
                : " vol=" + level.Groups["v"].Value;

            var muted = VolumeMuted.Match(message);
            return muted.Success && muted.Groups["v"].Value == "true" ? text + " muted" : text;
        }

        private static string RequestOf(string message)
        {
            var id = Request.Match(message);
            return id.Success ? " #" + id.Groups["v"].Value : string.Empty;
        }
    }
}
