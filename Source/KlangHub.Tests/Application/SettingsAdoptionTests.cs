using System;
using System.IO;
using KlangHub.Application.Orchestration;
using KlangHub.Core.Models;
using Xunit;

namespace KlangHub.Tests.Application
{
    public sealed class SettingsAdoptionTests : IDisposable
    {
        private readonly string root = Directory.CreateTempSubdirectory("klanghub-settings").FullName;

        public void Dispose() => Directory.Delete(root, recursive: true);

        private string Config(string version, string content, int daysOld)
        {
            var file = Path.Combine(root, version, "user.config");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, $"<configuration><setting name=\"Culture\"><value>{content}</value></setting></configuration>");
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(-daysOld));
            return file;
        }

        [Fact]
        public void The_last_used_settings_win_even_when_their_version_number_is_higher()
        {
            var own = Config("0.0.2.0", "old", 20);
            Config("0.0.3.0", "middle", 10);
            Config("0.0.4.0", "current", 1);

            Assert.Equal("0.0.4.0", SettingsAdoption.Adopt(own));

            Assert.Contains("current", File.ReadAllText(own));
            Assert.Contains("old", File.ReadAllText(own + ".before"));
        }

        [Fact]
        public void A_first_start_without_an_own_file_takes_them_over_too()
        {
            Config("0.0.4.0", "current", 1);
            var own = Path.Combine(root, "0.0.2.0", "user.config");

            Assert.Equal("0.0.4.0", SettingsAdoption.Adopt(own));
            Assert.Contains("current", File.ReadAllText(own));
        }

        [Fact]
        public void Settings_already_written_by_this_generation_are_left_alone()
        {
            var own = Config("0.0.2.0", "mine", 5);
            File.WriteAllText(own, "<configuration><setting name=\"Generation\"><value>2</value></setting></configuration>");
            File.SetLastWriteTimeUtc(own, DateTime.UtcNow.AddDays(-5));
            Config("0.0.4.0", "other", 1);

            Assert.Null(SettingsAdoption.Adopt(own));
            Assert.Contains("Generation", File.ReadAllText(own));
        }

        [Fact]
        public void A_brand_new_computer_has_nothing_to_take_over()
            => Assert.Null(SettingsAdoption.Adopt(Path.Combine(root, "nothing", "0.0.2.0", "user.config")));

        [Fact]
        public void The_old_recommendation_moves_to_the_new_one_once_and_a_choice_stays_a_choice()
        {
            Assert.Equal(SupportedStreamFormat.Flac_16bit, SettingsAdoption.FormatAfterUpgrade(SupportedStreamFormat.Flac, 0));
            Assert.Equal(SupportedStreamFormat.Flac, SettingsAdoption.FormatAfterUpgrade(SupportedStreamFormat.Flac, 2));
            Assert.Equal(SupportedStreamFormat.Mp3_320, SettingsAdoption.FormatAfterUpgrade(SupportedStreamFormat.Mp3_320, 0));
            Assert.Null(SettingsAdoption.FormatAfterUpgrade(null, 0));
        }
    }
}
