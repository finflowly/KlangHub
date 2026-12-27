using System;
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Google.Protobuf;
using KlangHub.Core.NowPlaying;

namespace KlangHub.Platform.Clementine
{
    public sealed class ClementineRemoteSource : INowPlayingSource
    {
        public const int Port = 5500;

        public static readonly string[] Hosts = { "::1", "127.0.0.1" };

        private const int ProtocolVersion = 21;

        private const int LargestSensibleFrame = 16 * 1024 * 1024;

        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(10);

        private readonly Action<string> log;
        private readonly CancellationTokenSource life = new();
        private bool disposed;
        private bool everConnected;

        public ClementineRemoteSource(Action<string> logIn)
        {
            log = logIn;
        }

        public MetadataSource Source => MetadataSource.PlayerRemote;

        public event EventHandler<NowPlayingTrack>? Reported;

        public event EventHandler<bool>? PlayingChanged;

        public void Start()
        {
            _ = Task.Run(() => RunAsync(life.Token));
        }

        private async Task RunAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await ListenOnce(token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    if (everConnected)
                    {
                        log($"now-playing: lost the connection to Clementine ({ex.Message}) - will try again");
                        everConnected = false;
                    }
                }

                try
                {
                    await Task.Delay(RetryDelay, token);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        private async Task ListenOnce(CancellationToken token)
        {
            using var client = await Connect(token);
            if (client == null)
                return;

            everConnected = true;
            log("now-playing: connected to Clementine's network remote");

            using var stream = client.GetStream();

            await Send(stream, new Message
            {
                Version = ProtocolVersion,
                Type = MsgType.Connect,
                RequestConnect = new RequestConnect { AuthCode = 0, SendPlaylistSongs = false, Downloader = false }
            }, token);

            while (!token.IsCancellationRequested)
            {
                var message = await Receive(stream, token);
                if (message == null)
                    return;

                Handle(message);
            }
        }

        private async Task<TcpClient?> Connect(CancellationToken token)
        {
            foreach (var host in Hosts)
            {
                var client = new TcpClient();
                try
                {
                    await client.ConnectAsync(host, Port, token);
                    return client;
                }
                catch (OperationCanceledException)
                {
                    client.Dispose();
                    throw;
                }
                catch (Exception)
                {
                    client.Dispose();
                }
            }

            return null;
        }

        private void Handle(Message message)
        {
            switch (message.Type)
            {
                case MsgType.CurrentMetainfo:
                    var track = ClementineSong.ToTrack(message.ResponseCurrentMetadata?.SongMetadata);
                    if (!track.IsEmpty)
                        Reported?.Invoke(this, track);
                    break;

                case MsgType.EngineStateChanged:
                    var state = message.ResponseEngineStateChanged?.State ?? EngineState.Empty;
                    PlayingChanged?.Invoke(this, state == EngineState.Playing);
                    break;

                default:
                    break;
            }
        }

        private static async Task Send(NetworkStream stream, Message message, CancellationToken token)
        {
            var body = message.ToByteArray();
            var frame = new byte[4 + body.Length];
            BinaryPrimitives.WriteInt32BigEndian(frame, body.Length);
            Buffer.BlockCopy(body, 0, frame, 4, body.Length);

            await stream.WriteAsync(frame, token);
            await stream.FlushAsync(token);
        }

        private static async Task<Message?> Receive(NetworkStream stream, CancellationToken token)
        {
            var header = new byte[4];
            if (!await ReadExactly(stream, header, token))
                return null;

            var length = BinaryPrimitives.ReadInt32BigEndian(header);
            if (length <= 0 || length > LargestSensibleFrame)
                return null;

            var body = new byte[length];
            if (!await ReadExactly(stream, body, token))
                return null;

            try
            {
                return Message.Parser.ParseFrom(body);
            }
            catch (InvalidProtocolBufferException)
            {
                return new Message();
            }
        }

        private static async Task<bool> ReadExactly(NetworkStream stream, byte[] buffer, CancellationToken token)
        {
            var read = 0;
            while (read < buffer.Length)
            {
                var n = await stream.ReadAsync(buffer.AsMemory(read), token);
                if (n == 0)
                    return false;

                read += n;
            }

            return true;
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            try { life.Cancel(); } catch (Exception) {  }
            life.Dispose();
        }
    }
}
