using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace KlangHub.Platform.Diagnostics
{
    public sealed class DeviceLogFile : IDisposable
    {
        private const long DefaultLargestFileBytes = 16 * 1024 * 1024;

        private readonly string folder;
        private readonly long largestFileBytes;
        private readonly object gate = new();
        private StreamWriter? writer;
        private long written;
        private int rollover;
        private bool disposed;
        private bool broken;

        public DeviceLogFile(string folderIn, long largestFileBytes = DefaultLargestFileBytes)
        {
            folder = folderIn;
            this.largestFileBytes = largestFileBytes;
            Path = string.Empty;
        }

        public string Path { get; private set; }

        public void Write(string message)
        {
            if (disposed || broken || message == null)
                return;

            lock (gate)
            {
                try
                {
                    if (writer == null || written >= largestFileBytes)
                        Open();

                    if (writer == null)
                        return;

                    var line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + message;
                    writer.WriteLine(line);
                    written += line.Length + 2;
                }
                catch (Exception)
                {
                    broken = true;
                }
            }
        }

        public void Flush()
        {
            lock (gate)
            {
                try { writer?.Flush(); } catch (Exception) { broken = true; }
            }
        }

        private void Open()
        {
            try { writer?.Dispose(); } catch (Exception) {  }
            writer = null;

            Directory.CreateDirectory(folder);

            var day = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var name = rollover == 0 ? $"klanghub-{day}.log" : $"klanghub-{day}-{rollover}.log";
            rollover++;

            Path = System.IO.Path.Combine(folder, name);
            var stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            written = stream.Length;
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;

                disposed = true;
                try { writer?.Flush(); writer?.Dispose(); } catch (Exception) {  }
                writer = null;
            }
        }
    }
}
