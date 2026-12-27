using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class RoomBarControl : Control
    {
        private const int BarH = 60;

        private readonly Func<IReadOnlyList<DeviceControl>> members;
        private Rectangle percentRect, muteRect, minusRect, plusRect, trackRect;
        private bool dragging;
        private int hovered = -1;

        public event EventHandler? RoomChanged;

        public string RoomName { get; }

        public RoomBarControl(string roomName, Func<IReadOnlyList<DeviceControl>> membersIn)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                     | ControlStyles.Selectable, true);
            RoomName = roomName;
            members = membersIn;
            Height = Ui.Px(this, BarH);
            Margin = new Padding(0);
            BackColor = Theme.Ink;
            TabStop = true;
        }

        private IReadOnlyList<DeviceControl> Members => members();

        public int Level
        {
            get => RoomVolume.LevelOf(Members.Select(d => d.VolumePercent).ToArray());
        }

        private bool AllMuted => Members.Count > 0 && Members.All(d => d.IsMuted);

        private void Arrange()
        {
            int middle = Height / 2 + Ui.Px(this, 4), hit = Ui.Px(this, 28);
            Rectangle Spot(int right) => new(right - hit, middle - hit / 2, hit, hit);

            percentRect = new Rectangle(Width - Ui.Px(this, 58), middle - hit / 2, Ui.Px(this, 56), hit);
            plusRect = Spot(percentRect.Left - Ui.Px(this, 2));
            int track = Math.Clamp(Width - Ui.Px(this, 560), Ui.Px(this, 90), Ui.Px(this, 220));
            trackRect = new Rectangle(plusRect.Left - Ui.Px(this, 12) - track, middle - Ui.Px(this, 5), track, Ui.Px(this, 10));
            minusRect = Spot(trackRect.Left - Ui.Px(this, 12));
            muteRect = Spot(minusRect.Left - Ui.Px(this, 4));
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Arrange();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Theme.Ink);

            var list = Members;
            bool playing = list.Any(d => d.IsPlaying);
            int middle = Height / 2 + Ui.Px(this, 4);

            RoomPresets.DrawIcon(g, new RectangleF(2 * s, middle - 12 * s, 24 * s, 24 * s), RoomName, playing ? Theme.Amber : Theme.Slate);

            int left = Ui.Px(this, 40), width = muteRect.Left - Ui.Px(this, 12) - left;
            Ui.Text(g, RoomName, Ui.Font(this, Face.Display, 20f), Theme.Ivory,
                    new Rectangle(left, middle - Ui.Px(this, 24), width, Ui.Px(this, 28)));
            Ui.Text(g, Summary(list, playing), Ui.Font(this, Face.Text, 13f), Theme.Slate,
                    new Rectangle(left, middle + Ui.Px(this, 3), width, Ui.Px(this, 20)));

            bool silent = AllMuted;
            DrawMark(g, silent ? Glyph.Muted : Glyph.Volume, muteRect, 20 * s, silent ? Theme.Amber : null, 0);
            DrawMark(g, Glyph.Minus, minusRect, 14 * s, null, 1);
            DrawMark(g, Glyph.Plus, plusRect, 14 * s, null, 2);
            Ui.Slider(g, trackRect, Level / 100f, silent ? Theme.Slate2 : Theme.Amber, s);
            Ui.Text(g, silent ? Properties.Strings.Card_Muted_Text : Level + " %", Ui.Font(this, Face.Text, 13f),
                    silent ? Theme.Amber : Theme.Slate, percentRect, Ui.Right);

            if (Focused && ShowFocusCues) Theme.DrawFocusRing(g, ClientRectangle, Theme.RadControl * s);
        }

        private void DrawMark(Graphics g, Glyph glyph, Rectangle spot, float size, Color? color, int index)
        {
            if (hovered == index) Theme.FillRounded(g, spot, spot.Height / 2f, Theme.Raised);
            Glyphs.Draw(g, glyph, new RectangleF(spot.X + (spot.Width - size) / 2f, spot.Y + (spot.Height - size) / 2f, size, size),
                        color ?? (hovered == index ? Theme.Ivory : Theme.Slate), 1.9f);
        }

        private static string Summary(IReadOnlyList<DeviceControl> list, bool playing)
        {
            string count = list.Count == 1
                ? Properties.Strings.Room_SpeakersOne_Text
                : string.Format(Properties.Strings.Room_SpeakersMany_Text, list.Count);

            int n = list.Count(d => d.IsPlaying);
            if (!playing || n == 0)
                return count;

            string p = n == 1
                ? Properties.Strings.Label_RoomSummaryPlayingOne_Text
                : string.Format(Properties.Strings.Label_RoomSummaryPlayingMany_Text, n);
            return count + ", " + p;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) { ApplyFromX(e.X); return; }

            int h = muteRect.Contains(e.Location) ? 0
                  : minusRect.Contains(e.Location) ? 1
                  : plusRect.Contains(e.Location) ? 2 : -1;
            bool onTrack = TrackHit(e.Location);
            Cursor = (h >= 0 || onTrack) ? Cursors.Hand : Cursors.Default;
            if (h != hovered) { hovered = h; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (hovered != -1) { hovered = -1; Invalidate(); }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button != MouseButtons.Left) return;

            if (muteRect.Contains(e.Location)) { ToggleMute(); return; }
            if (minusRect.Contains(e.Location)) { Shift(-1); return; }
            if (plusRect.Contains(e.Location)) { Shift(+1); return; }

            if (TrackHit(e.Location))
            {
                dragging = true;
                ApplyFromX(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e) => dragging = false;

        protected override bool IsInputKey(Keys keyData) =>
            keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Left:
                case Keys.Down: Shift(-1); e.Handled = true; break;
                case Keys.Right:
                case Keys.Up: Shift(+1); e.Handled = true; break;
                case Keys.M: ToggleMute(); e.Handled = true; break;
            }
            base.OnKeyDown(e);
        }

        private void ToggleMute()
        {
            bool mute = !AllMuted;
            foreach (var d in Members) d.SetMuted(mute);
            Invalidate();
            RoomChanged?.Invoke(this, EventArgs.Empty);
        }

        private int[]? mixBeforeSilence;

        public void SetLevel(int target)
        {
            var list = Members;
            if (list.Count == 0) return;

            var current = list.Select(d => d.VolumePercent).ToArray();
            var caps = list.Select(d => d.MaxVolumePercent).ToArray();

            var basis = current;
            if (current.All(v => v <= 0) && target > 0
                && mixBeforeSilence != null && mixBeforeSilence.Length == current.Length)
                basis = mixBeforeSilence;
            else if (current.Any(v => v > 0))
                mixBeforeSilence = current;

            var scaled = RoomVolume.Scale(basis, caps, target);

            for (int i = 0; i < list.Count; i++)
                list[i].SetVolumePercent(scaled[i]);

            Invalidate();
            RoomChanged?.Invoke(this, EventArgs.Empty);
        }

        private int StepPercent
        {
            get
            {
                int step = 0;
                foreach (var member in Members)
                    step = Math.Max(step, member.StepPercent);
                return Math.Max(1, step);
            }
        }

        private bool TrackHit(Point p) => IsOnTrack(trackRect, p);

        internal static bool IsOnTrack(Rectangle track, Point p)
            => p.Y >= track.Y - 8 && p.Y <= track.Bottom + 8
               && p.X >= track.X - 4 && p.X <= track.Right + 4;

        private void Shift(int direction) => SetLevel(Level + direction * StepPercent);

        private void ApplyFromX(int x)
        {
            if (trackRect.Width <= 0) return;
            float t = Math.Clamp((x - trackRect.X) / (float)trackRect.Width, 0f, 1f);
            SetLevel((int)Math.Round(t * 100));
        }
    }
}
