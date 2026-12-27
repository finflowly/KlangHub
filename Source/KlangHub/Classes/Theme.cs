using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace KlangHub.Classes
{
    public static class Theme
    {
        public static readonly Color Ink = Color.FromArgb(0x0E, 0x10, 0x14);
        public static readonly Color Ink2 = Color.FromArgb(0x0B, 0x0D, 0x11);
        public static readonly Color Surface = Color.FromArgb(0x17, 0x1B, 0x23);
        public static readonly Color Raised = Color.FromArgb(0x20, 0x27, 0x2F);
        public static readonly Color Line = Color.FromArgb(0x2A, 0x32, 0x3D);
        public static readonly Color LineHi = Color.FromArgb(0x3A, 0x45, 0x52);

        public static readonly Color Amber = Color.FromArgb(0xE8, 0xB6, 0x5A);
        public static readonly Color AmberDim = Color.FromArgb(0xB9, 0x8B, 0x3E);
        public static readonly Color Ivory = Color.FromArgb(0xF3, 0xEC, 0xDD);
        public static readonly Color Slate = Color.FromArgb(0x8A, 0x9A, 0xA6);
        public static readonly Color Slate2 = Color.FromArgb(0x5E, 0x68, 0x78);

        public static readonly Color Blue = Color.FromArgb(0x4C, 0x9E, 0xBB);
        public static readonly Color Ember = Color.FromArgb(0xE5, 0x73, 0x4D);

        public static readonly Color MeterOff = Color.FromArgb(0x1E, 0x24, 0x2C);

        public static readonly Color AmberSoft = Color.FromArgb(36, 0xE8, 0xB6, 0x5A);
        public static readonly Color AmberTint = Color.FromArgb(16, 0xE8, 0xB6, 0x5A);
        public static readonly Color OnAmber = Color.FromArgb(0x19, 0x13, 0x08);

        public const int Grid = 8;
        public const int PadCard = 16;
        public const int Gap = 16;
        public const float RadCard = 14f;
        public const float RadControl = 9f;
        public const float RadPill = 999f;
        public const int HoverLift = 2;

        private static readonly string DisplayFamily = HasFamily("Segoe UI Variable Display") ? "Segoe UI Variable Display" : "Segoe UI";
        private static readonly string TextFamily = HasFamily("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        private static readonly string DisplaySemiName =
            HasFamily("Segoe UI Variable Display Semibold") ? "Segoe UI Variable Display Semibold"
            : HasFamily("Segoe UI Semibold") ? "Segoe UI Semibold" : DisplayFamily;
        private static readonly string TextSemiName =
            HasFamily("Segoe UI Variable Text Semibold") ? "Segoe UI Variable Text Semibold"
            : HasFamily("Segoe UI Semibold") ? "Segoe UI Semibold" : TextFamily;
        private static readonly bool DisplaySemiReal = !string.Equals(DisplaySemiName, DisplayFamily, StringComparison.OrdinalIgnoreCase);
        private static readonly bool TextSemiReal = !string.Equals(TextSemiName, TextFamily, StringComparison.OrdinalIgnoreCase);

        private static Font Semi(bool display, float size)
        {
            string fam = display ? DisplaySemiName : TextSemiName;
            bool real = display ? DisplaySemiReal : TextSemiReal;
            return new Font(fam, size, real ? FontStyle.Regular : FontStyle.Bold);
        }

        public static readonly Font Display = Semi(true, 18f);
        public static readonly Font Title = Semi(true, 15f);
        public static readonly Font Name = Semi(true, 13f);
        public static readonly Font Body = new Font(TextFamily, 10.5f, FontStyle.Regular);
        public static readonly Font Small = new Font(TextFamily, 9f, FontStyle.Regular);
        public static readonly Font Label = Semi(false, 8.5f);
        public static readonly Font Data = new Font(TextFamily, 9.5f, FontStyle.Regular);
        public static readonly Font Button = new Font(TextFamily, 9.5f, FontStyle.Regular);

        public static readonly SolidBrush BrushInk = new(Ink);
        public static readonly SolidBrush BrushSurface = new(Surface);
        public static readonly SolidBrush BrushAmber = new(Amber);
        public static readonly SolidBrush BrushIvory = new(Ivory);
        public static readonly SolidBrush BrushSlate = new(Slate);
        public static readonly Pen PenLine = new(Line, 1f);
        public static readonly Pen PenAmber = new(Amber, 1f);

        public static string CurrentFormatLabel = "WAV · 16-bit";

        public static string FormatPillText(KlangHub.Core.Models.SupportedStreamFormat format) => format switch
        {
            KlangHub.Core.Models.SupportedStreamFormat.Flac => "FLAC · 24-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Flac_16bit => "FLAC · 16-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Wav_16bit => "WAV · 16-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Wav_24bit => "WAV · 24-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Wav_32bit => "WAV · 32-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Wav => "WAV · 16-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Mp3_320 => "MP3 · 320",
            KlangHub.Core.Models.SupportedStreamFormat.Mp3_128 => "MP3 · 128",
            _ => "HiFi",
        };

        private static Image? backdrop;
        private static bool backdropTried;

        public static Image? Backdrop
        {
            get
            {
                if (backdropTried) return backdrop;
                backdropTried = true;
                try
                {
                    var bytes = ArtworkImage.Bytes;
                    if (bytes.Length > 0)
                        backdrop = Image.FromStream(new System.IO.MemoryStream(bytes));
                }
                catch { backdrop = null; }
                return backdrop;
            }
        }

        public const int BackdropVeilTop = 192;
        public const int BackdropVeilBottom = 230;

        private const float BackdropZoom = 1.9f;

        private const float BackdropCentreFraction = 0.375f;

        public static void PaintBackdrop(Graphics g, Control c, Point scrollOffset = default, int blurDivisor = 1,
                                         float veilScale = 1f)
        {
            g.Clear(Ink);
            var img = Backdrop;
            var form = c.FindForm();
            if (img == null || form == null) return;

            var win = form.ClientSize;
            if (win.Width <= 0 || win.Height <= 0) return;

            var origin = form.PointToClient(c.PointToScreen(Point.Empty));
            origin.Offset(-scrollOffset.X, -scrollOffset.Y);

            float scale = Math.Max(win.Width / (float)img.Width, win.Height / (float)img.Height) * BackdropZoom;
            float w = img.Width * scale, h = img.Height * scale;
            float x = (win.Width - w) / 2f;
            float top = Math.Max(0f, BackdropCentreFraction - win.Height / h);
            float y = -top * h;
            y = Math.Min(0f, Math.Max(y, win.Height - h));
            x -= origin.X;
            y -= origin.Y;

            var old = g.InterpolationMode;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (blurDivisor <= 1)
            {
                g.DrawImage(img, x, y, w, h);
            }
            else
            {
                int bw = Math.Max(1, c.ClientSize.Width / blurDivisor);
                int bh = Math.Max(1, c.ClientSize.Height / blurDivisor);
                var small = RentFrostBuffer(bw, bh);
                using (var sg = Graphics.FromImage(small))
                {
                    sg.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    sg.Clear(Ink);
                    sg.DrawImage(img, x / blurDivisor, y / blurDivisor, w / blurDivisor, h / blurDivisor);
                }
                g.DrawImage(small, new Rectangle(-1, -1, c.ClientSize.Width + 2, c.ClientSize.Height + 2),
                            new Rectangle(0, 0, bw, bh), GraphicsUnit.Pixel);
            }
            g.InterpolationMode = old;

            var veilRect = new RectangleF(-origin.X, -origin.Y, Math.Max(1, win.Width), Math.Max(1, win.Height));
            int vTop = (int)Math.Clamp(BackdropVeilTop * veilScale, 0, 255);
            int vBottom = (int)Math.Clamp(BackdropVeilBottom * veilScale, 0, 255);
            using (var veil = new LinearGradientBrush(veilRect,
                       Color.FromArgb(vTop, Ink), Color.FromArgb(vBottom, Ink), 90f))
                g.FillRectangle(veil, c.ClientRectangle);
        }

        public const int GlassAlpha = 150;

        public static void FillGlass(Graphics g, RectangleF r, float radius, Color tint, Color edge,
                                     int alpha = GlassAlpha, float edgeWidth = 1.2f)
        {
            using (var path = RoundedRect(r, radius))
            {
                using var body = new LinearGradientBrush(
                    new RectangleF(r.X, r.Y - 1, Math.Max(1f, r.Width), Math.Max(1f, r.Height + 2)),
                    Color.FromArgb(Math.Min(255, alpha + 18), tint),
                    Color.FromArgb(Math.Max(0, alpha - 22), tint), 90f);
                g.FillPath(body, path);
            }

            using (var hl = new GraphicsPath())
            {
                var inner = new RectangleF(r.X + 1f, r.Y + 1f, r.Width - 2f, r.Height - 2f);
                float d = Math.Min(radius, Math.Min(inner.Width, inner.Height) / 2f) * 2f;
                hl.AddArc(inner.X, inner.Y, d, d, 180, 90);
                hl.AddArc(inner.Right - d, inner.Y, d, d, 270, 90);
                using var pen = new Pen(Color.FromArgb(54, 255, 255, 255), 1.2f);
                g.DrawPath(pen, hl);
            }

            DrawRounded(g, r, radius, edge, edgeWidth);
        }

        private static Bitmap? frostBuffer;

        private static Bitmap RentFrostBuffer(int w, int h)
        {
            if (frostBuffer == null || frostBuffer.Width < w || frostBuffer.Height < h)
            {
                frostBuffer?.Dispose();
                frostBuffer = new Bitmap(Math.Max(w, 64), Math.Max(h, 64));
            }
            return frostBuffer;
        }

        public static void DrawSoftShadow(Graphics g, RectangleF r, float radius, float spread = 5f, int alpha = 46)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int steps = Math.Max(1, (int)spread);
            for (int i = steps; i >= 1; i--)
            {
                float t = i / (float)steps;
                var rr = new RectangleF(r.X - i, r.Y - i + 1.5f, r.Width + i * 2, r.Height + i * 2);
                using var pen = new Pen(Color.FromArgb((int)(alpha * (1f - t) * (1f - t) + 3), 0, 0, 0), 2f);
                using var path = RoundedRect(rr, radius + i);
                g.DrawPath(pen, path);
            }
            g.SmoothingMode = old;
        }

        public static Icon? LoadAppIcon()
        {
            try
            {
                using var s = typeof(Theme).Assembly.GetManifestResourceStream("KlangHub.KlangHub.ico");
                return s != null ? new Icon(s) : null;
            }
            catch { return null; }
        }

        public static Icon? LoadTrayIcon()
        {
            var icon = LoadAppIcon();
            if (icon == null) return null;
            try { return new Icon(icon, SystemInformation.SmallIconSize); }
            catch { return icon; }
        }

        private static bool HasFamily(string name)
        {
            try { using var f = new Font(name, 9f); return string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        public static Color Blend(Color a, Color b, float t)
        {
            t = Math.Clamp(t, 0f, 1f);
            return Color.FromArgb(
                a.A + (int)((b.A - a.A) * t),
                a.R + (int)((b.R - a.R) * t),
                a.G + (int)((b.G - a.G) * t),
                a.B + (int)((b.B - a.B) * t));
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            radius = Math.Min(radius, Math.Min(r.Width, r.Height) / 2f);
            float d = radius * 2f;
            var p = new GraphicsPath();
            if (radius <= 0f) { p.AddRectangle(r); p.CloseFigure(); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRounded(Graphics g, RectangleF r, float radius, Color c)
        {
            using var p = RoundedRect(r, radius);
            using var b = new SolidBrush(c);
            g.FillPath(b, p);
        }

        public static void DrawRounded(Graphics g, RectangleF r, float radius, Color c, float width = 1f)
        {
            using var p = RoundedRect(r, radius);
            using var pen = new Pen(c, width);
            g.DrawPath(pen, p);
        }

        public static void DrawGlow(Graphics g, RectangleF r, float radius, Color color, float spread = 16f, float maxAlpha = 0.34f)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var outer = RectangleF.Inflate(r, spread, spread);
            using var path = RoundedRect(outer, radius + spread);
            using var pgb = new PathGradientBrush(path)
            {
                CenterColor = Color.FromArgb((int)(Math.Clamp(maxAlpha, 0f, 1f) * 255), color),
                SurroundColors = new[] { Color.FromArgb(0, color) },
                FocusScales = new PointF(r.Width / outer.Width, r.Height / outer.Height),
            };
            g.FillPath(pgb, path);
            g.SmoothingMode = old;
        }

        public static void DrawFocusRing(Graphics g, RectangleF r, float radius)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rr = RectangleF.Inflate(r, -1.5f, -1.5f);
            using var p = RoundedRect(rr, Math.Max(1f, radius - 1.5f));
            using var pen = new Pen(Amber, 2f);
            g.DrawPath(pen, p);
            g.SmoothingMode = old;
        }

        public static void DrawAmberSlider(Graphics g, RectangleF track, float level, float thumb = 12f)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            level = Math.Clamp(level, 0f, 1f);
            float ty = track.Y + track.Height / 2f;
            var rTrack = new RectangleF(track.X, ty - 2.5f, track.Width, 5f);
            FillRounded(g, rTrack, 2.5f, Ink2);
            DrawRounded(g, rTrack, 2.5f, Line, 1f);
            float fillW = track.Width * level;
            if (fillW > 1f)
            {
                var rFill = new RectangleF(track.X, ty - 2.5f, fillW, 5f);
                using var p = RoundedRect(rFill, 2.5f);
                using var br = new LinearGradientBrush(new RectangleF(track.X, ty - 3f, Math.Max(1f, track.Width), 6f), AmberDim, Amber, 0f);
                g.FillPath(br, p);
            }
            float cx = track.X + fillW;
            var thumbRect = new RectangleF(cx - thumb / 2f, ty - thumb / 2f, thumb, thumb);
            using (var b = new SolidBrush(Ivory)) g.FillEllipse(b, thumbRect);
            using (var pen = new Pen(Color.FromArgb(80, Amber), 3f)) g.DrawEllipse(pen, thumbRect);
            g.SmoothingMode = old;
        }

        public static void DrawBrandMark(Graphics g, float cx, float cy, float scale = 1f)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float r1 = 15f * scale, r2 = 9f * scale, r3 = 4f * scale, glow = 10f * scale;
            using (var gp = new GraphicsPath())
            {
                gp.AddEllipse(cx - glow, cy - glow, glow * 2, glow * 2);
                using var pb = new PathGradientBrush(gp)
                {
                    CenterColor = Color.FromArgb(90, Amber),
                    SurroundColors = new[] { Color.FromArgb(0, Amber) },
                };
                g.FillPath(pb, gp);
            }
            using (var p = new Pen(Color.FromArgb(70, Amber), 1.4f * scale)) g.DrawEllipse(p, cx - r1, cy - r1, r1 * 2, r1 * 2);
            using (var p = new Pen(Color.FromArgb(210, Amber), 1.4f * scale)) g.DrawEllipse(p, cx - r2, cy - r2, r2 * 2, r2 * 2);
            using (var b = new SolidBrush(Amber)) g.FillEllipse(b, cx - r3, cy - r3, r3 * 2, r3 * 2);
            g.SmoothingMode = old;
        }

        public static void DrawSpeakerGlyph(Graphics g, RectangleF r, Color c, bool muted = false)
        {
            var old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using var pen = new Pen(c, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            float x = r.X, y = r.Y, w = r.Width, h = r.Height;
            var body = new[]
            {
                new PointF(x + w * 0.05f, y + h * 0.38f), new PointF(x + w * 0.26f, y + h * 0.38f),
                new PointF(x + w * 0.48f, y + h * 0.18f), new PointF(x + w * 0.48f, y + h * 0.82f),
                new PointF(x + w * 0.26f, y + h * 0.62f), new PointF(x + w * 0.05f, y + h * 0.62f),
            };
            g.DrawPolygon(pen, body);
            if (muted)
            {
                g.DrawLine(pen, x + w * 0.62f, y + h * 0.34f, x + w * 0.92f, y + h * 0.66f);
                g.DrawLine(pen, x + w * 0.92f, y + h * 0.34f, x + w * 0.62f, y + h * 0.66f);
            }
            else
            {
                g.DrawArc(pen, x + w * 0.5f, y + h * 0.28f, w * 0.46f, h * 0.44f, -55, 110);
            }
            g.SmoothingMode = old;
        }

        public static float DrawTrackedLabel(Graphics g, string text, Font font, Color color, float x, float y, float tracking = 2f)
        {
            var oldHint = g.TextRenderingHint;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using var b = new SolidBrush(color);
            using var sf = new StringFormat(StringFormat.GenericTypographic);
            float cx = x;
            foreach (char ch in text)
            {
                string s = ch.ToString();
                g.DrawString(s, font, b, cx, y, sf);
                cx += g.MeasureString(s, font, PointF.Empty, sf).Width + tracking;
            }
            g.TextRenderingHint = oldHint;
            return cx - tracking - x;
        }

        public static float MeasureTrackedLabel(Graphics g, string text, Font font, float tracking = 2f)
        {
            using var sf = new StringFormat(StringFormat.GenericTypographic);
            float w = 0f;
            foreach (char ch in text)
                w += g.MeasureString(ch.ToString(), font, PointF.Empty, sf).Width + tracking;
            return Math.Max(0f, w - tracking);
        }
    }
}
