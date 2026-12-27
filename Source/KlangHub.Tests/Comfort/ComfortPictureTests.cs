using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Application.Orchestration;
using KlangHub.Comfort;
using KlangHub.Core.Diagnostics;
using KlangHub.Core.Scenes;
using KlangHub.UserControls;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Comfort
{
    public class ComfortPictureTests
    {
        [Theory]
        [InlineData("de")]
        [InlineData("el")]
        public void The_windows_can_be_looked_at(string culture)
        {
            var target = Environment.GetEnvironmentVariable("KLANGHUB_PICTURES");
            Assert.SkipWhen(string.IsNullOrEmpty(target), "Set KLANGHUB_PICTURES to a folder to get pictures of the windows.");

            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try { Draw(target!, culture); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(failure);
        }

        private static void Draw(string target, string culture)
        {
            var before = KlangHub.Properties.Strings.Culture;
            KlangHub.Properties.Strings.Culture = new CultureInfo(culture);
            CultureInfo.CurrentUICulture = CultureInfo.CurrentCulture = new CultureInfo(culture);
            var folder = Directory.CreateTempSubdirectory("klanghub-pictures").FullName;
            try
            {
                var scenes = new SceneStore(Path.Combine(folder, "scenes.json"));
                scenes.Add(new Scene { Name = "Abend", Rooms = { new SceneRoom("a", "A", 30) }, StartsAtMinute = 19 * 60, Days = { DayOfWeek.Friday } });
                using var service = new ComfortService(Substitute.For<IDevices>(), new RoomPlayout(Substitute.For<ILogger>()),
                    Substitute.For<ILogger>(), scenes, new PhonePairing(Path.Combine(folder, "phones.json")));
                using var window = new Form { ClientSize = new Size(900, 1100), BackColor = KlangHub.Classes.Theme.Ink, Padding = new Padding(16) };
                window.Controls.Add(new ComfortPanel(ComfortPart.Scenes, service, new ComfortChoices(
                    () => null, _ => { }, () => new[] { "Clementine" }, _ => { }, () => false, _ => { }, () => { })) { Dock = DockStyle.Fill });
                Save(window, Path.Combine(target, $"comfort-{culture}.png"));
                using var options = new SpeakerOptionsPopup("Enchant 800", 60, null, null, 120);
                Save(options, Path.Combine(target, $"options-{culture}.png"));
            }
            finally
            {
                KlangHub.Properties.Strings.Culture = before;
                Directory.Delete(folder, true);
            }
        }

        private static void Save(Form form, string file)
        {
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-5000, -5000);
            form.ShowInTaskbar = false;
            form.Show();
            System.Windows.Forms.Application.DoEvents();
            using var picture = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(picture, new Rectangle(Point.Empty, form.Size));
            picture.Save(file);
            form.Close();
        }
    }
}
