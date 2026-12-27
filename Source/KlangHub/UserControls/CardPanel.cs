using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public class CardPanel : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public string Caption { get; set; } = string.Empty;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public Glyph Glyph { get; set; }

        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Theme.Ink);

            var body = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRounded(g, body, Theme.RadCard * s, Theme.Surface);
            Theme.DrawRounded(g, body, Theme.RadCard * s, Theme.Line);
            Ui.Text(g, Caption, Ui.Font(this, Face.Display, 18f), Theme.Ivory,
                    new Rectangle(Padding.Left, Ui.Px(this, 16), Width - Padding.Horizontal, Ui.Px(this, 28)));
        }
    }

    public sealed class HairLine : Panel
    {
        public HairLine()
        {
            Dock = DockStyle.Top;
            Height = 1;
            Margin = new Padding(0);
            BackColor = Theme.Line;
        }
    }

    public sealed class FieldFrame : Panel
    {
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Focused2 { get; set; }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public float Radius { get; set; } = Theme.RadControl;

        public FieldFrame()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Ink2;
            Padding = new Padding(11, 6, 11, 6);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float radius = Radius * Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Ui.Behind(this));
            var r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRounded(g, r, radius, Theme.Ink2);
            Theme.DrawRounded(g, r, radius, Focused2 ? Theme.Amber : Theme.Line);
        }
    }
}
