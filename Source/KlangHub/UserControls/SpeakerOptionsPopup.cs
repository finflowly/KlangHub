using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class SpeakerOptionsPopup : Form
    {
        public const int CardWidth = 380;

        private readonly string speakerName;
        private int maxVolume;
        private Rectangle sliderRect, doneRect, roomWell, detailsRect;
        private bool dragging;
        private readonly DarkComboBox roomBox;
        private readonly FieldFrame roomFrame;

        public int MaxVolume => maxVolume;

        public string Room => roomBox.Text.Trim();

        public SpeakerOptionsPopup(string name, int currentMax, string? currentRoom)
        {
            speakerName = name;
            maxVolume = Math.Clamp(currentMax, 1, 100);

            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Theme.Raised;
            ClientSize = new Size(Ui.Px(this, CardWidth), Ui.Px(this, 356));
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
            FitRoomBox();
            roomFrame.Resize += (s, a) => FitRoomBox();
        }

        private void FitRoomBox()
        {
            roomBox.Width = Math.Max(40, roomFrame.ClientSize.Width - 4);
            roomBox.Left = 2;
            roomBox.Top = Math.Max(0, (roomFrame.ClientSize.Height - roomBox.Height) / 2);
            roomBox.ClipToWell();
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

            Ui.Text(g, KlangHub.Properties.Strings.Popup_MaxVolume_Text, small, Theme.Slate, new Rectangle(left, Px(192), width - Px(64), Px(26)));
            Ui.Text(g, maxVolume + " %", Ui.Font(this, Face.Display, 18f), Theme.Ivory, new Rectangle(left, Px(192), width, Px(26)), Ui.Right);
            sliderRect = new Rectangle(left + Px(8), Px(234), width - Px(16), Px(12));
            Ui.Slider(g, sliderRect, maxVolume / 100f, Theme.Amber, s);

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
            if (e.Y >= sliderRect.Y - 8 && e.Y <= sliderRect.Bottom + 8) { dragging = true; ApplyFromX(e.X); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) { ApplyFromX(e.X); return; }
            bool overControl = doneRect.Contains(e.Location) || detailsRect.Contains(e.Location);
            Cursor = overControl ? Cursors.Hand : Cursors.Default;
            Invalidate(detailsRect with { Width = detailsRect.Width + 2, Height = detailsRect.Height + 2 });
        }

        protected override void OnMouseUp(MouseEventArgs e) => dragging = false;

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
            else if (e.KeyCode == Keys.Enter && !roomBox.DroppedDown) { DialogResult = DialogResult.OK; Close(); }
            base.OnKeyDown(e);
        }

        internal bool ShouldCommitOnDeactivate => !roomBox.DroppedDown;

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
