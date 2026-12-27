using System.Globalization;
using Xunit;

namespace KlangHub.Tests.Core
{
    public class GermanLocalizationTests
    {
        private static readonly CultureInfo De = CultureInfo.GetCultureInfo("de");

        [Theory]
        [InlineData("Playing", "Wiedergabe")]
        [InlineData("Tab_Main_Text", "Räume")]
        [InlineData("Language", "Deutsch")]
        [InlineData("Button_ScanAgain_Text", "Räume neu suchen")]
        [InlineData("Group_Options_Text", "Einstellungen")]
        public void German_strings_resolve(string key, string expected)
        {
            Assert.Equal(expected, KlangHub.Properties.Strings.ResourceManager.GetString(key, De));
        }
    }
}
