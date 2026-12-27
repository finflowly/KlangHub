using System.Linq;
using System.Windows.Forms;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Classes;
using KlangHub.Core.Casting;
using KlangHub.Core.Models;
using KlangHub.Core.Audio;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Ui
{
    public class BufferComboTests
    {
        private static MainForm NewForm() => new MainForm(
            Substitute.For<IApplicationLogic>(),
            Substitute.For<IDevices>(),
            Substitute.For<IAudioCaptureEngine>(),
            Substitute.For<KlangHub.Core.Diagnostics.ILogger>(),
            Substitute.For<ICastProvider>());

        private static ComboBox BufferCombo(MainForm form) =>
            (ComboBox)form.Controls.Find("cmbBufferInSeconds", searchAllChildren: true).Single();

        [Fact]
        public void The_default_is_visible_when_the_setting_is_applied_before_the_lists_are_filled()
        {
            using var form = NewForm();

            form.SetExtraBufferInSeconds(RecommendedDefaults.ExtraBufferSeconds);

            var combo = BufferCombo(form);
            Assert.NotEmpty(combo.Items.Cast<object>());
            Assert.NotEqual(-1, combo.SelectedIndex);
            Assert.NotNull(combo.SelectedItem);

            Assert.False(string.IsNullOrWhiteSpace(combo.SelectedItem!.ToString()),
                "the buffer field would be blank on screen");
            Assert.Contains("10", combo.SelectedItem!.ToString()!);

            Assert.Equal(RecommendedDefaults.ExtraBufferSeconds, form.GetExtraBufferInSeconds());
        }

        [Theory]
        [InlineData(0)]
        [InlineData(3)]
        [InlineData(10)]
        [InlineData(20)]
        public void A_stored_value_shows_up(int seconds)
        {
            using var form = NewForm();

            form.SetExtraBufferInSeconds(seconds);

            var combo = BufferCombo(form);
            Assert.NotEqual(-1, combo.SelectedIndex);
            Assert.Equal(seconds, form.GetExtraBufferInSeconds());
            Assert.Contains(seconds.ToString(), combo.SelectedItem!.ToString()!);
        }

        [Fact]
        public void Applying_the_setting_repeatedly_does_not_grow_the_list()
        {
            using var form = NewForm();

            form.SetExtraBufferInSeconds(10);
            var afterFirst = BufferCombo(form).Items.Count;
            form.SetExtraBufferInSeconds(5);
            form.SetExtraBufferInSeconds(10);

            Assert.Equal(afterFirst, BufferCombo(form).Items.Count);
            Assert.Equal(10, form.GetExtraBufferInSeconds());
        }

        [Fact]
        public void Switching_language_leaves_the_value_visible()
        {
            using var form = NewForm();
            form.SetExtraBufferInSeconds(10);
            var before = BufferCombo(form).SelectedIndex;

            form.SetCulture("de");
            form.SetCulture("en");

            var combo = BufferCombo(form);
            Assert.Equal(before, combo.SelectedIndex);
            Assert.NotNull(combo.SelectedItem);
            Assert.False(string.IsNullOrWhiteSpace(combo.SelectedItem!.ToString()));
            Assert.Equal(10, form.GetExtraBufferInSeconds());
        }

        [Fact]
        public void The_list_holds_the_existing_steps_and_no_invented_ones()
        {
            using var form = NewForm();
            form.SetExtraBufferInSeconds(10);

            var values = BufferCombo(form).Items.Cast<ComboboxItem>()
                .Select(i => (int)i.Value)
                .ToArray();

            Assert.Equal(Enumerable.Range(0, 21).ToArray(), values);
        }
    }
}
