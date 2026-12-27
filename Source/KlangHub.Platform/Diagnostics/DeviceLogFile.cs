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
        private DateTime day;
        private bool disposed;
        private bool broken;

        public DeviceLogFile(string folderIn, long largestFileBytes = DefaultLargestFileBytes)
        {
            folder = folderIn;
            this.largestFileBytes = largestFileBytes;
            Path = string.Empty;
        }

        public string Path { get; private set; }

        public Func<string>? Header { get; init; }

        public int DaysKept { get; init; } = 14;

        internal Func<DateTime> Now { get; init; } = () => DateTime.Now;

        public void Write(string message)
        {
            if (message != null)
                WriteLine(Now().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + message);
        }

        public void WriteLine(string line)
        {
            if (disposed || broken || line == null)
                return;

            lock (gate)
            {
                try
                {
                    if (writer == null || written >= largestFileBytes || Now().Date != day)
                        Open();

                    if (writer == null)
                        return;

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

            var today = Now().Date;
            if (today != day)
            {
                rollover = 0;
                DeleteOldFiles(today);
            }

            day = today;
            var date = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var name = rollover == 0 ? $"klanghub-{date}.log" : $"klanghub-{date}-{rollover}.log";
            rollover++;

            Path = System.IO.Path.Combine(folder, name);
            var stream = new FileStream(Path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
            written = stream.Length;
            if (Header?.Invoke() is { Length: > 0 } header)
                writer.WriteLine("--- " + header + " ---");
        }

        private void DeleteOldFiles(DateTime today)
        {
            foreach (var file in Directory.GetFiles(folder, "klanghub-????-??-??*.log"))
            {
                var date = System.IO.Path.GetFileName(file).Substring("klanghub-".Length, 10);
                if (!DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var written)
                    || written >= today.AddDays(-DaysKept))
                    continue;

                try { File.Delete(file); } catch (Exception) {  }
            }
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
