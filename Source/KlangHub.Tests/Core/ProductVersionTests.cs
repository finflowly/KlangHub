using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using KlangHub.Core.Diagnostics;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class ProductVersionTests
    {
        [Fact]
        public void Every_place_that_states_the_version_states_the_same_one()
        {
            var props = Single(@"<Version>([0-9.]+)</Version>", Read("Source/Directory.Build.props"));
            var assemblyInfo = Single(@"AssemblyVersion\(""([0-9.]+)""\)", Read("Source/KlangHub/Properties/AssemblyInfo.cs"));
            var fileVersion = Single(@"AssemblyFileVersion\(""([0-9.]+)""\)", Read("Source/KlangHub/Properties/AssemblyInfo.cs"));

            var installer = Read("installer/KlangHub.iss");
            var appVersion = Single(@"#define AppVersion\s+""([0-9.]+)""", installer);
            var sourceDir = Single(@"#define SourceDir\s+""[^""]*KlangHub-([0-9.]+)-win-x64""", installer);
            var versionInfo = Single(@"VersionInfoVersion=([0-9.]+)", installer);

            Assert.Equal(props, assemblyInfo);
            Assert.Matches("^" + Regex.Escape(props) + @"\.\d+$", fileVersion);
            Assert.Equal(props, appVersion);

            Assert.Equal(props, sourceDir);

            Assert.Equal(fileVersion, versionInfo);
        }

        [Fact]
        public void The_built_application_carries_that_same_version()
        {
            var props = Single(@"<Version>([0-9.]+)</Version>", Read("Source/Directory.Build.props"));
            var built = typeof(KlangHub.MainForm).Assembly.GetName().Version;

            Assert.NotNull(built);
            Assert.Equal(props, $"{built!.Major}.{built.Minor}.{built.Build}");
        }

        [Fact]
        public void A_local_build_is_never_asked_to_downgrade_to_the_published_release()
        {
            Assert.False(ReleaseVersion.IsNewer("v0.0.1", "0.0.2"));
            Assert.False(ReleaseVersion.IsNewer("0.0.1", "0.0.2"));

            Assert.True(ReleaseVersion.IsNewer("v0.0.2", "0.0.1"));
            Assert.False(ReleaseVersion.IsNewer("v0.0.2", "0.0.2"));
        }

        private static string Read(string relative) =>
            File.ReadAllText(Path.Combine(RepositoryRoot(), relative.Replace('/', Path.DirectorySeparatorChar)));

        private static string Single(string pattern, string text)
        {
            var match = Regex.Match(text, pattern);
            Assert.True(match.Success, "no match for " + pattern);
            return match.Groups[1].Value;
        }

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
