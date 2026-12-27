using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Google.Protobuf;
using KlangHub.ProtocolBuffer;
using KlangHub.Communication.Classes;
using KlangHub.Core.Casting;
using KlangHub.Core.NowPlaying;
using KlangHub.Communication.Interfaces;
using System.Text.Json;

namespace KlangHub.Communication
{
    public class ChromeCastMessages : IChromeCastMessages
    {
        private const string namespaceConnect = "urn:x-cast:com.google.cast.tp.connection";
        private const string namespaceHeartbeat = "urn:x-cast:com.google.cast.tp.heartbeat";
        private const string namespaceReceiver = "urn:x-cast:com.google.cast.receiver";
        private const string namespaceMedia = "urn:x-cast:com.google.cast.media";

        public CastMessage GetVolumeSetMessage(Volume volume, int requestId, string? sourceId = null, string? destinationId = null)
        {
            if (volume == null)
                return null!;

            var volumeMessage = new MessageVolume
            {
                type = "SET_VOLUME",
                volume = new SendVolume
                {
                    level = volume.level
                },
                requestId = requestId
            };
            return GetCastMessage(volumeMessage, namespaceReceiver, sourceId, destinationId);
        }

        public CastMessage GetVolumeMuteMessage(bool muted, int requestId, string? sourceId = null, string? destinationId = null)
        {
            var volumeMessage = new MessageVolumeMute
            {
                type = "SET_VOLUME",
                volume = new SendVolumeMute
                {
                    muted = muted
                },
                requestId = requestId
            };
            return GetCastMessage(volumeMessage, namespaceReceiver, sourceId, destinationId);
        }

        public CastMessage GetConnectMessage(string? sourceId = null, string? destinationId = null)
        {
            return GetCastMessage(new PayloadMessageBase { type = "CONNECT" }, namespaceConnect, sourceId, destinationId);
        }

        public CastMessage GetCloseMessage()
        {
            return GetCastMessage(new PayloadMessageBase { type = "CLOSE" }, namespaceConnect, null, null);
        }

        public const string DefaultReceiverAppId = "CC1AD845";

        public string ReceiverAppId
        {
            get => receiverAppId ?? CastReceiver.AppId;
            set => receiverAppId = value;
        }

        private string? receiverAppId;

        public CastMessage GetLaunchMessage(int requestId)
        {
            var appId = string.IsNullOrWhiteSpace(ReceiverAppId) ? DefaultReceiverAppId : ReceiverAppId.Trim();
            var message = new MessageLaunch { type = "LAUNCH", appId = appId, requestId = requestId };
            return GetCastMessage(message, namespaceReceiver);
        }

        public CastMessage GetLoadMessage(string streamingUrl, string sourceId, string destinationId, int requestId, CastMediaMetadata meta, string stageToken)
        {
            RequireToken(stageToken);

            var images = new List<Image>();
            if (!string.IsNullOrWhiteSpace(meta.ImageUrl))
                images.Add(new Image { url = meta.ImageUrl, width = 1280, height = 1280 });

            var message = new MessageLoad
            {
                type = "LOAD",
                autoplay = true,
                currentTime = 0,
                activeTrackIds = new List<object>(),
                repeatMode = "REPEAT_OFF",
                media = new Media
                {
                    contentId = streamingUrl,
                    contentType = meta.ContentType,
                    streamType = "LIVE",
                    metadata = new Metadata
                    {
                        type = 0,
                        metadataType = 3,
                        title = meta.Title,
                        artist = meta.Subtitle,
                        albumName = meta.Album,
                        images = images
                    },
                },
                customData = new StageHandshake { stageToken = stageToken.Trim() },
                requestId = requestId
            };
            return GetCastMessage(message, namespaceMedia, sourceId, destinationId);
        }

        public CastMessage GetPauseMessage(string sessionId, int mediaSessionId, int requestId, string sourceId, string destinationId, string? stageToken = null)
        {
            return GetCastMessage(new MessagePause { type = "PAUSE", sessionId = sessionId, mediaSessionId = mediaSessionId, requestId = requestId, customData = Handshake(stageToken) }, namespaceMedia, sourceId, destinationId);
        }

        public CastMessage GetPlayMessage(string sessionId, int mediaSessionId, int requestId, string sourceId, string destinationId, string? stageToken = null)
        {
            return GetCastMessage(new MessagePause { type = "PLAY", sessionId = sessionId, mediaSessionId = mediaSessionId, requestId = requestId, customData = Handshake(stageToken) }, namespaceMedia, sourceId, destinationId);
        }

        private static StageHandshake? Handshake(string? stageToken)
            => StageToken.IsUsable(stageToken) ? new StageHandshake { stageToken = stageToken!.Trim() } : null;

