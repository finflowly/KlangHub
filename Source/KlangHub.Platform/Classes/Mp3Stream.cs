using System;
using System.IO;
using NAudio.Lame;
using NAudio.Wave;

namespace KlangHub.Classes
{
    public class Mp3Stream : IDisposable
    {
        private readonly object gate = new object();

        private MemoryStream? output;
        private LameMP3FileWriter? writer;
        private readonly ILogger logger;
        private bool disposed;

        public Mp3Stream(WaveFormat format, SupportedStreamFormat formatSelected, ILogger loggerIn)
        {
            logger = loggerIn;
            output = new MemoryStream();
            var bitRate = formatSelected.Equals(SupportedStreamFormat.Mp3_320) ? 320 : 128;

            writer = new LameMP3FileWriter(output, format, bitRate);
        }

        public void Encode(byte[] buffer)
        {
            if (buffer == null)
                return;

            try
            {
                lock (gate)
                {
                    if (disposed || writer == null)
                        return;

                    writer.Write(buffer, 0, buffer.Length);
                }
            }
            catch (Exception ex)
            {
                logger.Log(ex, "Mp3Stream.Encode");
            }
        }

        public byte[] Read()
        {
            lock (gate)
            {
                if (disposed || output == null)
                    return Array.Empty<byte>();

                var byteArray = output.ToArray();
                output.SetLength(0);
                return byteArray;
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;

                disposed = true;

                try
                {
                    writer?.Dispose();
                }
                catch (Exception ex)
                {
                    logger.Log(ex, "Mp3Stream.Dispose(writer)");
                }
                finally
                {
                    writer = null;
                }

                try
                {
                    output?.Dispose();
                }
                catch (Exception ex)
                {
                    logger.Log(ex, "Mp3Stream.Dispose(output)");
                }
                finally
                {
                    output = null;
                }
            }

            GC.SuppressFinalize(this);
        }
    }
}
