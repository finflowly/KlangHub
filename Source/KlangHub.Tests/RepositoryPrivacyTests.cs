using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace KlangHub.Tests
{
    public class RepositoryPrivacyTests
    {
        private static readonly Regex AnyAddress =
            new(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", RegexOptions.Compiled);

        private static readonly Regex HomeDirectory =
            new(@"[A-Za-z]:\\Users\\(?!<|%|\{)[A-Za-z0-9._-]+", RegexOptions.Compiled);

        private static readonly Regex HardwareAddress =
            new(@"\b([0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}\b", RegexOptions.Compiled);

        private static readonly HashSet<string> InventedHardwareAddresses = new(StringComparer.OrdinalIgnoreCase)
        {
            "00:00:00:00:00:00",
            "00:11:22:33:44:55",
            "A4:B1:C2:D3:E4:F5",
            "AA:BB:CC:DD:EE:FF",
        };

        private static readonly string[] ForbiddenExtensions =
            { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".pdf", ".log" };

        [Fact]
        public void No_tracked_file_carries_somebody_s_email_address()
        {
            var offenders = new List<string>();

            foreach (var (path, full) in TextFiles())
            {
                if (IsExempt(path))
                    continue;

                foreach (Match m in AnyAddress.Matches(File.ReadAllText(full)))
                {
                    if (!IsHarmlessAddress(m.Value))
                        offenders.Add($"{path}: {m.Value}");
                }
            }

            Assert.True(offenders.Count == 0,
                "An address that belongs to a person must not be committed to a public repository:\n  "
                + string.Join("\n  ", offenders.Take(20)));
        }

        [Fact]
        public void No_tracked_file_names_somebody_s_home_directory()
        {
            var offenders = new List<string>();

            foreach (var (path, full) in TextFiles())
            {
                if (IsExempt(path))
                    continue;

                foreach (Match m in HomeDirectory.Matches(File.ReadAllText(full)))
                    offenders.Add($"{path}: {m.Value}");
            }

            Assert.True(offenders.Count == 0,
                "A home directory names its owner - write %USERPROFILE% instead:\n  "
                + string.Join("\n  ", offenders.Take(20)));
        }

        [Fact]
        public void No_tracked_file_carries_a_real_hardware_address()
        {
            var offenders = new List<string>();

            foreach (var (path, full) in TextFiles())
            {
                if (IsExempt(path))
                    continue;

                foreach (Match m in HardwareAddress.Matches(File.ReadAllText(full)))
                {
                    if (!InventedHardwareAddresses.Contains(m.Value))
                        offenders.Add($"{path}: {m.Value}");
                }
            }

            Assert.True(offenders.Count == 0,
                "A MAC address identifies a particular piece of hardware in somebody's home. Use one of "
                + "the invented ones listed in this test, or add yours there if it is plainly made up:\n  "
                + string.Join("\n  ", offenders.Take(20)));
        }

        [Fact]
        public void No_screenshots_logs_or_pdfs_are_tracked_outside_the_application_itself()
        {
            var offenders = Tracked()
                .Where(p => ForbiddenExtensions.Contains(Path.GetExtension(p).ToLowerInvariant()))
                .Where(p => !IsShippedAsset(p))
                .ToList();

            Assert.True(offenders.Count == 0,
                "Screenshots, logs and PDFs carry things nobody chose to publish - an IP address, a list "
                + "of speakers, a name in a window title. .gitignore excludes them; these slipped past:\n  "
                + string.Join("\n  ", offenders.Take(20)));
        }

        private static bool IsHarmlessAddress(string candidate)
        {
            var at = candidate.LastIndexOf('@');
            if (at <= 0 || at == candidate.Length - 1)
                return true;

            var local = candidate[..at].ToLowerInvariant();
            var domain = candidate[(at + 1)..].ToLowerInvariant();

            if (domain.EndsWith(".dll") || domain.EndsWith(".exe") ||
                domain.EndsWith(".so") || domain.EndsWith(".dylib"))
                return true;

            if (local.Contains("noreply") || local.Contains("no-reply"))
                return true;

            return domain is "example.com" or "example.org" or "example.net" or "example.invalid"
                or "invalid" or "localhost" or "users.noreply.github.com";
        }

        private static bool IsExempt(string relativePath)
        {
            var p = relativePath.Replace('\\', '/');
            return p.EndsWith("RepositoryPrivacyTests.cs", StringComparison.OrdinalIgnoreCase)
                || p.EndsWith("tools/check-no-private-data.ps1", StringComparison.OrdinalIgnoreCase)
                || p.EndsWith(".gitignore", StringComparison.OrdinalIgnoreCase)
                || p.Equals("CLAUDE.md", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsShippedAsset(string relativePath)
        {
            var p = relativePath.Replace('\\', '/');
            return ShippedAssets.Any(rx => rx.IsMatch(p));
        }

        private static readonly Regex[] ShippedAssets =
        {
            new Regex(@"^Source/KlangHub/KlangHub\.ico$", RegexOptions.IgnoreCase),
            new Regex(@"^Source/KlangHub/Resources/artwork\.png$", RegexOptions.IgnoreCase),
            new Regex(@"^Source/KlangHub/UserControls/[A-Za-z]+\.png$", RegexOptions.IgnoreCase),
            new Regex(@"^installer/wizard-(small|large)(-\d+)?\.bmp$", RegexOptions.IgnoreCase),
            new Regex(@"^receiver/assets/[a-z]+\.png$", RegexOptions.IgnoreCase),
            new Regex(@"^docs/assets/app-shell\.png$", RegexOptions.IgnoreCase),
            new Regex(@"^receiver/assets/icon-\d+\.png$", RegexOptions.IgnoreCase),
        };

        [Fact]
        public void No_commit_is_signed_with_a_real_name_or_address()
        {
            var offenders = new List<string>();

            foreach (var identity in Git("log", "--branches", "--tags", "--format=%an <%ae>%n%cn <%ce>"))
            {
                if (identity.Length == 0 || IsAllowedIdentity(identity))
                    continue;

                offenders.Add(Regex.Replace(identity, @"[A-Za-z0-9._%+-]+@", "***@"));
            }

            Assert.True(offenders.Count == 0,
                "These commit identities are neither a noreply address nor the upstream author this fork "
                + "must keep attributing:" + Environment.NewLine
                + string.Join(Environment.NewLine, offenders.Distinct()));
        }

        private static bool IsAllowedIdentity(string identity)
            => identity.EndsWith("@users.noreply.github.com>", StringComparison.OrdinalIgnoreCase)
               || UpstreamAuthors.Contains(identity);

        private static readonly string[] UpstreamAuthors =
        {
            "SamDel <github@deaut.nl>",
            "SamDel <25846417+SamDel@users.noreply.github.com>",
        };

        private static IReadOnlyList<string> Git(params string[] arguments)
        {
            var start = new ProcessStartInfo("git")
            {
                WorkingDirectory = RepositoryRoot(),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var argument in arguments)
                start.ArgumentList.Add(argument);

            using var process = Process.Start(start);
            Assert.NotNull(process);
            var output = process!.StandardOutput.ReadToEnd();

            var command = string.Join(' ', arguments);
            Assert.True(process.WaitForExit(30_000), $"git {command} did not finish within 30 seconds.");
            Assert.True(process.ExitCode == 0, $"git {command} failed with exit code {process.ExitCode}.");

            return output.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
        }

        private static IEnumerable<(string Relative, string Full)> TextFiles()
        {
            var root = RepositoryRoot();
            foreach (var relative in Tracked())
            {
                var extension = Path.GetExtension(relative).ToLowerInvariant();
                if (extension is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".pdf" or ".ico"
                    or ".bin" or ".dll" or ".exe" or ".zip" or ".snk")
                    continue;

                var full = Path.Combine(root, relative);
                if (!File.Exists(full))
                    continue;

                if (new FileInfo(full).Length > 2 * 1024 * 1024)
                    continue;

                yield return (relative, full);
            }
        }

        private static IReadOnlyList<string> Tracked() => Git("ls-files");

        private static string RepositoryRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null && !Directory.Exists(Path.Combine(directory.FullName, ".git")))
                directory = directory.Parent;

            Assert.True(directory != null, "Could not find the repository root from " + AppContext.BaseDirectory);
            return directory!.FullName;
        }
    }
}