        public CastMessage GetPingMessage()
        {
            return GetCastMessage(new PayloadMessageBase { type = "PING" }, namespaceHeartbeat);
        }

        public CastMessage GetPongMessage()
        {
            return GetCastMessage(new PayloadMessageBase { type = "PONG" }, namespaceHeartbeat);
        }

        public CastMessage GetReceiverStatusMessage(int requestId)
        {
            return GetCastMessage(new MessageStatus { type = "GET_STATUS", requestId = requestId }, namespaceReceiver);
        }

        public CastMessage GetMediaStatusMessage(int requestId, string sourceId, string destinationId)
        {
            return GetCastMessage(new MessageStatus { type = "GET_STATUS", requestId = requestId }, namespaceMedia, sourceId, destinationId);
        }

        public CastMessage GetStopMessage(string sessionId, int mediaSessionId, int requestId, string sourceId, string destinationId)
        {
            return GetCastMessage(new MessagePause { type = "STOP", sessionId = sessionId, mediaSessionId = mediaSessionId, requestId = requestId }, namespaceMedia, sourceId, destinationId);
        }

        public CastMessage GetQuitApplicationMessage(string sessionId, int requestId)
        {
            var message = new MessageQuitApplication { type = "STOP", sessionId = sessionId, requestId = requestId };
            return GetCastMessage(message, namespaceReceiver);
        }

        public const string namespaceStage = "urn:x-cast:de.klanghub.stage";

        private static readonly JsonSerializerOptions stageJson = new()
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        public CastMessage GetStageTrackMessage(StageUpdate update, string sourceId, string destinationId, string stageToken)
        {
            RequireToken(stageToken);

            var message = new MessageStageTrack
            {
                type = "track",
                token = stageToken.Trim(),
                title = update.Title,
                artist = update.Artist,
                album = update.Album,
                zone = update.Zone,
                cover = update.Cover,
                quality = update.Quality,
                duration = update.Duration,
                newTrack = update.NewTrack
            };

            return GetStageMessage(message, sourceId, destinationId);
        }

        public CastMessage GetStagePositionMessage(double position, double? duration, string sourceId, string destinationId, string stageToken, bool? running = null)
        {
            RequireToken(stageToken);

            var message = new MessageStagePosition { type = "position", token = stageToken.Trim(), position = position, duration = duration, running = running };
            return GetStageMessage(message, sourceId, destinationId);
        }

        public CastMessage GetStageStateMessage(bool playing, string sourceId, string destinationId, string stageToken)
        {
            RequireToken(stageToken);

            var message = new MessageStageState { type = "state", token = stageToken.Trim(), playing = playing };
            return GetStageMessage(message, sourceId, destinationId);
        }

        private static void RequireToken(string? stageToken)
        {
            if (!StageToken.IsUsable(stageToken))
                throw new ArgumentException(
                    "A stage message needs this session's token; the receiver drops anything else.", nameof(stageToken));
        }

        private CastMessage GetStageMessage(PayloadMessageBase message, string sourceId, string destinationId)
        {
            var json = JsonSerializer.Serialize(message, message.GetType(), stageJson);
            return new CastMessage
            {
                ProtocolVersion = CastMessage.Types.ProtocolVersion.Castv210,
                SourceId = sourceId,
                DestinationId = destinationId,
                PayloadType = CastMessage.Types.PayloadType.String,
                Namespace = namespaceStage,
                PayloadUtf8 = json
            };
        }

        public CastMessage GetCastMessage(PayloadMessageBase message, string msgNamespace, string? sourceId = null, string? destinationId = null)
        {
            if (string.IsNullOrWhiteSpace(sourceId)) sourceId = "sender-0";
            if (string.IsNullOrWhiteSpace(destinationId)) destinationId = "receiver-0";

            string jsonMessage = JsonSerializer.Serialize(message, message.GetType());
            return new CastMessage
            {
                ProtocolVersion = CastMessage.Types.ProtocolVersion.Castv210,
                SourceId = sourceId,
                DestinationId = destinationId,
                PayloadType = CastMessage.Types.PayloadType.String,
                Namespace = msgNamespace,
                PayloadUtf8 = jsonMessage
            };
        }

        public byte[] MessageToByteArray(CastMessage message)
        {
            if (message == null)
                return new byte[0];

            var bufMsg = message.ToByteArray();

            var bufLen = new byte[4];
            bufLen = BitConverter.GetBytes(bufMsg.Length);
            bufLen = bufLen.Reverse().ToArray();

            return bufLen.Concat(bufMsg).ToArray();
        }
    }
}
