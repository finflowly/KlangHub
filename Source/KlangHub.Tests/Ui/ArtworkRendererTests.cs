using System;
using System.Globalization;
using System.IO;
using System.Threading;
using KlangHub.Classes;
using Xunit;

namespace KlangHub.Tests.Ui
{
    public class ArtworkRendererTests : IDisposable
    {
        private readonly CultureInfo original = Thread.CurrentThread.CurrentUICulture;

        public void Dispose()
        {
            Thread.CurrentThread.CurrentUICulture = original;
            ArtworkRenderer.Invalidate();
        }

        private static void Use(string culture)
        {
            Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            ArtworkRenderer.Invalidate();
        }

        [Theory]
        [InlineData("en")]
        [InlineData("de")]
        [InlineData("el")]
        [InlineData("bg")]
        [InlineData("ga")]
        [InlineData("mt")]
        public void Renders_a_png_whatever_the_app_language_is(string culture)
        {
            Use(culture);
            var png = ArtworkRenderer.CurrentPng();

            Assert.True(png.Length > 4096, $"artwork for '{culture}' is suspiciously small: {png.Length} bytes");
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png[..4]);
        }

        [Fact]
        public void The_claim_is_the_same_wordmark_in_every_language()
        {
            const string wordmark = "ONE MUSIC · EVERY ROOM";

            foreach (var code in KlangHub.MainForm.SupportedCultures)
                Assert.Equal(wordmark, Lookup(code));

            static string Lookup(string code) =>
                KlangHub.Properties.Strings.ResourceManager.GetString(
                    "Artwork_Tagline_Text", CultureInfo.GetCultureInfo(code)) ?? string.Empty;
        }

        [Fact]
        public void No_language_has_dropped_the_key()
        {
            foreach (var code in KlangHub.MainForm.SupportedCultures)
            {
                if (code == "en")
                    continue;

                var culture = CultureInfo.GetCultureInfo(code);

                var set = KlangHub.Properties.Strings.ResourceManager.GetResourceSet(culture, true, false);
                Assert.True(set?.GetString("Artwork_Tagline_Text") != null,
                    $"'{code}' has no Artwork_Tagline_Text of its own and is falling back");
            }
        }

        [Fact]
        public void Follows_the_app_language_even_on_a_background_thread()
        {
            var previousDefault = CultureInfo.DefaultThreadCurrentUICulture;
            try
            {
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("de");
                CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("nl");
                ArtworkRenderer.Invalidate();

                string? seen = null;
                byte[]? png = null;
                var worker = new Thread(() =>
                {
                    seen = ArtworkRenderer.Culture.TwoLetterISOLanguageName;
                    png = ArtworkRenderer.CurrentPng();
                });
                worker.Start();
                worker.Join();

                Assert.Equal("nl", seen);
                Assert.NotNull(png);
            }
            finally
            {
                CultureInfo.DefaultThreadCurrentUICulture = previousDefault;
                ArtworkRenderer.Invalidate();
            }
        }

        [Fact]
        public void The_same_language_is_rendered_once_and_reused()
        {
            Use("de");
            var first = ArtworkRenderer.CurrentPng();
            var second = ArtworkRenderer.CurrentPng();

            Assert.Same(first, second);
        }
    }
}
