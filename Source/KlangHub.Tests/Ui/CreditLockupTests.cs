using System.Globalization;
using Xunit;

namespace KlangHub.Tests.Ui
{
    public class CreditLockupTests
    {
        private const string Credit = "Developed in the Matrix by Neo & Trinity · 2026";

        [Fact]
        public void The_credit_is_the_same_english_line_in_every_language()
        {
            foreach (var code in KlangHub.MainForm.SupportedCultures)
                Assert.Equal(Credit, LookupCredit(code));
        }

        [Fact]
        public void The_ampersand_survives_the_resource_lookup()
        {
            Assert.Contains("Neo & Trinity", LookupCredit("en"));
            Assert.DoesNotContain("&amp;", LookupCredit("en"));
        }

        [Fact]
        public void No_language_has_dropped_the_credit()
        {
            foreach (var code in KlangHub.MainForm.SupportedCultures)
            {
                if (code == "en")
                    continue;

                var culture = CultureInfo.GetCultureInfo(code);

                var set = KlangHub.Properties.Strings.ResourceManager.GetResourceSet(culture, true, false);
                Assert.True(set?.GetString("Label_Credit_Text") != null,
                    $"'{code}' has no Label_Credit_Text of its own and is falling back");
            }
        }

        private static string LookupCredit(string code) =>
            KlangHub.Properties.Strings.ResourceManager.GetString(
                "Label_Credit_Text", CultureInfo.GetCultureInfo(code)) ?? string.Empty;
    }
}
