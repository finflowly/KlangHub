using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Core.Scenes;
using KlangHub.Look;
using KlangHub.Platform.Audio;
using KlangHub.UserControls;

namespace KlangHub.Comfort
{
    public sealed record ComfortChoices(
        Func<string?> OnlyThisApp,
        Action<string?> SetOnlyThisApp,
        Func<IReadOnlyList<string>> SoundingApps,
        Action<string?> SetPcRoom,
        Func<bool> PhonesAllowed,
        Action<bool> AllowPhones,
        Action ScenesChanged);

    public sealed class ComfortPanel : UserControl
    {
        private sealed record Choice(string? Value, string Text)
        {
            public override string ToString() => Text;
        }

        private readonly ComfortService service;
        private readonly ComfortChoices choices;
        private readonly FlowLayoutPanel page = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        private readonly FlowLayoutPanel sceneList = Stack();
        private readonly Label sceneNote = Note(string.Empty);
        private readonly FlowLayoutPanel sleepRow = Row();
        private readonly Label phoneNote = Note(string.Empty);
        private readonly System.Windows.Forms.Timer refresh = new() { Interval = 1000 };
        private int? sleepShown = -1;

        public ComfortPanel(ComfortService serviceIn, ComfortChoices choicesIn)
        {
            service = serviceIn;
            choices = choicesIn;
            BackColor = Theme.Ink;
            ForeColor = Theme.Ivory;
            Font = Theme.Body;
            Controls.Add(page);
            page.HandleCreated += (s, e) => DwmChrome.UseDarkScrollbars(page);

            Section(Properties.Strings.Comfort_Scenes_Text, Note(Properties.Strings.Comfort_SceneHint_Text), sceneList,
                Button(Properties.Strings.Comfort_SceneSave_Text, SaveScene, primary: true), sceneNote);
            Section(Properties.Strings.Comfort_Sleep_Text, sleepRow);
            Section(Properties.Strings.Comfort_Source_Text, Framed(SourceBox()), Note(Properties.Strings.Comfort_SourceHint_Text));
            Section(Properties.Strings.Comfort_PcRoom_Text, Framed(PcRoomBox()), Note(Properties.Strings.Comfort_PcRoomHint_Text));
            Section(Properties.Strings.Popup_Delay_Text, ClickSwitch());
            Section(Properties.Strings.Comfort_Phone_Text, PhoneSwitch(), phoneNote,
                Button(Properties.Strings.Comfort_PhoneForget_Text, service.Pairing.ForgetAll));

            sceneNote.Visible = false;
            FillScenes();
            ShowSleep();
            ShowPhone();
            page.SizeChanged += (s, e) => FitWidths();
            refresh.Tick += (s, e) => { ShowSleep(); ShowPhone(); };
            refresh.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                refresh.Dispose();
                service.Clicks = false;
            }

            base.Dispose(disposing);
        }

