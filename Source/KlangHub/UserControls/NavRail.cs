using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class NavRail : Control
    {
        private sealed class Item
        {
            public required string Text { get; set; }
            public required Glyph Glyph { get; init; }
            public required Control Page { get; init; }
            public bool Shown { get; set; } = true;
            public Rectangle Bounds { get; set; }
        }

        private const int RailWidth = 108;

        private readonly List<Item> items = new();
        private int selected;
        private int hovered = -1;

        public event EventHandler? SelectedPageChanged;

        public NavRail()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Dock = DockStyle.Left;
            Width = Ui.Px(this, RailWidth);
            BackColor = Theme.Ink;
            TabStop = true;
            AccessibleRole = AccessibleRole.PageTabList;
        }

        public void AddPage(Control page, string text, Glyph glyph)
        {
            page.Dock = DockStyle.Fill;
            page.Visible = items.Count == 0;
            items.Add(new Item { Text = text, Page = page, Glyph = glyph });
            Arrange();
        }

        public void SetText(Control page, string text)
        {
            var item = items.FirstOrDefault(i => i.Page == page);
            if (item == null || item.Text == text) return;
            item.Text = text;
            Arrange();
        }

        public void SetShown(Control page, bool shown)
        {
            var item = items.FirstOrDefault(i => i.Page == page);
            if (item == null || item.Shown == shown) return;
            item.Shown = shown;
            if (!shown && SelectedPage == page)
                Select(items.FirstOrDefault(i => i.Shown)?.Page);
            else
                page.Visible = shown && SelectedPage == page;
            Arrange();
        }

        public Control? SelectedPage => selected < items.Count ? items[selected].Page : null;

        public bool Step(int direction)
        {
            if (items.Count(i => i.Shown) <= 1) return false;
            int index = selected;
            do index = (index + direction + items.Count) % items.Count;
            while (!items[index].Shown);
            SelectIndex(index);
            return true;
        }

        public void Select(Control? page) => SelectIndex(items.FindIndex(i => i.Page == page));

        private void SelectIndex(int index)
        {
            if (index < 0 || !items[index].Shown) return;
            selected = index;
            for (int i = 0; i < items.Count; i++)
                items[i].Page.Visible = i == index;
            items[index].Page.BringToFront();
            AccessibleName = items[index].Text;
            Invalidate();
            SelectedPageChanged?.Invoke(this, EventArgs.Empty);
        }

        private Font Caption(bool active) => Ui.Font(this, active ? Face.TextStrong : Face.Text, 12.5f);

        private void Arrange()
        {
            int y = Ui.Px(this, 78);
            foreach (var item in items)
            {
                item.Bounds = item.Shown ? new Rectangle(0, y, Width, Ui.Px(this, 64)) : Rectangle.Empty;
                if (item.Shown) y += Ui.Px(this, 72);
            }
            Invalidate();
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
            Theme.DrawBrandMark(g, Width / 2f, 38 * s, 1.12f * s);

            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (!item.Shown) continue;

                bool active = i == selected, hover = i == hovered;
                var pill = new RectangleF((Width - 58 * s) / 2f, item.Bounds.Y + 2 * s, 58 * s, 34 * s);
                if (active || hover)
                    Theme.FillRounded(g, pill, pill.Height / 2f, active ? Theme.Selected : Theme.Raised);

                Glyphs.Draw(g, item.Glyph, new RectangleF(Width / 2f - 10.5f * s, pill.Y + 6.5f * s, 21 * s, 21 * s),
                            active ? Theme.Amber : hover ? Theme.Ivory : Theme.Slate);
                Ui.Text(g, item.Text, Caption(active), active || hover ? Theme.Ivory : Theme.Slate,
                        new Rectangle(Ui.Px(this, 4), item.Bounds.Y + Ui.Px(this, 40), Width - Ui.Px(this, 8), Ui.Px(this, 20)), Ui.Centre);

                if (active && Focused && ShowFocusCues)
                    Theme.DrawFocusRing(g, RectangleF.Inflate(pill, 3 * s, 3 * s), pill.Height / 2f + 3 * s);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int over = items.FindIndex(i => i.Shown && i.Bounds.Contains(e.Location));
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
            SelectIndex(items.FindIndex(i => i.Shown && i.Bounds.Contains(e.Location)));
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Up or Keys.Down)
                e.Handled = Step(e.KeyCode == Keys.Up ? -1 : 1);
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
