using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using KlangHub.Platform.Diagnostics;
using Xunit;

namespace KlangHub.Tests.Platform
{
    public class DeviceLogFileTests : IDisposable
    {
        private readonly string folder = Path.Combine(Path.GetTempPath(), "klanghub-log-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            try { Directory.Delete(folder, recursive: true); } catch {  }
        }

        private static string[] ReadWhileOpen(string path)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
        }

        [Fact]
        public void Writes_a_line_with_the_time_in_front_of_it()
        {
            using var log = new DeviceLogFile(folder);
            log.Write("out [192.168.8.30:8009] [Playing]: hello");
            log.Flush();

            var line = ReadWhileOpen(log.Path).Single();

            Assert.Contains("hello", line);
            Assert.Matches(@"^\d{2}:\d{2}:\d{2}\.\d{3} ", line);
        }

        [Fact]
        public void Keeps_every_line_in_order()
        {
            using var log = new DeviceLogFile(folder);
            for (var i = 0; i < 50; i++)
                log.Write("line " + i);
            log.Flush();

            var lines = ReadWhileOpen(log.Path);

            Assert.Equal(50, lines.Length);
            Assert.Contains("line 0", lines[0]);
            Assert.Contains("line 49", lines[49]);
        }

        [Fact]
        public void Survives_being_written_from_several_threads_at_once()
        {
            using var log = new DeviceLogFile(folder);

            Parallel.For(0, 200, i => log.Write("thread line " + i));
            log.Flush();

            var lines = ReadWhileOpen(log.Path);
            Assert.Equal(200, lines.Length);
            Assert.All(lines, l => Assert.Contains("thread line ", l));
        }

        [Fact]
        public void Starts_a_new_file_rather_than_growing_without_end()
        {
            using var log = new DeviceLogFile(folder, largestFileBytes: 400);

            for (var i = 0; i < 60; i++)
                log.Write("a line that is long enough to add up quickly " + i);
            log.Flush();

            Assert.True(Directory.GetFiles(folder).Length > 1);
        }

        [Fact]
        public void A_folder_it_cannot_write_to_is_not_a_crash()
        {
            using var log = new DeviceLogFile("Z:\\nope\\nowhere");

            log.Write("this simply goes nowhere");
            log.Flush();
        }

        [Fact]
        public void A_line_reaches_the_disc_without_waiting_to_be_flushed()
        {
            using var log = new DeviceLogFile(folder);

            log.Write("this must be on disc immediately");

            Assert.Contains("this must be on disc immediately", ReadWhileOpen(log.Path).Single());
        }

        [Fact]
        public void Can_be_read_while_KlangHub_is_still_writing_it()
        {
            using var log = new DeviceLogFile(folder);
            log.Write("mid-session line");
            log.Flush();

            using var reader = new FileStream(log.Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

            Assert.True(reader.Length > 0);
        }

        [Fact]
        public void Names_the_file_after_the_day_it_covers()
        {
            using var log = new DeviceLogFile(folder);
            log.Write("x");
            log.Flush();

            Assert.Contains(DateTime.Now.ToString("yyyy-MM-dd"), Path.GetFileName(log.Path));
        }

        [Fact]
        public void Every_file_begins_with_what_wrote_it()
        {
            using var log = new DeviceLogFile(folder) { Header = () => "KlangHub 1.2.3" };
            log.WriteLine("19:00:00.000      first");

            var lines = ReadWhileOpen(log.Path);

            Assert.Contains("KlangHub 1.2.3", lines[0]);
            Assert.Equal("19:00:00.000      first", lines[1]);
        }

        [Fact]
        public void A_new_day_gets_its_own_file_and_old_files_go()
        {
            var day = new DateTime(2026, 12, 27, 23, 59, 0);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "klanghub-2026-12-01.log"), "old");
            File.WriteAllText(Path.Combine(folder, "klanghub-2026-12-20.log"), "recent");
            File.WriteAllText(Path.Combine(folder, "klanghub-notes.log"), "mine");
            using var log = new DeviceLogFile(folder) { Now = () => day };

            log.WriteLine("before midnight");
            day = day.AddMinutes(2);
            log.WriteLine("after midnight");

            Assert.Equal("klanghub-2026-12-28.log", Path.GetFileName(log.Path));
            Assert.False(File.Exists(Path.Combine(folder, "klanghub-2026-12-01.log")));
            Assert.True(File.Exists(Path.Combine(folder, "klanghub-2026-12-20.log")));
            Assert.True(File.Exists(Path.Combine(folder, "klanghub-notes.log")));
        }
    }
}
