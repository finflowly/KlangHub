using System.Drawing;
using System.Drawing.Drawing2D;
using KlangHub.Classes;

namespace KlangHub.Look
{
    public enum Glyph
    {
        None,
        Rooms,
        Settings,
        Log,
        Speaker,
        Television,
        Soundbar,
        Group,
        Volume,
        Muted,
        More,
        Rescan,
        Play,
        Pause,
        Note,
        Cast,
        Plus,
        Minus,
        Scenes,
    }

    public static class Glyphs
    {
        public static void Draw(Graphics g, Glyph glyph, RectangleF r, Color color, float weight = 1.7f)
        {
            if (glyph == Glyph.None)
                return;

            var before = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(r.X, r.Y);
            g.ScaleTransform(r.Width / 24f, r.Height / 24f);
            using var pen = new Pen(color, weight) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            using var fill = new SolidBrush(color);

            switch (glyph)
            {
                case Glyph.Rooms:
                    g.DrawLines(pen, new PointF[] { new(4, 11), new(12, 4.5f), new(20, 11), new(20, 19.5f), new(4, 19.5f), new(4, 11) });
                    g.DrawLines(pen, new PointF[] { new(10, 19.5f), new(10, 14.5f), new(14, 14.5f), new(14, 19.5f) });
                    break;
                case Glyph.Scenes:
                    using (var moon = new GraphicsPath())
                    {
                        moon.AddArc(4, 4, 16, 16, 20, 230);
                        moon.AddArc(9.5f, 1.5f, 13, 13, 215, -190);
                        moon.CloseFigure();
                        g.DrawPath(pen, moon);
                    }
                    break;
                case Glyph.Settings:
                    g.DrawLine(pen, 4, 7, 13, 7);
                    g.DrawLine(pen, 19, 7, 20, 7);
                    g.DrawLine(pen, 4, 17, 5, 17);
                    g.DrawLine(pen, 11, 17, 20, 17);
                    Circle(g, pen, 16, 7, 2.6f);
                    Circle(g, pen, 8, 17, 2.6f);
                    break;
                case Glyph.Log:
                    g.DrawLine(pen, 4, 6, 20, 6);
                    g.DrawLine(pen, 4, 12, 14, 12);
                    g.DrawLine(pen, 4, 18, 17, 18);
                    break;
                case Glyph.Speaker:
                    Box(g, pen, 6, 2.5f, 12, 19, 3);
                    Circle(g, pen, 12, 14.5f, 3.2f);
                    Circle(g, pen, 12, 7, 0.8f);
                    break;
                case Glyph.Television:
                    Box(g, pen, 2.5f, 4.5f, 19, 12.5f, 2.5f);
                    g.DrawLine(pen, 8.5f, 20.5f, 15.5f, 20.5f);
                    break;
                case Glyph.Soundbar:
                    Box(g, pen, 2, 8.5f, 20, 7, 2.5f);
                    Circle(g, pen, 7, 12, 1.2f);
                    Circle(g, pen, 17, 12, 1.2f);
                    break;
                case Glyph.Group:
                    Box(g, pen, 3, 4, 8, 16, 2.4f);
                    Box(g, pen, 13, 4, 8, 16, 2.4f);
                    Circle(g, pen, 7, 14, 1.8f);
                    Circle(g, pen, 17, 14, 1.8f);
                    break;
                case Glyph.Volume:
                    Horn(g, pen);
                    g.DrawArc(pen, 10, 7.5f, 7, 9, -55, 110);
                    g.DrawArc(pen, 7.5f, 4.5f, 13.5f, 15, -48, 96);
                    break;
                case Glyph.Muted:
                    Horn(g, pen);
                    g.DrawLine(pen, 16, 9.5f, 21, 14.5f);
                    g.DrawLine(pen, 21, 9.5f, 16, 14.5f);
                    break;
                case Glyph.More:
                    foreach (var y in new[] { 5.5f, 12f, 18.5f })
                        g.FillEllipse(fill, 10.2f, y - 1.8f, 3.6f, 3.6f);
                    break;
                case Glyph.Rescan:
                    g.DrawArc(pen, 4, 4, 16, 16, 0, 310);
                    g.DrawLines(pen, new PointF[] { new(20, 2.8f), new(18.6f, 7.4f), new(14, 6.6f) });
                    break;
                case Glyph.Play:
                    using (var p = new Pen(color, 2.4f) { LineJoin = LineJoin.Round })
                    {
                        var triangle = new PointF[] { new(9, 6), new(18.5f, 12), new(9, 18) };
                        g.FillPolygon(fill, triangle);
                        g.DrawPolygon(p, triangle);
                    }
                    break;
                case Glyph.Pause:
                    Theme.FillRounded(g, new RectangleF(6, 4.5f, 4.2f, 15), 1.5f, color);
                    Theme.FillRounded(g, new RectangleF(13.8f, 4.5f, 4.2f, 15), 1.5f, color);
                    break;
                case Glyph.Note:
                    g.DrawLines(pen, new PointF[] { new(9, 17.5f), new(9, 5.5f), new(19, 3.5f), new(19, 15.5f) });
                    Circle(g, pen, 6.5f, 17.5f, 2.5f);
                    Circle(g, pen, 16.5f, 15.5f, 2.5f);
                    break;
                case Glyph.Cast:
                    g.DrawLines(pen, new PointF[] { new(3, 8), new(3, 5), new(21, 5), new(21, 19), new(14, 19) });
                    g.DrawArc(pen, -4, 12, 14, 14, 270, 90);
                    g.DrawArc(pen, -0.5f, 15.5f, 7, 7, 270, 90);
                    break;
                case Glyph.Plus:
                    g.DrawLine(pen, 5, 12, 19, 12);
                    g.DrawLine(pen, 12, 5, 12, 19);
                    break;
                case Glyph.Minus:
                    g.DrawLine(pen, 5, 12, 19, 12);
                    break;
            }
            g.Restore(before);
        }

        private static void Horn(Graphics g, Pen pen)
            => g.DrawPolygon(pen, new PointF[] { new(3.5f, 9.5f), new(7, 9.5f), new(11.5f, 5.5f), new(11.5f, 18.5f), new(7, 14.5f), new(3.5f, 14.5f) });

        private static void Circle(Graphics g, Pen pen, float x, float y, float radius)
            => g.DrawEllipse(pen, x - radius, y - radius, radius * 2, radius * 2);

        private static void Box(Graphics g, Pen pen, float x, float y, float w, float h, float radius)
        {
            using var path = Theme.RoundedRect(new RectangleF(x, y, w, h), radius);
            g.DrawPath(pen, path);
        }
    }
}
