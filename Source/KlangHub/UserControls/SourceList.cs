using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Core.Audio;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class SourceList : Control
    {
        private const int RowHeight = 68;
        private const int Bars = 24;

        private readonly Dictionary<string, float> shown = new();
        private readonly Dictionary<string, DateTime> sounded = new();
        private IReadOnlyList<OutputLevel> outputs = Array.Empty<OutputLevel>();
        private string? chosen, live;
        private int hovered = -1, marked;

        public event Action<string?>? Picked;

        public SourceList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                     | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Dock = DockStyle.Top;
            TabStop = true;
            AccessibleRole = AccessibleRole.List;
            Height = Ui.Px(this, RowHeight);
        }

        public string? Chosen => chosen;

        public void Mark(string? chosenIn, string? liveIn)
        {
            if (chosen == chosenIn && live == liveIn) return;
            chosen = chosenIn;
            live = liveIn;
            Invalidate();
        }

        public void Measure(IReadOnlyList<OutputLevel> levels)
        {
            outputs = levels.OrderBy(o => o.Flow == AudioFlow.Render ? 0 : 1).ThenBy(o => o.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (var output in outputs)
            {
                var before = shown.GetValueOrDefault(output.Id);
                shown[output.Id] = Math.Max(AudioLevel.ToHeight(output.Peak), before * 0.82f);
                if (output.Peak > SourceChooser.Audible) sounded[output.Id] = DateTime.UtcNow;
            }
            var height = Ui.Px(this, RowHeight) * (outputs.Count + 1);
            if (Height != height) Height = height;
            Invalidate();
        }

        private string? IdAt(int row) => row <= 0 || row > outputs.Count ? null : outputs[row - 1].Id;

        private bool Sounds(string id) => sounded.TryGetValue(id, out var last) && DateTime.UtcNow - last < TimeSpan.FromSeconds(1);

        internal string Describe(OutputLevel output)
        {
            var words = new List<string>();
            if (output.Id == live) words.Add(Properties.Strings.Source_Live_Text);
            words.Add(Sounds(output.Id) ? Properties.Strings.Source_Sound_Text : Properties.Strings.Source_Silent_Text);
            if (output.IsDefault) words.Add(Properties.Strings.Source_Default_Text);
            if (output.Flow != AudioFlow.Render) words.Add(Properties.Strings.Source_Input_Text);
            return string.Join(", ", words);
        }

        private Rectangle RowAt(int row)
            => new(0, row * Ui.Px(this, RowHeight) + Ui.Px(this, 3), Width - 1, Ui.Px(this, RowHeight - 6));

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Ui.Behind(this));
            for (int row = 0; row <= outputs.Count; row++)
                DrawRow(g, row, s);
        }

        private void DrawRow(Graphics g, int row, float s)
        {
            int Px(float v) => Ui.Px(this, v);
            var output = row == 0 ? null : outputs[row - 1];
            var area = RowAt(row);
            bool active = output?.Id == chosen, hover = row == hovered, isLive = output != null && output.Id == live;

            if (active || hover)
                Theme.FillRounded(g, area, 14 * s, active ? Theme.Selected : Theme.Raised);
            if (active)
                Theme.DrawRounded(g, area, 14 * s, Theme.PlayingEdge);

            var ring = new RectangleF(area.X + 16 * s, area.Y + area.Height / 2f - 9 * s, 18 * s, 18 * s);
            using (var pen = new Pen(active ? Theme.Amber : Theme.Slate2, 1.6f * s))
                g.DrawEllipse(pen, ring);
            if (active)
                using (var dot = new SolidBrush(Theme.Amber))
                    g.FillEllipse(dot, RectangleF.Inflate(ring, -5 * s, -5 * s));

            int left = area.X + Px(50), meter = output == null || Width < Px(420) ? 0 : Px(Bars * 6);
            int width = area.Right - left - Px(18) - (meter > 0 ? meter + Px(18) : 0);
            Ui.Text(g, output?.Name ?? Properties.Strings.Source_Auto_Text, Ui.Font(this, active ? Face.TextStrong : Face.Text, 14.5f), Theme.Ivory,
                    new Rectangle(left, area.Y + Px(9), width, Px(23)));
            Ui.Text(g, output == null ? Properties.Strings.Source_AutoHint_Text : Describe(output), Ui.Font(this, Face.Text, 12.5f),
                    isLive ? Theme.Amber : Theme.Slate, new Rectangle(left, area.Y + Px(32), width, Px(20)));

            if (meter > 0)
                DrawMeter(g, new RectangleF(area.Right - Px(18) - meter, area.Y + area.Height / 2f - 9 * s, meter, 18 * s),
                          shown.GetValueOrDefault(output!.Id), isLive, s);
            if (row == marked && Focused && ShowFocusCues)
                Theme.DrawFocusRing(g, area, 14 * s);
        }

        private static void DrawMeter(Graphics g, RectangleF area, float level, bool live, float s)
        {
            using var on = new SolidBrush(live ? Theme.Amber : Theme.Slate);
            using var off = new SolidBrush(Theme.MeterOff);
            for (int i = 0; i < Bars; i++)
                g.FillRectangle(level * Bars > i ? on : off, area.X + i * 6 * s, area.Y, 3.5f * s, area.Height);
        }

        private int Hit(Point p)
        {
            for (int row = 0; row <= outputs.Count; row++)
                if (RowAt(row).Contains(p)) return row;
            return -1;
        }

        internal void Pick(int row)
        {
            if (row < 0 || row > outputs.Count) return;
            marked = row;
            AccessibleName = row == 0 ? Properties.Strings.Source_Auto_Text : outputs[row - 1].Name;
            Picked?.Invoke(IdAt(row));
            Invalidate();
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

        protected override void OnMouseLeave(EventArgs e) { hovered = -1; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) Pick(Hit(e.Location));
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData) => keyData is Keys.Up or Keys.Down || base.IsInputKey(keyData);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode is Keys.Up or Keys.Down)
            {
                marked = Math.Clamp(marked + (e.KeyCode == Keys.Up ? -1 : 1), 0, outputs.Count);
                AccessibleName = marked == 0 ? Properties.Strings.Source_Auto_Text : outputs[marked - 1].Name;
                Invalidate();
                e.Handled = true;
            }
            else if (e.KeyCode is Keys.Space or Keys.Enter)
            {
                Pick(marked);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }
}
