using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class SectionList : Control
    {
        private const int RowHeight = 48;

        private readonly Panel scroller;
        private int current;
        private int hovered = -1;

        public SectionList(Panel scrollerIn)
        {
            scroller = scrollerIn;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Dock = DockStyle.Left;
            Width = Ui.Px(this, 268);
            BackColor = Theme.Ink;
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            scroller.Scroll += (s, e) => FollowScroll();
            scroller.MouseWheel += (s, e) => FollowScroll();
        }

        private List<CardPanel> Sections => scroller.Controls.OfType<CardPanel>().OrderBy(c => c.Top).ToList();

        public int Current => current;

        public void Go(int index)
        {
            var sections = Sections;
            if (index < 0 || index >= sections.Count) return;
            scroller.AutoScrollPosition = new Point(0, sections[index].Top - scroller.AutoScrollPosition.Y);
            current = index;
            AccessibleName = sections[index].Caption;
            Invalidate();
        }

        private void FollowScroll()
        {
            var sections = Sections;
            int top = Math.Max(0, sections.FindLastIndex(c => c.Top <= Ui.Px(this, 90)));
            if (top == current) return;
            current = top;
            Invalidate();
        }

        private Rectangle RowAt(int index)
            => new(0, index * Ui.Px(this, RowHeight), Width - Ui.Px(this, 24), Ui.Px(this, RowHeight - 4));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Theme.Ink);

            var sections = Sections;
            for (int i = 0; i < sections.Count; i++)
            {
                var row = RowAt(i);
                bool active = i == current, hover = i == hovered;
                if (active || hover)
                    Theme.FillRounded(g, row, 14 * s, active ? Theme.Raised : Theme.Surface);

                Glyphs.Draw(g, sections[i].Glyph, new RectangleF(14 * s, row.Y + 12 * s, 20 * s, 20 * s),
                            active ? Theme.Amber : Theme.Slate);
                int left = Ui.Px(this, 46);
                Ui.Text(g, sections[i].Caption, Ui.Font(this, active ? Face.TextStrong : Face.Text, 14f),
                        active || hover ? Theme.Ivory : Theme.Slate,
                        new Rectangle(left, row.Y, row.Width - left - Ui.Px(this, 10), row.Height));

                if (active && Focused && ShowFocusCues)
                    Theme.DrawFocusRing(g, row, 14 * s);
            }
        }

        private int Hit(Point p)
        {
            for (int i = 0; i < Sections.Count; i++)
                if (RowAt(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int over = Hit(e.Location);
            if (over != hovered)
            {
                hovered = over;
                Cursor = over >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hovered = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Go(Hit(e.Location));
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Up or Keys.Down)
            {
                Go(current + (e.KeyCode == Keys.Up ? -1 : 1));
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
