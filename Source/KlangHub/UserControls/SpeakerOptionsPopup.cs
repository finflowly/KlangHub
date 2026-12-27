using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Core.Models;

namespace KlangHub.UserControls
{
    public sealed class SpeakerOptionsPopup : Form
    {
        private readonly string speakerName;
        private int maxVolume;
        private Rectangle sliderRect, delayRect, doneRect, roomWell, formatWell, detailsRect;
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
            BackColor = Theme.Surface;
            ClientSize = new Size(280, 342);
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
                Bounds = new Rectangle(18, 94, ClientSize.Width - 36, 36),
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
                Bounds = new Rectangle(18, 156, ClientSize.Width - 36, 36),
                Padding = new Padding(0),
            };
            formatFrame.Controls.Add(formatBox);
            Controls.Add(formatFrame);
            FitInto(formatFrame, formatBox);
            formatFrame.Resize += (s, a) => FitInto(formatFrame, formatBox);
            using (var rp = Theme.RoundedRect(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), Theme.RadCard))
                Region = new Region(rp);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Ink);

            var card = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Theme.FillRounded(g, card, Theme.RadCard, Theme.Surface);
            Theme.DrawRounded(g, card, Theme.RadCard, Theme.LineHi, 1.2f);

            using (var b = new SolidBrush(Theme.Slate))
                g.DrawString(KlangHub.Properties.Strings.Popup_SpeakerOptions_Text, Theme.Label, b, 18, 16);
            using (var b = new SolidBrush(Theme.Ivory))
            using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                g.DrawString(speakerName, Theme.Name, b, new RectangleF(18, 32, Width - 36, 24), sf);

            using (var b = new SolidBrush(Theme.Slate))
                g.DrawString(KlangHub.Properties.Strings.Popup_Room_Text, Theme.Small, b, 18, 76);
            roomWell = roomFrame.Bounds;
            RoomPresets.DrawIcon(g, new RectangleF(Width - 46, 68, 26, 26), roomBox.Text,
                                 string.IsNullOrWhiteSpace(roomBox.Text) ? Theme.Slate2 : Theme.Amber);

            using (var b = new SolidBrush(Theme.Slate))
                g.DrawString(KlangHub.Properties.Strings.Label_StreamFormat_Text, Theme.Small, b, 18, 138);
            formatWell = formatFrame.Bounds;

            using (var b = new SolidBrush(Theme.Slate))
                g.DrawString(KlangHub.Properties.Strings.Popup_MaxVolume_Text, Theme.Small, b, 18, 208);
            using (var b = new SolidBrush(Theme.Amber))
                g.DrawString(maxVolume + "%", Theme.Name, b, Width - 62, 202);

            sliderRect = new Rectangle(18, 230, Width - 36, 12);
            Theme.DrawAmberSlider(g, sliderRect, maxVolume / 100f, 14f);

            using (var b = new SolidBrush(Theme.Slate))
                g.DrawString(KlangHub.Properties.Strings.Popup_Delay_Text, Theme.Small, b, 18, 256);
            using (var b = new SolidBrush(Theme.Amber))
            using (var sf = new StringFormat { Alignment = StringAlignment.Far })
                g.DrawString(delayMs + " ms", Theme.Name, b, new RectangleF(Width - 118, 250, 100, 24), sf);

            delayRect = new Rectangle(18, 278, Width - 36, 12);
            Theme.DrawAmberSlider(g, delayRect, Math.Min(1f, delayMs / (float)DelayRangeMs), 14f);

            var detailsText = KlangHub.Properties.Strings.Popup_Details_Text;
            var detailsSize = g.MeasureString(detailsText, Theme.Label);
            detailsRect = new Rectangle(18, 312, (int)detailsSize.Width + 2, (int)detailsSize.Height);
            using (var b = new SolidBrush(detailsRect.Contains(PointToClient(MousePosition)) ? Theme.Ivory : Theme.Slate))
                g.DrawString(detailsText, Theme.Label, b, detailsRect.Location);

            doneRect = new Rectangle(Width - 92, 310, 74, 24);
            Theme.FillRounded(g, doneRect, Theme.RadControl, Theme.Amber);
            using (var b = new SolidBrush(Theme.OnAmber))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(KlangHub.Properties.Strings.Popup_Done_Text, Theme.Label, b, doneRect, sf);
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
            if (e.Y >= delayRect.Y - 24 && e.Y <= delayRect.Bottom + 8)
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
