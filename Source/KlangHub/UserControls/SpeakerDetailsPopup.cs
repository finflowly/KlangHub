using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;
using KlangHub.Core.Casting;

namespace KlangHub.UserControls
{
    public sealed class SpeakerDetailsPopup : Form
    {
        private const int Width_ = 520;
        private const int PadX = 24;
        private const int RowHeight = 36;

        private readonly string speakerName;
        private readonly IReadOnlyList<DeviceFact> facts;
        private readonly string? note;
        private Rectangle doneRect;

        public SpeakerDetailsPopup(string name, IReadOnlyList<DeviceFact>? details)
        {
            speakerName = name;
            facts = details ?? Array.Empty<DeviceFact>();
            note = HasKind(DeviceFactKind.AudioFormats)
                ? KlangHub.Properties.Strings.Detail_FormatsNote_Text
                : null;

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Theme.Raised;
            KeyPreview = true;

            int rows = Math.Max(facts.Count, 1);
            ClientSize = new Size(Ui.Px(this, Width_), Ui.Px(this, 88 + rows * RowHeight + 84) + NoteHeight());

        }

        private bool HasKind(DeviceFactKind kind)
        {
            foreach (var f in facts) if (f.Kind == kind) return true;
            return false;
        }

        private int noteHeight = -1;

        private int NoteHeight()
        {
            if (note == null) return 0;
            if (noteHeight < 0)
                noteHeight = Ui.WrappedHeight(note, Ui.Font(this, Face.Text, 13f), Ui.Px(this, Width_ - 2 * PadX)) + Ui.Px(this, 14);
            return noteHeight;
        }

        public void ShowAt(Point screenLocation)
        {
            var wa = Screen.FromPoint(screenLocation).WorkingArea;
            Location = new Point(
                Math.Max(wa.Left + 4, Math.Min(screenLocation.X, wa.Right - Width - 4)),
                Math.Max(wa.Top + 4, Math.Min(screenLocation.Y, wa.Bottom - Height - 4)));
            ShowDialog();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DwmChrome.RoundCorners(Handle, Theme.LineHi);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            int Px(float v) => Ui.Px(this, v);
            Ui.Smooth(g);
            g.Clear(Theme.Raised);

            int left = Px(PadX), width = Width - 2 * left, row = Px(RowHeight), y = Px(88);
            Font small = Ui.Font(this, Face.Text, 13f), body = Ui.Font(this, Face.Text, 14f), strong = Ui.Font(this, Face.TextStrong, 14f);

            Ui.Text(g, speakerName, Ui.Font(this, Face.Display, 20f), Theme.Ivory, new Rectangle(left, Px(20), width, Px(30)));
            Ui.Text(g, KlangHub.Properties.Strings.Details_Title_Text, small, Theme.Slate, new Rectangle(left, Px(50), width, Px(20)));

            if (facts.Count == 0)
            {
                Ui.Text(g, KlangHub.Properties.Strings.Detail_Empty_Text, body, Theme.Slate, new Rectangle(left, y, width, row));
                y += row;
            }

            int label = Px(170);
            using var line = new Pen(Theme.LineHi);
            for (int i = 0; i < facts.Count; i++, y += row)
            {
                if (i > 0) g.DrawLine(line, left, y, left + width, y);
                Ui.Text(g, LabelOf(facts[i].Kind), small, Theme.Slate, new Rectangle(left, y, label, row));
                var value = ValueOf(facts[i]);
                var space = new Rectangle(left + label, y, width - label, row);
                Ui.Text(g, value, Ui.Width(value, body) > space.Width ? small : body, Theme.Ivory, space);
            }

            if (note != null)
                Ui.WrappedText(g, note, small, Theme.Slate, new Rectangle(left, y + Px(4), width, NoteHeight()));

            var done = KlangHub.Properties.Strings.Popup_Done_Text;
            int doneWidth = Ui.Width(done, strong) + Px(52);
            doneRect = new Rectangle(Width - left - doneWidth, Height - Px(68), doneWidth, Px(44));
            Theme.FillRounded(g, doneRect, doneRect.Height / 2f, Theme.Amber);
            Ui.Text(g, done, strong, Theme.OnAmber, doneRect, Ui.Centre);
        }

