using System;
using System.IO;

namespace KlangHub.Platform.Audio
{
    internal sealed class NonSeekableForwardingStream : Stream
    {
        private readonly MemoryStream sink = new MemoryStream();
        private readonly object gate = new object();

        public override bool CanWrite => true;
        public override bool CanRead => false;
        public override bool CanSeek => false;

        public override void Write(byte[] buffer, int offset, int count)
        {
            lock (gate)
            {
                sink.Write(buffer, offset, count);
            }
        }

        public byte[] Drain()
        {
            lock (gate)
            {
                var bytes = sink.ToArray();
                sink.SetLength(0);
                return bytes;
            }
        }

        public override void Flush() { }

        public override void Close() { }

        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
