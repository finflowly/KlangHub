using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using KlangHub.Classes;

namespace KlangHub.Look
{
    public enum Face
    {
        Display,
        Text,
        TextStrong,
        Mono,
    }

    public static class Ui
    {
        public const TextFormatFlags Left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter;
        public const TextFormatFlags Right = TextFormatFlags.Right | TextFormatFlags.VerticalCenter;
        public const TextFormatFlags Centre = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;

        private const TextFormatFlags Always = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;
        private const TextFormatFlags OneLine = Always | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;

        private static readonly Dictionary<(Face, int), Font> fonts = new();

        [ThreadStatic]
        internal static float? ZoomForPictures;

        public static float Scale(Control c) => ZoomForPictures ?? Math.Max(1f, c.DeviceDpi / 96f);

        public static int Px(Control c, float value) => (int)MathF.Round(value * Scale(c));

        public static Font Font(Control c, Face face, float size)
        {
            int px = Math.Max(1, Px(c, size));
            if (fonts.TryGetValue((face, px), out var known))
                return known;

            var like = face switch
            {
                Face.Display => Theme.Name,
                Face.TextStrong => Theme.Label,
                Face.Mono => Theme.Mono,
                _ => Theme.Body,
            };
            return fonts[(face, px)] = new Font(like.FontFamily, px, like.Style, GraphicsUnit.Pixel);
        }

        public static void Text(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags align = Left)
            => TextRenderer.DrawText(g, text, font, r, color, align | OneLine);

        public static int Width(string text, Font font)
            => TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), OneLine).Width;

        public static int WrappedHeight(string text, Font font, int width)
            => TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue),
                                        Always | TextFormatFlags.WordBreak).Height;

        public static void WrappedText(Graphics g, string text, Font font, Color color, Rectangle r)
        {
            int height = Math.Min(r.Height, WrappedHeight(text, font, r.Width));
            var middle = new Rectangle(r.X, r.Y + (r.Height - height) / 2, r.Width, height);
            TextRenderer.DrawText(g, text, font, middle, color, Always | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }

        public static Color Behind(Control c)
        {
            for (var p = c.Parent; p != null; p = p.Parent)
                if (p.BackColor.A == 255)
                    return p.BackColor;
            return Theme.Ink;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }

        public static void Slider(Graphics g, Rectangle track, float level, Color fill, float scale, float? cap = null)
        {
            level = Math.Clamp(level, 0f, 1f);
            float middle = track.Y + track.Height / 2f, thick = 6f * scale, knob = 16f * scale;
            var rail = new RectangleF(track.X, middle - thick / 2f, track.Width, thick);
            Theme.FillRounded(g, rail, thick / 2f, Theme.Groove);

            float x = track.X + track.Width * level;
            if (x - track.X >= 1f)
                Theme.FillRounded(g, rail with { Width = Math.Max(thick, x - track.X) }, thick / 2f, fill);

            if (cap is float limit && limit < 1f)
            {
                using var mark = new SolidBrush(Theme.Ember);
                g.FillRectangle(mark, track.X + track.Width * limit - scale, middle - 7f * scale, 2f * scale, 14f * scale);
            }

            using var ivory = new SolidBrush(Theme.Ivory);
            g.FillEllipse(ivory, x - knob / 2f, middle - knob / 2f, knob, knob);
        }

        public static void Wave(Graphics g, Rectangle r, bool alive, float scale)
        {
            float bar = 3f * scale, step = 6f * scale;
            int count = Math.Min(AudioWave.Capacity, (int)((r.Width + step - bar) / step));
            if (count <= 0)
                return;

            var heights = alive ? AudioWave.Shared.Latest(count) : null;
            float middle = r.Y + r.Height / 2f;
            for (int i = 0; i < count; i++)
            {
                float h = Math.Max(bar, (heights?[i] ?? 0f) * r.Height);
                var color = alive
                    ? Color.FromArgb(80 + 175 * (i + 1) / count, Theme.Amber)
                    : Theme.MeterOff;
                Theme.FillRounded(g, new RectangleF(r.X + i * step, middle - h / 2f, bar, h), bar / 2f, color);
            }
        }
    }
}