        private static string LabelOf(DeviceFactKind kind) => kind switch
        {
            DeviceFactKind.Type => KlangHub.Properties.Strings.Detail_Type_Text,
            DeviceFactKind.Model => KlangHub.Properties.Strings.Detail_Model_Text,
            DeviceFactKind.Manufacturer => KlangHub.Properties.Strings.Detail_Manufacturer_Text,
            DeviceFactKind.Firmware => KlangHub.Properties.Strings.Detail_Firmware_Text,
            DeviceFactKind.CastProtocol => KlangHub.Properties.Strings.Detail_CastProtocol_Text,
            DeviceFactKind.AudioFormats => KlangHub.Properties.Strings.Detail_AudioFormats_Text,
            DeviceFactKind.HiResAudio => KlangHub.Properties.Strings.Detail_HiResAudio_Text,
            DeviceFactKind.Multiroom => KlangHub.Properties.Strings.Detail_Multiroom_Text,
            DeviceFactKind.VolumeStep => KlangHub.Properties.Strings.Detail_VolumeStep_Text,
            DeviceFactKind.Network => KlangHub.Properties.Strings.Detail_Network_Text,
            DeviceFactKind.Signal => KlangHub.Properties.Strings.Detail_Signal_Text,
            DeviceFactKind.Address => KlangHub.Properties.Strings.Detail_Address_Text,
            DeviceFactKind.MacAddress => KlangHub.Properties.Strings.Detail_MacAddress_Text,
            DeviceFactKind.Serial => KlangHub.Properties.Strings.Detail_Serial_Text,
            DeviceFactKind.Language => KlangHub.Properties.Strings.Detail_Language_Text,
            DeviceFactKind.Uptime => KlangHub.Properties.Strings.Detail_Uptime_Text,
            DeviceFactKind.Dropouts => KlangHub.Properties.Strings.Detail_Dropouts_Text,
            DeviceFactKind.UpdatePending => KlangHub.Properties.Strings.Detail_UpdatePending_Text,
            DeviceFactKind.ReleaseTrack => KlangHub.Properties.Strings.Detail_ReleaseTrack_Text,
            _ => KlangHub.Properties.Strings.Detail_Activity_Text,
        };

        private static string ValueOf(DeviceFact fact) => fact.Kind switch
        {
            DeviceFactKind.Type => fact.Value switch
            {
                DeviceFact.TypeTelevision => KlangHub.Properties.Strings.Detail_TypeTv_Text,
                DeviceFact.TypeGroup => KlangHub.Properties.Strings.Detail_TypeGroup_Text,
                _ => KlangHub.Properties.Strings.Detail_TypeSpeaker_Text,
            },
            DeviceFactKind.HiResAudio or DeviceFactKind.Multiroom or DeviceFactKind.UpdatePending =>
                fact.Value == DeviceFact.Yes
                    ? KlangHub.Properties.Strings.Detail_Yes_Text
                    : KlangHub.Properties.Strings.Detail_No_Text,
            DeviceFactKind.Network when fact.Value == DeviceFact.Ethernet =>
                KlangHub.Properties.Strings.Detail_Ethernet_Text,
            DeviceFactKind.Uptime => Uptime(fact.Value),
            _ => fact.Value,
        };

        private static string Uptime(string seconds)
        {
            if (!double.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out var s))
                return seconds;
            var span = TimeSpan.FromSeconds(s);
            return span.TotalDays >= 1
                ? string.Format(CultureInfo.CurrentCulture, KlangHub.Properties.Strings.Detail_UptimeFormat_Text,
                                (int)span.TotalDays, span.Hours)
                : string.Format(CultureInfo.CurrentCulture, KlangHub.Properties.Strings.Detail_UptimeHoursFormat_Text,
                                Math.Max(1, (int)span.TotalHours));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (doneRect.Contains(e.Location)) Close();
        }

        protected override void OnMouseMove(MouseEventArgs e)
            => Cursor = doneRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Escape or Keys.Enter) Close();
            base.OnKeyDown(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            if (Visible) Close();
            base.OnDeactivate(e);
        }
    }
}
