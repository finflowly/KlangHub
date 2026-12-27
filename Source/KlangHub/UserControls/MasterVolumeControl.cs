using System;
using System.Drawing;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class MasterVolumeControl : Control
    {
        private float level = 0.5f;
        private bool dragging;
        private Rectangle muteRect, trackRect;

        public event Action<float>? VolumeDragged;
        public event Action? MuteClicked;

        public MasterVolumeControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            AccessibleRole = AccessibleRole.Slider;
            Size = new Size(370, 48);
            BackColor = Theme.Ink2;
        }

        public void ShowLevel(float current)
        {
            if (dragging || Math.Abs(current - level) < 0.004f) return;
            level = Math.Clamp(current, 0f, 1f);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Ui.Behind(this));
            Theme.FillRounded(g, new RectangleF(0, 0, Width, Height), Height / 2f, Theme.Ink2);

            int mark = Ui.Px(this, 22), percent = Ui.Px(this, 48), pad = Ui.Px(this, 18);
            muteRect = new Rectangle(pad, (Height - mark) / 2, mark, mark);
            Glyphs.Draw(g, Glyph.Volume, muteRect, Theme.Slate);

            int left = muteRect.Right + Ui.Px(this, 16);
            trackRect = new Rectangle(left, Height / 2 - Ui.Px(this, 5), Width - left - percent - pad - Ui.Px(this, 8), Ui.Px(this, 10));
            Ui.Slider(g, trackRect, level, Theme.Amber, s);
            Ui.Text(g, (int)Math.Round(level * 100) + " %", Ui.Font(this, Face.Text, 14f), Theme.Ivory,
                    new Rectangle(Width - pad - percent, 0, percent, Height), Ui.Right);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (muteRect.Contains(e.Location)) { MuteClicked?.Invoke(); return; }
            if (e.Y >= trackRect.Y - 8 && e.Y <= trackRect.Bottom + 8) { dragging = true; ApplyFromX(e.X); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) ApplyFromX(e.X);
            else Cursor = (muteRect.Contains(e.Location) || (e.Y >= trackRect.Y - 8 && e.Y <= trackRect.Bottom + 8)) ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e) => dragging = false;

        private void ApplyFromX(int x)
        {
            if (trackRect.Width <= 0) return;
            float t = Math.Clamp((x - trackRect.X) / (float)trackRect.Width, 0f, 1f);
            if (Math.Abs(t - level) < 0.004f) return;
            level = t;
            Invalidate();
            VolumeDragged?.Invoke(level);
        }
    }
}
