using System;
using System.Drawing;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class ToggleSwitch : CheckBox
    {
        private const int SwW = 52, SwH = 30, RowH = 54;

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Hint { get; set; } = string.Empty;

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                     | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = Theme.Body;
            Height = Ui.Px(this, RowH);
        }

        public override Size GetPreferredSize(Size proposedSize)
            => new Size(proposedSize.Width > 0 ? proposedSize.Width : Width, Ui.Px(this, RowH));

        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnEnter(EventArgs e) { base.OnEnter(e); Invalidate(); }
        protected override void OnLeave(EventArgs e) { base.OnLeave(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Ui.Behind(this));

            var track = new RectangleF(Width - SwW * s - 1.5f, (Height - SwH * s) / 2f, SwW * s, SwH * s);
            if (Checked)
                Theme.FillRounded(g, track, track.Height / 2f, Theme.Amber);
            else
            {
                Theme.FillRounded(g, track, track.Height / 2f, Theme.Ink2);
                Theme.DrawRounded(g, track, track.Height / 2f, Hovered ? Theme.Slate : Theme.LineHi, 1.5f * s);
            }

            float knob = (Checked ? 22 : 16) * s, inset = (track.Height - knob) / 2f;
            using (var b = new SolidBrush(Checked ? Theme.OnAmber : Theme.Slate))
                g.FillEllipse(b, Checked ? track.Right - knob - inset : track.X + inset, track.Y + inset, knob, knob);

            var words = new Rectangle(2, 0, (int)track.X - Ui.Px(this, 16), Height);
            if (Hint.Length > 0)
            {
                Ui.Text(g, Hint, Ui.Font(this, Face.Text, 12.5f), Theme.Slate, words with { Y = Height / 2 + Ui.Px(this, 1), Height = Ui.Px(this, 20) });
                words.Height = Height / 2 + Ui.Px(this, 2);
            }
            Ui.WrappedText(g, Text, Ui.Font(this, Face.Text, 14f), Enabled ? Theme.Ivory : Theme.Slate2, words);

            if (Focused && ShowFocusCues)
                Theme.DrawFocusRing(g, RectangleF.Inflate(track, 3 * s, 3 * s), track.Height / 2f + 3 * s);
        }

        private bool Hovered => ClientRectangle.Contains(PointToClient(MousePosition));
    }
}
