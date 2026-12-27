using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using KlangHub.Application;
using KlangHub.Application.Interfaces;
using KlangHub.Classes;
using KlangHub.Core.Audio;
using KlangHub.Core.Casting;
using KlangHub.Core.Models;
using KlangHub.Look;
using KlangHub.UserControls;
using NSubstitute;
using Xunit;

namespace KlangHub.Tests.Ui
{
    [Collection("SpeakerPrefs")]
    public class SnapshotTests
    {
        private const string FolderVariable = "KLANGHUB_SNAPSHOTS";

        private sealed class QuietForm : MainForm
        {
            public QuietForm(ICastProvider provider, IApplicationLogic? logic = null) : base(logic ?? Substitute.For<IApplicationLogic>(), Substitute.For<IDevices>(),
                                      Substitute.For<IAudioCaptureEngine>(), Substitute.For<KlangHub.Core.Diagnostics.ILogger>(),
                                      provider)
            {
                StartPosition = FormStartPosition.Manual;
                ShowInTaskbar = false;
                Location = new Point(-20000, -20000);
            }

            protected override bool ShowWithoutActivation => true;
        }

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr window, IntPtr target, uint flags);

        private static string Folder => Environment.GetEnvironmentVariable(FolderVariable) ?? string.Empty;

        private static void Save(Form form, string name)
        {
            for (int i = 0; i < 6; i++)
            {
                System.Windows.Forms.Application.DoEvents();
                Thread.Sleep(20);
            }
            using var image = new Bitmap(form.Width, form.Height);
            using (var g = Graphics.FromImage(image))
            {
                var target = g.GetHdc();
                PrintWindow(form.Handle, target, 2);
                g.ReleaseHdc(target);
            }
            image.Save(Path.Combine(Folder, name + ".png"), ImageFormat.Png);
        }

        private static void Paint(Control control, string name)
        {
            control.CreateControl();
            using var image = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(image, new Rectangle(Point.Empty, control.Size));
            image.Save(Path.Combine(Folder, name + ".png"), ImageFormat.Png);
        }

        private static IDevice Speaker(string name, string model, PlaybackState state, float volume,
                                       bool muted = false, bool group = false, string? room = null)
        {
            var device = Substitute.For<IDevice, IPlaybackSession>();
            var session = (IPlaybackSession)device;
            device.GetFriendlyName().Returns(name);
            session.Device.Returns(new CastDeviceDescriptor("snapshot-" + name, name, ProviderId.Chromecast, group)
            {
                Model = model,
                MemberCount = group ? 3 : 0,
            });
            session.State.Returns(state);
            session.StatusText.Returns(string.Empty);
            if (room != null) SpeakerPrefs.SetRoom("snapshot-" + name, room);
            sessions["snapshot-" + name] = session;
            loud.Add(() => session.VolumeChanged += Raise.Event<EventHandler<VolumeStatus>>(session, new VolumeStatus(volume, muted, 0.02f)));
            return device;
        }

        private static readonly List<Action> loud = new();
        private static readonly Dictionary<string, IPlaybackSession> sessions = new();

        private static byte[] Cover()
        {
            using var image = new Bitmap(400, 400);
            using (var g = Graphics.FromImage(image))
            {
                g.Clear(Color.FromArgb(0x23, 0x3A, 0x4A));
                using var sun = new SolidBrush(Color.FromArgb(0xE0, 0x7A, 0x4C));
                g.FillEllipse(sun, 110, 90, 180, 180);
                using var sea = new SolidBrush(Color.FromArgb(0x15, 0x22, 0x30));
                g.FillRectangle(sea, 0, 230, 400, 170);
            }
            using var stream = new MemoryStream();
            image.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }

