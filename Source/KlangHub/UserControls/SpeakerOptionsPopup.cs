using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Core.Models;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class SpeakerOptionsPopup : Form
    {
        public const int CardWidth = 380;

        private readonly string speakerName;
        private int maxVolume;
        private Rectangle sliderRect, delayRect, doneRect, roomWell, detailsRect;
        private bool dragging, draggingDelay;
        private int delayMs;
        private readonly DarkComboBox formatBox;
        private readonly FieldFrame formatFrame;
        private readonly DarkComboBox roomBox;
        private readonly FieldFrame roomFrame;

        public int MaxVolume => maxVolume;

        public string Room => roomBox.Text.Trim();

        internal const int DelayRangeMs = 1000;
        internal const int DelayStepMs = 5;

        private static readonly SupportedStreamFormat[] Formats =
        {
            SupportedStreamFormat.Flac_16bit, SupportedStreamFormat.Flac,
            SupportedStreamFormat.Mp3_320, SupportedStreamFormat.Mp3_128,
        };

        public int DelayMs => delayMs;

        public SupportedStreamFormat? StreamFormat => (formatBox.SelectedItem as ComboboxItem)?.Value as SupportedStreamFormat?;

        public SpeakerOptionsPopup(string name, int currentMax, string? currentRoom,
                                   SupportedStreamFormat? currentFormat = null, int currentDelayMs = 0)
        {
            speakerName = name;
            maxVolume = Math.Clamp(currentMax, 1, 100);
            delayMs = Math.Clamp(currentDelayMs, 0, SpeakerPrefs.MaxDelayMs);

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Theme.Raised;
            ClientSize = new Size(Ui.Px(this, CardWidth), Ui.Px(this, 518));
            KeyPreview = true;

            roomBox = new DarkComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDown,
                Text = currentRoom ?? string.Empty,
                MaxLength = 40,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Ink2,
                ForeColor = Theme.Ivory,
                Font = Theme.Body,
                MaxDropDownItems = 10,
            };
            roomBox.Items.AddRange(RoomPresets.Labels());

            roomFrame = new FieldFrame
            {
                Bounds = new Rectangle(Ui.Px(this, 24), Ui.Px(this, 126), ClientSize.Width - Ui.Px(this, 48), Ui.Px(this, 42)),
                Padding = new Padding(0),
            };
            roomFrame.Controls.Add(roomBox);
            Controls.Add(roomFrame);
            FitInto(roomFrame, roomBox);
            roomFrame.Resize += (s, a) => FitInto(roomFrame, roomBox);

            formatBox = new DarkComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Ink2,
                ForeColor = Theme.Ivory,
                Font = Theme.Body,
            };
            formatBox.Items.Add(KlangHub.Properties.Strings.Popup_FormatShared_Text);
            foreach (var format in Formats)
                formatBox.Items.Add(new ComboboxItem(format));
            formatBox.SelectedIndex = currentFormat == null ? 0 : Math.Max(0, Array.IndexOf(Formats, currentFormat.Value) + 1);
            formatFrame = new FieldFrame
            {
                Bounds = roomFrame.Bounds with { Y = Ui.Px(this, 214) },
                Padding = new Padding(0),
            };
            formatFrame.Controls.Add(formatBox);
            Controls.Add(formatFrame);
            FitInto(formatFrame, formatBox);
            formatFrame.Resize += (s, a) => FitInto(formatFrame, formatBox);
        }

        private static void FitInto(FieldFrame frame, DarkComboBox box)
        {
            box.Width = Math.Max(40, frame.ClientSize.Width - 4);
            box.Left = 2;
            box.Top = Math.Max(0, (frame.ClientSize.Height - box.Height) / 2);
            box.ClipToWell();
        }

        public DialogResult ShowAt(Point screenLocation)
        {
            var wa = Screen.FromPoint(screenLocation).WorkingArea;
            int x = Math.Max(wa.Left + 4, Math.Min(screenLocation.X, wa.Right - Width - 4));
            int y = Math.Max(wa.Top + 4, Math.Min(screenLocation.Y, wa.Bottom - Height - 4));
            Location = new Point(x, y);
            return ShowDialog();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            DwmChrome.RoundCorners(Handle, Theme.LineHi);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            int Px(float v) => Ui.Px(this, v);
            Ui.Smooth(g);
            g.Clear(Theme.Raised);

            int left = Px(24), width = Width - 2 * left;
            Font small = Ui.Font(this, Face.Text, 13f), strong = Ui.Font(this, Face.TextStrong, 14f);

            Ui.Text(g, speakerName, Ui.Font(this, Face.Display, 20f), Theme.Ivory, new Rectangle(left, Px(20), width, Px(30)));
            Ui.Text(g, KlangHub.Properties.Strings.Popup_SpeakerOptions_Text, small, Theme.Slate, new Rectangle(left, Px(50), width, Px(20)));

            Ui.Text(g, KlangHub.Properties.Strings.Popup_Room_Text, small, Theme.Slate, new Rectangle(left, Px(96), width, Px(22)));
            roomWell = roomFrame.Bounds;
            RoomPresets.DrawIcon(g, new RectangleF(Width - left - 24 * s, 94 * s, 24 * s, 24 * s), roomBox.Text,
                                 string.IsNullOrWhiteSpace(roomBox.Text) ? Theme.Slate2 : Theme.Amber);

            Ui.Text(g, KlangHub.Properties.Strings.Label_StreamFormat_Text, small, Theme.Slate, new Rectangle(left, Px(184), width, Px(22)));

            Ui.Text(g, KlangHub.Properties.Strings.Popup_MaxVolume_Text, small, Theme.Slate, new Rectangle(left, Px(280), width - Px(64), Px(26)));
            Ui.Text(g, maxVolume + " %", Ui.Font(this, Face.Display, 18f), Theme.Ivory, new Rectangle(left, Px(280), width, Px(26)), Ui.Right);
            sliderRect = new Rectangle(left + Px(8), Px(320), width - Px(16), Px(12));
            Ui.Slider(g, sliderRect, maxVolume / 100f, Theme.Amber, s);

            Ui.Text(g, KlangHub.Properties.Strings.Popup_Delay_Text, small, Theme.Slate, new Rectangle(left, Px(356), width - Px(96), Px(26)));
            Ui.Text(g, delayMs + " ms", Ui.Font(this, Face.Display, 18f), Theme.Ivory, new Rectangle(left, Px(356), width, Px(26)), Ui.Right);
            delayRect = sliderRect with { Y = Px(396) };
            Ui.Slider(g, delayRect, Math.Min(1f, delayMs / (float)DelayRangeMs), Theme.Amber, s);

            var pointer = PointToClient(MousePosition);
            var details = KlangHub.Properties.Strings.Popup_Details_Text;
            detailsRect = new Rectangle(left, Height - Px(68), Ui.Width(details, strong) + Px(40), Px(44));
            Theme.DrawRounded(g, detailsRect, detailsRect.Height / 2f, detailsRect.Contains(pointer) ? Theme.Slate : Theme.LineHi);
            Ui.Text(g, details, strong, Theme.Ivory, detailsRect, Ui.Centre);

            var done = KlangHub.Properties.Strings.Popup_Done_Text;
            int doneWidth = Ui.Width(done, strong) + Px(52);
            doneRect = new Rectangle(Width - left - doneWidth, detailsRect.Y, doneWidth, Px(44));
            Theme.FillRounded(g, doneRect, doneRect.Height / 2f, Theme.Amber);
            Ui.Text(g, done, strong, Theme.OnAmber, doneRect, Ui.Centre);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (doneRect.Contains(e.Location)) { DialogResult = DialogResult.OK; Close(); return; }
            if (detailsRect.Contains(e.Location)) { DialogResult = DialogResult.Retry; Close(); return; }
            if (roomWell.Contains(e.Location)) { roomBox.Focus(); Invalidate(); return; }
            if (e.Y >= sliderRect.Y - 8 && e.Y <= sliderRect.Bottom + 8) { dragging = true; ApplyFromX(e.X); return; }
            if (e.Y >= delayRect.Y - 8 && e.Y <= delayRect.Bottom + 8) { draggingDelay = true; ApplyDelayFromX(e.X); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) { ApplyFromX(e.X); return; }
            if (draggingDelay) { ApplyDelayFromX(e.X); return; }
            bool overControl = doneRect.Contains(e.Location) || detailsRect.Contains(e.Location);
            Cursor = overControl ? Cursors.Hand : Cursors.Default;
            Invalidate(detailsRect with { Width = detailsRect.Width + 2, Height = detailsRect.Height + 2 });
        }

        protected override void OnMouseUp(MouseEventArgs e) => dragging = draggingDelay = false;

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (e.Y >= delayRect.Y - Ui.Px(this, 32) && e.Y <= delayRect.Bottom + 8)
                SetDelay(delayMs + Math.Sign(e.Delta) * DelayStepMs);
            base.OnMouseWheel(e);
        }

        private void ApplyDelayFromX(int x)
            => SetDelay((int)Math.Round((x - delayRect.X) / (float)delayRect.Width * DelayRangeMs / DelayStepMs) * DelayStepMs);

        internal void SetDelay(int milliseconds)
        {
            var wanted = Math.Clamp(milliseconds, 0, DelayRangeMs);
            if (wanted == delayMs)
                return;

            delayMs = wanted;
            Invalidate();
        }

        private void ApplyFromX(int x)
        {
            float t = (x - sliderRect.X) / (float)sliderRect.Width;
            int v = Math.Clamp((int)Math.Round(t * 100), 1, 100);
            if (v == maxVolume) return;
            maxVolume = v;
            Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ActiveControl = null;
            roomBox.GotFocus += (s, a) => { roomFrame.Focused2 = true; roomFrame.Invalidate(); Invalidate(); };
            roomBox.LostFocus += (s, a) => { roomFrame.Focused2 = false; roomFrame.Invalidate(); Invalidate(); };
            roomBox.TextChanged += (s, a) => Invalidate();
            roomBox.SelectedIndexChanged += (s, a) => Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
            else if (e.KeyCode == Keys.Enter && !roomBox.DroppedDown && !formatBox.DroppedDown) { DialogResult = DialogResult.OK; Close(); }
            base.OnKeyDown(e);
        }

        internal bool ShouldCommitOnDeactivate => !roomBox.DroppedDown && !formatBox.DroppedDown;

        protected override void OnDeactivate(EventArgs e)
        {
            if (DialogResult == DialogResult.None && Visible && ShouldCommitOnDeactivate)
            {
                DialogResult = DialogResult.OK;
                Close();
            }

            base.OnDeactivate(e);
        }
    }
}