        private static FlowLayoutPanel Stack() => new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, BackColor = Color.Transparent, Tag = "backdrop" };

        private static FlowLayoutPanel Row() => new() { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, BackColor = Color.Transparent, Tag = "backdrop" };

        private static Label Note(string text) => new() { Text = text, AutoSize = true, ForeColor = Theme.Slate, Font = Theme.Small, UseMnemonic = false, BackColor = Color.Transparent, Tag = "keep-fg", Margin = new Padding(0, 2, 0, 8) };

        private PillButton Button(string text, Action click, bool primary = false)
        {
            var button = new PillButton { Text = text, Primary = primary, Height = Ui.Px(this, 44), Margin = new Padding(0, 4, 8, 8) };
            button.Width = TextRenderer.MeasureText(text, button.Font).Width + Ui.Px(this, 44);
            button.Click += (s, e) => click();
            return button;
        }

        private DarkComboBox Box(int width) => new()
        {
            DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Theme.Ink2, ForeColor = Theme.Ivory,
            Font = Theme.Body, Width = Ui.Px(this, width), Margin = new Padding(0, 6, 8, 8),
        };

        private FieldFrame Framed(DarkComboBox box)
        {
            var frame = new FieldFrame { Size = new Size(box.Width + 4, Ui.Px(this, 42)), Padding = Padding.Empty, Margin = new Padding(0, 4, 10, 8) };
            frame.Controls.Add(box);
            void Fit()
            {
                box.SetBounds(2, Math.Max(0, (frame.ClientSize.Height - box.Height) / 2), frame.ClientSize.Width - 4, box.Height);
                box.ClipToWell();
            }

            Fit();
            frame.Resize += (s, e) => Fit();
            return frame;
        }

        private void Section(string title, params Control[] content)
        {
            var card = new CardPanel { Caption = title, Margin = new Padding(0, 0, 0, Ui.Px(this, 16)), Padding = new Padding(Ui.Px(this, 24), 0, Ui.Px(this, 24), 0) };
            var block = Stack();
            block.Location = new Point(card.Padding.Left, Ui.Px(this, 56));
            block.Controls.AddRange(content);
            void Fit() => card.Height = block.Bottom + Ui.Px(this, 14);
            block.SizeChanged += (s, e) => Fit();
            card.Controls.Add(block);
            Fit();
            page.Controls.Add(card);
        }

        private void FitWidths()
        {
            var outer = Math.Clamp(page.Width - SystemInformation.VerticalScrollBarWidth - Ui.Px(this, 24), Ui.Px(this, 280), Ui.Px(this, 860));
            foreach (var card in page.Controls.OfType<CardPanel>())
            {
                card.Width = outer;
                var width = outer - card.Padding.Horizontal;
                var block = card.Controls.OfType<FlowLayoutPanel>().Single();
                foreach (var toggle in block.Controls.OfType<ToggleSwitch>())
                    toggle.Width = width;
                foreach (var frame in block.Controls.OfType<FieldFrame>())
                    frame.Width = Math.Min(width, Ui.Px(this, 380));
                block.MaximumSize = new Size(width, 0);
                foreach (var child in block.Controls.OfType<Control>().Where(c => c is Label or FlowLayoutPanel))
                    child.MaximumSize = new Size(width, 0);
                foreach (var row in block.Controls.Contains(sceneList) ? sceneList.Controls.OfType<Control>() : [])
                    row.MaximumSize = new Size(width, 0);
            }
        }

        private void SaveScene()
        {
            var name = $"{Properties.Strings.Comfort_Scenes_Text} {service.Scenes.All.Count + 1}";
            sceneNote.Text = service.SaveScene(name) == null ? Properties.Strings.Comfort_SceneNone_Text : string.Empty;
            sceneNote.Visible = sceneNote.Text.Length > 0;
            ScenesChanged();
        }

        private void ScenesChanged()
        {
            choices.ScenesChanged();
            FillScenes();
        }

        private void FillScenes()
        {
            sceneList.SuspendLayout();
            foreach (var old in sceneList.Controls.OfType<Control>().ToList())
                old.Dispose();
            sceneList.Controls.Clear();
            foreach (var scene in service.Scenes.All)
                sceneList.Controls.Add(SceneRow(scene));
            sceneList.ResumeLayout();
            FitWidths();
        }

        private FlowLayoutPanel SceneRow(Scene scene)
        {
            var row = Row();
            row.Margin = new Padding(0, 0, 0, Ui.Px(this, 18));
            var name = new TextBox { Text = scene.Name, MaxLength = 40, BackColor = Theme.Ink2, ForeColor = Theme.Ivory, BorderStyle = BorderStyle.None, Font = Theme.Body, Dock = DockStyle.Top };
            name.Leave += (s, e) =>
            {
                if (name.Text.Trim().Length > 0)
                    service.Scenes.Change(() => scene.Name = name.Text.Trim());
            };
            var nameFrame = new FieldFrame { Size = new Size(Ui.Px(this, 220), Ui.Px(this, 44)), Margin = new Padding(0, 4, 10, 8) };
            nameFrame.Padding = new Padding(Ui.Px(this, 14), Math.Max(0, (nameFrame.Height - name.PreferredHeight) / 2), Ui.Px(this, 14), 0);
            nameFrame.Controls.Add(name);
            name.Enter += (s, e) => { nameFrame.Focused2 = true; nameFrame.Invalidate(); };
            name.Leave += (s, e) => { nameFrame.Focused2 = false; nameFrame.Invalidate(); };
            row.Controls.Add(nameFrame);
            row.Controls.Add(Button(Properties.Strings.Comfort_Start_Text, () => service.StartScene(scene.Id), primary: true));
            row.Controls.Add(Button(Properties.Strings.Comfort_Stop_Text, () => service.StopScene(scene.Id)));
            var delete = Button(Properties.Strings.Comfort_Delete_Text, () => { });
            delete.Click += (s, e) => BeginInvoke(() => { service.Scenes.Remove(scene.Id); ScenesChanged(); });
            row.Controls.Add(delete);
            row.SetFlowBreak(delete, true);

            var label = Note(Properties.Strings.Comfort_SceneAt_Text);
            label.Margin = new Padding(0, Ui.Px(this, 16), 10, 0);
            row.Controls.Add(label);
            var time = Box(120);
            time.Items.Add(new Choice(null, "–"));
            for (var minute = 0; minute < 24 * 60; minute += 15)
                time.Items.Add(new Choice(minute.ToString(CultureInfo.InvariantCulture), new DateTime(2000, 1, 1).AddMinutes(minute).ToString("t")));
            time.SelectedIndex = scene.StartsAtMinute is { } at ? at / 15 + 1 : 0;
            row.Controls.Add(Framed(time));

            var days = new List<PillButton>();
            var first = CultureInfo.CurrentUICulture.DateTimeFormat;
            for (var i = 0; i < 7; i++)
            {
                var day = (DayOfWeek)(((int)first.FirstDayOfWeek + i) % 7);
                var box = Button(first.GetAbbreviatedDayName(day), () => { });
                box.Width = Math.Max(Ui.Px(this, 48), box.Width - Ui.Px(this, 16));
                box.Tag = day;
                box.Chosen = scene.Days.Contains(day);
                box.AccessibleRole = AccessibleRole.CheckButton;
                box.AccessibleName = first.GetDayName(day);
                box.Margin = new Padding(0, 4, 6, 8);
                box.Enabled = scene.StartsAtMinute != null;
                box.Click += (s, e) =>
                {
                    box.Chosen = !box.Chosen;
                    box.Invalidate();
                    service.Scenes.Change(() => scene.Days = days.Where(d => d.Chosen).Select(d => (DayOfWeek)d.Tag!).ToList());
                };
                days.Add(box);
                row.Controls.Add(box);
            }

            time.SelectedIndexChanged += (s, e) =>
            {
                service.Scenes.Change(() => scene.StartsAtMinute = time.SelectedIndex == 0 ? null : (time.SelectedIndex - 1) * 15);
                days.ForEach(d => d.Enabled = scene.StartsAtMinute != null);
            };
            return row;
        }

        private void ShowSleep()
        {
            var left = service.SleepMinutes;
            if (left == sleepShown)
                return;

            sleepShown = left;
            foreach (var old in sleepRow.Controls.OfType<Control>().ToList())
                old.Dispose();
            if (left is { } minutes)
            {
                var note = Note(string.Format(CultureInfo.CurrentCulture, Properties.Strings.Comfort_SleepRunning_Text, minutes));
                note.Margin = new Padding(0, Ui.Px(this, 16), 12, 0);
                sleepRow.Controls.Add(note);
                sleepRow.Controls.Add(Button(Properties.Strings.Comfort_Cancel_Text, () => service.Sleep(0)));
                return;
            }

            foreach (var choice in new[] { 15, 30, 45, 60, 90 })
                sleepRow.Controls.Add(Button(string.Format(CultureInfo.CurrentCulture, Properties.Strings.Comfort_SleepMinutes_Text, choice), () => service.Sleep(choice)));
        }

        private DarkComboBox SourceBox()
        {
            var box = Box(360);
            void Fill()
            {
                var chosen = choices.OnlyThisApp();
                box.Items.Clear();
                box.Items.Add(new Choice(null, Properties.Strings.Comfort_SourceAll_Text));
                foreach (var app in choices.SoundingApps().Append(chosen).Where(a => !string.IsNullOrEmpty(a)).Distinct(StringComparer.OrdinalIgnoreCase))
                    box.Items.Add(new Choice(app, app!));
                box.SelectedIndex = Math.Max(0, box.Items.Cast<Choice>().ToList().FindIndex(c => string.Equals(c.Value, chosen, StringComparison.OrdinalIgnoreCase)));
            }

            Fill();
            box.Enabled = SoundingApps.Supported;
            box.DropDown += (s, e) => Fill();
            box.SelectionChangeCommitted += (s, e) => choices.SetOnlyThisApp(((Choice)box.SelectedItem!).Value);
            return box;
        }

        private DarkComboBox PcRoomBox()
        {
            var box = Box(360);
            box.Items.Add(new Choice(null, Properties.Strings.Comfort_PcRoomOff_Text));
            foreach (var (id, name) in PcRoomPlayer.Outputs().Where(o => o.Id != service.CapturedDevice() || o.Id == service.PcRoomDevice))
                box.Items.Add(new Choice(id, name));
            box.SelectedIndex = Math.Max(0, box.Items.Cast<Choice>().ToList().FindIndex(c => c.Value == service.PcRoomDevice));
            box.SelectionChangeCommitted += (s, e) => choices.SetPcRoom(((Choice)box.SelectedItem!).Value);
            return box;
        }

        private static ToggleSwitch Switch(string text, bool on, Action<bool> changed)
        {
            var toggle = new ToggleSwitch { Text = text, Checked = on, ForeColor = Theme.Ivory, Margin = Padding.Empty };
            toggle.CheckedChanged += (s, e) => changed(toggle.Checked);
            return toggle;
        }

        private ToggleSwitch ClickSwitch() => Switch(Properties.Strings.Comfort_Clicks_Text, service.Clicks, on => service.Clicks = on);

        private ToggleSwitch PhoneSwitch() => Switch(Properties.Strings.Comfort_PhoneOn_Text, choices.PhonesAllowed(), on => { choices.AllowPhones(on); ShowPhone(); });

        internal static bool CodeCanBeSeen(Control panel)
            => panel.Visible && panel.FindForm() is { Visible: true, WindowState: not FormWindowState.Minimized };

        private void ShowPhone()
        {
            if (CodeCanBeSeen(this) && service.PhoneAddress != null)
                service.Pairing.KeepOpen();

            var text = service.PhoneAddress == null ? string.Empty : string.Format(CultureInfo.CurrentCulture,
                Properties.Strings.Comfort_PhoneHint_Text, $"http://{service.PhoneAddress}:{PhoneServer.Port}", service.Pairing.Code);
            if (phoneNote.Text == text)
                return;

            phoneNote.Text = text;
            phoneNote.Visible = text.Length > 0;
        }
    }
}