        [Fact]
        public void Every_view_can_be_looked_at_without_a_speaker()
        {
            if (!Directory.Exists(Folder))
                Assert.Skip($"set {FolderVariable} to an existing folder outside the repository to get pictures");

            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    Draw();
                    DrawEnlarged();
                    DrawFrontPage();
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(50)), "drawing did not finish");
            Assert.Null(failure);
        }

        private static void SaveWithoutFrame(Form form, string name)
        {
            Save(form, name);
            var path = Path.Combine(Folder, name + ".png");
            var side = (form.Width - form.ClientSize.Width) / 2;
            using var whole = new Bitmap(new MemoryStream(File.ReadAllBytes(path)));
            using var window = whole.Clone(new Rectangle(side, 1, whole.Width - 2 * side, whole.Height - side - 1), PixelFormat.Format24bppRgb);
            window.Save(path, ImageFormat.Png);
        }

        private static void DrawFrontPage()
        {
            loud.Clear();
            var provider = Substitute.For<ICastProvider>();
            provider.CreateSession(Arg.Any<CastDeviceDescriptor>()).Returns(call => sessions[call.Arg<CastDeviceDescriptor>().Id]);
            using var form = new QuietForm(provider);
            form.ApplyTheme(null, true);
            form.SetCulture("en");
            form.Show();
            form.Location = new Point(-20000, -20000);
            form.ClientSize = new Size(1200, 700);

            form.AddDevice(Speaker("Shelf speaker", "Example Speaker", PlaybackState.Playing, 0.34f, room: "Living room"));
            form.AddDevice(Speaker("Television", "Example TV", PlaybackState.Playing, 0.28f, room: "Living room"));
            form.AddDevice(Speaker("Kitchen radio", "Example Mini", PlaybackState.Playing, 0.22f, room: "Kitchen"));
            form.AddDevice(Speaker("Desk speaker", "Example Mini", PlaybackState.Connected, 0.3f, room: "Study"));
            form.AddDevice(Speaker("Bedside", "Example Mini", PlaybackState.Connected, 0.15f, muted: true, room: "Bedroom"));
            form.AddDevice(Speaker("Whole house", "Google Cast Group", PlaybackState.Connected, 0.3f, group: true));
            foreach (var raise in loud) raise();
            form.SetStreamFormat(SupportedStreamFormat.Flac_16bit);
            Pump(1100);
            form.ShowNowPlaying("Evening Light", "Example Quartet", Cover());
            var random = new Random(7);
            for (int i = 0; i < 200; i++)
            {
                AudioWave.Shared.Feed((float)(0.05 + 0.75 * Math.Abs(Math.Sin(i / 5.0)) * random.NextDouble()));
                AudioWave.Shared.Advance();
            }
            SaveWithoutFrame(form, "app-shell");
        }

        private static void Draw()
        {
            SpeakerPrefs.UseFile(Path.Combine(Folder, "speakers-" + Guid.NewGuid().ToString("N") + ".json"));
            var provider = Substitute.For<ICastProvider>();
            provider.CreateSession(Arg.Any<CastDeviceDescriptor>()).Returns(call => sessions[call.Arg<CastDeviceDescriptor>().Id]);
            var home = Path.Combine(Folder, "comfort-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(home);
            var scenes = new KlangHub.Comfort.SceneStore(Path.Combine(home, "scenes.json"));
            scenes.Add(new KlangHub.Core.Scenes.Scene { Name = "Abend", Rooms = { new KlangHub.Core.Scenes.SceneRoom("a", "A", 30) }, StartsAtMinute = 19 * 60, Days = { DayOfWeek.Friday } });
            using var service = new KlangHub.Comfort.ComfortService(Substitute.For<IDevices>(),
                new KlangHub.Application.Orchestration.RoomPlayout(Substitute.For<KlangHub.Core.Diagnostics.ILogger>()),
                Substitute.For<KlangHub.Core.Diagnostics.ILogger>(), scenes, new KlangHub.Comfort.PhonePairing(Path.Combine(home, "phones.json")));
            var logic = Substitute.For<IApplicationLogic>();
            logic.OnlyThisApp.Returns((string?)null);
            logic.CreateComfortPanel(Arg.Any<KlangHub.Comfort.ComfortPart>()).Returns(call => new KlangHub.Comfort.ComfortPanel(call.Arg<KlangHub.Comfort.ComfortPart>(), service, new KlangHub.Comfort.ComfortChoices(
                () => null, _ => { }, () => new[] { "Clementine" }, _ => { }, () => false, _ => { }, () => { })));
            using var form = new QuietForm(provider, logic);
            form.ApplyTheme(null, true);
            form.SetCulture("de");
            form.Show();
            form.Location = new Point(-20000, -20000);
            Save(form, "0-empty");

            form.AddDevice(Speaker("Enchant 1300", "Enchant 1300", PlaybackState.Playing, 0.38f, room: "Wohnzimmer"));
            form.AddDevice(Speaker("Fernseher", "TCL C735", PlaybackState.Playing, 0.24f, room: "Wohnzimmer"));
            form.AddDevice(Speaker("Citation One", "Citation One", PlaybackState.Connected, 0.3f, room: "Küche"));
            form.AddDevice(Speaker("Schlafzimmer", "Nest Mini", PlaybackState.Connected, 0.15f, muted: true, room: "Schlafzimmer"));
            form.AddDevice(Speaker("Büro", "Nest Audio", PlaybackState.Error, 0.5f));
            form.AddDevice(Speaker("Alle Räume", "Google Cast Group", PlaybackState.Connecting, 0.42f, group: true));
            foreach (var raise in loud) raise();
            form.SetStreamFormat(SupportedStreamFormat.Flac);

            var random = new Random(7);
            for (int i = 0; i < 200; i++)
            {
                AudioWave.Shared.Feed((float)(0.05 + 0.75 * Math.Abs(Math.Sin(i / 5.0)) * random.NextDouble()));
                AudioWave.Shared.Advance();
            }

            form.ClientSize = new Size(1200, 800);
            form.ShowNowPlaying(null, null, null);
            Pump(1100);
            Save(form, "1-rooms-no-track");
            form.ShowNowPlaying("Teardrop", "Massive Attack", Cover());
            Save(form, "2-rooms");
            form.SetGroupByRoom(true);
            Save(form, "3-by-room");
            form.ClientSize = new Size(760, 720);
            Save(form, "4-narrow");
            form.SetGroupByRoom(false);
            form.ClientSize = new Size(1200, 800);

            var rail = Find<NavRail>(form);
            form.SetLogDeviceCommunication(true);
            rail.Step(1);
            Save(form, "15-scenes");
            rail.Step(1);
            form.SetSource(null, true);
            form.AddRecordingDevices(new()
            {
                new("a", "Lautsprecher (Realtek Audio)", KlangHub.Core.Audio.AudioFlow.Render, 48000, 2),
                new("b", "Kopfhörer (USB DAC)", KlangHub.Core.Audio.AudioFlow.Render, 48000, 2),
                new("c", "Mikrofon (Webcam)", KlangHub.Core.Audio.AudioFlow.Capture, 48000, 1),
            }, new("a", "Lautsprecher (Realtek Audio)", KlangHub.Core.Audio.AudioFlow.Render, 48000, 2));
            Save(form, "5-settings-top");
            form.FollowOutputs(new KlangHub.Core.Audio.OutputLevel[]
            {
                new("a", "Lautsprecher (Realtek Audio)", KlangHub.Core.Audio.AudioFlow.Render, true, false, 0.35f),
                new("b", "Kopfhörer (USB DAC)", KlangHub.Core.Audio.AudioFlow.Render, false, false, 0f),
                new("c", "Mikrofon (Webcam)", KlangHub.Core.Audio.AudioFlow.Capture, false, false, 0.01f),
            }, DateTime.UtcNow);
            Save(form, "5-settings-top");
            var sections = Find<SectionList>(form);
            sections.Go(1);
            Save(form, "6-settings-behaviour");
            sections.Go(2);
            Save(form, "16-settings-rooms");
            sections.Go(3);
            Save(form, "17-settings-television");
            sections.Go(4);
            Save(form, "7-settings-end");
            form.ClientSize = new Size(760, 720);
            sections.Go(0);
            Save(form, "8-settings-narrow");
            form.ClientSize = new Size(1200, 800);

            rail.Step(1);
            foreach (var line in new[]
            {
                "Stream format set to Pcm 48000 24 bit",
                "in Enchant 1300 {\"type\":\"PONG\"}",
                "Capture latency 10.0 ms, MMCSS \"Pro Audio\"",
                "Fernseher [ConnectError] no answer, next try in 5 s",
                "ex Device.Load: the receiver refused the stream",
                "now-playing: Massive Attack - Teardrop",
            }) form.Log(line);
            Save(form, "9-log");

            var options = new SpeakerOptionsPopup("Enchant 1300", 70, "Wohnzimmer", null, 45) { Location = new Point(-20000, -20000) };
            options.Show();
            Save(options, "10-options");
            options.Dispose();
            using var details = new SpeakerDetailsPopup("Enchant 1300", new[]
            {
                new DeviceFact(DeviceFactKind.Type, DeviceFact.TypeSpeaker), new DeviceFact(DeviceFactKind.Model, "Enchant 1300"),
                new DeviceFact(DeviceFactKind.AudioFormats, "FLAC, WAV, MP3"), new DeviceFact(DeviceFactKind.Network, "WLAN"),
                new DeviceFact(DeviceFactKind.VolumeStep, "2 %"),
            }) { Location = new Point(-20000, -20000) };
            Paint(details, "11-details");

            using var menu = DarkMenu.Create();
            foreach (var (name, plays) in new[] { ("Enchant 1300", true), ("Fernseher", true), ("Citation One", false), ("Beenden", false) })
                menu.Items.Add(new ToolStripMenuItem(name) { Checked = plays });
            menu.Size = menu.GetPreferredSize(Size.Empty);
            Paint(menu, "12-tray");
        }

        private static void DrawEnlarged()
        {
            KlangHub.Look.Ui.ZoomForPictures = 1.5f;
            using var form = new QuietForm(Substitute.For<ICastProvider>());
            form.ApplyTheme(null, true);
            form.Show();
            form.Location = new Point(-20000, -20000);
            form.ClientSize = new Size(1700, 1100);
            var cards = All(form).OfType<FlowLayoutPanel>().First(p => p.Name == "pnlDevices");
            foreach (var session in sessions.Values.Take(4))
                cards.Controls.Add(new DeviceControl(() => session));
            form.ShowNowPlaying("Teardrop", "Massive Attack", Cover());
            Pump(1100);
            Save(form, "13-enlarged");
            Find<NavRail>(form).Step(1);
            Find<NavRail>(form).Step(1);
            Save(form, "14-enlarged-settings");
        }

        private static void Pump(int milliseconds)
        {
            var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (DateTime.UtcNow < until)
            {
                System.Windows.Forms.Application.DoEvents();
                Thread.Sleep(15);
            }
        }

        private static T Find<T>(Control parent) where T : Control
            => All(parent).OfType<T>().First();

        private static IEnumerable<Control> All(Control parent)
            => parent.Controls.Cast<Control>().SelectMany(c => new[] { c }.Concat(All(c)));
    }
}
