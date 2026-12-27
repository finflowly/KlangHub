using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class PillButton : Button
    {
        private bool hover, down;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Primary { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Chosen { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Glyph Glyph { get; set; }

        public PillButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                     | ControlStyles.SupportsTransparentBackColor, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = Theme.Button;
            Height = 44;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Ui.Behind(this));

            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color face, edge, text;
            if (Primary)
            {
                face = down ? Theme.AmberDim : hover ? Theme.Blend(Theme.Amber, Color.White, 0.12f) : Theme.Amber;
                edge = face;
                text = Theme.OnAmber;
            }
            else
            {
                face = Chosen ? Theme.Selected : !Enabled || down ? Theme.Ink2 : hover ? Theme.Raised : Theme.Surface;
                edge = Chosen ? Theme.PlayingEdge : Enabled && hover ? Theme.LineHi : Theme.Line;
                text = !Enabled ? Theme.Slate2 : Theme.Ivory;
            }

            Theme.FillRounded(g, r, r.Height / 2f, face);
            Theme.DrawRounded(g, r, r.Height / 2f, edge);

            var font = Ui.Font(this, Primary ? Face.TextStrong : Face.Text, 14f);
            int pad = Ui.Px(this, 14), mark = Glyph == Glyph.None ? 0 : Ui.Px(this, 18), gap = mark == 0 ? 0 : Ui.Px(this, 9);
            int width = Math.Min(Ui.Width(Text, font), Width - 2 * pad - mark - gap);
            int left = (Width - width - mark - gap) / 2;
            Glyphs.Draw(g, Glyph, new RectangleF(left, (Height - mark) / 2f, mark, mark), Chosen ? Theme.Amber : text);
            Ui.Text(g, Text, font, text, new Rectangle(left + mark + gap, 0, width + 1, Height));

            if (Focused && ShowFocusCues)
                Theme.DrawFocusRing(g, r, r.Height / 2f);
        }

        public override Size GetPreferredSize(Size proposedSize)
            => new(Ui.Width(Text, Ui.Font(this, Face.Text, 14f)) + Ui.Px(this, Glyph == Glyph.None ? 40 : 64), Ui.Px(this, 44));
    }
}
