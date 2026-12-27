using System.Collections.Generic;

namespace KlangHub.Communication.Classes
{
    public class PayloadMessageBase
    {
        public string type { get; set; } = null!;
    }

    public class MessageVolume : PayloadMessageBase
    {
        public SendVolume volume { get; set; } = null!;
        public int requestId { get; set; }
    }

    public class SendVolume
    {
        public float level { get; set; }
    }

    public class MessageVolumeMute : PayloadMessageBase
    {
        public SendVolumeMute volume { get; set; } = null!;
        public int requestId { get; set; }
    }

    public class SendVolumeMute
    {
        public bool muted { get; set; }
    }

    public class MessageLaunch : PayloadMessageBase
    {
        public string appId { get; set; } = null!;
        public int requestId { get; set; }
    }

    public class MessageLoad : PayloadMessageBase
    {
        public bool autoplay { get; set; }
        public float currentTime { get; set; }
        public List<object> activeTrackIds { get; set; } = null!;
        public string repeatMode { get; set; } = null!;
        public Media media { get; set; } = null!;
        public StageHandshake customData { get; set; } = null!;
        public int requestId { get; set; }
    }

    public class MessagePause : PayloadMessageBase
    {
        public int mediaSessionId { get; set; }
        public string sessionId { get; set; } = null!;
        public int requestId { get; set; }

        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public StageHandshake? customData { get; set; }
    }

    public class MessageStageCommand : PayloadMessageBase
    {
        public string? token { get; set; }
        public string? command { get; set; }
    }

    public class MessageQuitApplication : PayloadMessageBase
    {
        public string sessionId { get; set; } = null!;
        public int requestId { get; set; }
    }

    public class MessageStatus : PayloadMessageBase
    {
        public int requestId { get; set; }
    }

    public class Media
    {
        public string contentId { get; set; } = null!;
        public string contentType { get; set; } = null!;
        public string streamType { get; set; } = null!;
        public Metadata metadata { get; set; } = null!;
    }

    public class StageHandshake
    {
        public string stageToken { get; set; } = null!;
    }

    public class Metadata
    {
        public int type { get; set; }
        public int metadataType { get; set; }
        public string title { get; set; } = null!;
        public string? artist { get; set; }
        public string? albumName { get; set; }
        public List<Image> images { get; set; } = null!;
    }

    public class Image
    {
        public string url { get; set; } = null!;
        public int width { get; set; }
        public int height { get; set; }
    }

    public class MessageLoadFailed : PayloadMessageBase
    {
        public int requestId { get; set; }
    }

    public class MessageLoadCancelled : PayloadMessageBase
    {
        public int requestId { get; set; }
    }

    public class MessageMediaStatus : PayloadMessageBase
    {
        public List<MediaStatus> status { get; set; } = null!;
        public int requestId { get; set; }
    }

    public class MediaStatus
    {
        public int mediaSessionId { get; set; }
        public double playbackRate { get; set; }
        public string playerState { get; set; } = null!;
        public string? idleReason { get; set; }
        public double currentTime { get; set; }
        public int supportedMediaCommands { get; set; }
        public Volume volume { get; set; } = null!;
        public List<object> activeTrackIds { get; set; } = null!;
        public Media media { get; set; } = null!;
        public int currentItemId { get; set; }
        public ExtendedStatus extendedStatus { get; set; } = null!;
        public string repeatMode { get; set; } = null!;
    }

    public class ExtendedStatus
    {
        public string playerState { get; set; } = null!;
        public Media media { get; set; } = null!;
    }

    public class MessageStageTrack : PayloadMessageBase
    {
        public string? token { get; set; }

        public string? title { get; set; }
        public string? artist { get; set; }
        public string? album { get; set; }
        public string? zone { get; set; }
        public string? cover { get; set; }
        public string? quality { get; set; }
        public double? duration { get; set; }
        public bool newTrack { get; set; }
    }

    public class MessageStagePosition : PayloadMessageBase
    {
        public string? token { get; set; }
        public double position { get; set; }
        public double? duration { get; set; }
        public bool? running { get; set; }
    }

    public class MessageStageState : PayloadMessageBase
    {
        public string? token { get; set; }
        public bool playing { get; set; }
    }

    public class MessageLaunchError : PayloadMessageBase
    {
        public string? reason { get; set; }

        public int requestId { get; set; }
    }

    public class MessageLaunchStatus : PayloadMessageBase
    {
        public int launchRequestId { get; set; }
        public string? status { get; set; }
    }

    public class MessageReceiverStatus : PayloadMessageBase
    {
        public int requestId { get; set; }
        public ReceiverStatus status { get; set; } = null!;
    }

    public class ReceiverStatus
    {
        public List<Application> applications { get; set; } = null!;
        public Volume volume { get; set; } = null!;
    }

    public class Volume
    {
        public string controlType { get; set; } = null!;
        public float level { get; set; }
        public bool muted { get; set; }
        public float stepInterval { get; set; }
    }

    public class Application
    {
        public string appId { get; set; } = null!;
        public string displayName { get; set; } = null!;
        public bool isIdleScreen { get; set; }
        public List<Namespaces> namespaces { get; set; } = null!;
        public string sessionId { get; set; } = null!;
        public string statusText { get; set; } = null!;
        public string transportId { get; set; } = null!;
    }

    public class Namespaces
    {
        public string name { get; set; } = null!;
    }
}
