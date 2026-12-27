using System;
using System.IO;
using Xunit;

namespace KlangHub.Tests.Ui
{
    public class HelpLinkTests
    {
        [Fact]
        public void The_help_link_is_an_https_github_url()
        {
            Assert.True(Uri.TryCreate(KlangHub.MainForm.HelpUrl, UriKind.Absolute, out var url),
                $"the help link is not an absolute URL: '{KlangHub.MainForm.HelpUrl}'");
            Assert.Equal(Uri.UriSchemeHttps, url!.Scheme);
            Assert.Equal("github.com", url.Host);
        }

        [Fact]
        public void The_help_link_points_at_a_document_that_exists_in_this_repository()
        {
            var full = Path.Combine(RepositoryRoot(),
                LinkedFile().Replace('/', Path.DirectorySeparatorChar));

            Assert.True(File.Exists(full),
                $"the help link points at '{LinkedFile()}', which is not in the repository.");
        }

        [Fact]
        public void The_help_document_says_something_about_the_settings_the_link_came_from()
        {
            var text = File.ReadAllText(Path.Combine(RepositoryRoot(),
                LinkedFile().Replace('/', Path.DirectorySeparatorChar)));

            Assert.Contains("Settings", text, StringComparison.OrdinalIgnoreCase);
        }

        private static string LinkedFile()
        {
            var url = new Uri(KlangHub.MainForm.HelpUrl);
            var segments = url.AbsolutePath.Trim('/').Split('/');

            Assert.True(segments.Length > 4 && segments[2] == "blob",
                $"the help link is not a link to a file in the repository: '{url}'. A wiki page cannot be "
                + "verified from here - that is how the dead one survived.");

            return string.Join('/', segments[4..]);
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
