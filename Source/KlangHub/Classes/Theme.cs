using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace KlangHub.Classes
{
    public static class Theme
    {
        public static readonly Color Ink = Color.FromArgb(0x0C, 0x0E, 0x13);
        public static readonly Color Ink2 = Color.FromArgb(0x08, 0x0A, 0x0E);
        public static readonly Color Surface = Color.FromArgb(0x15, 0x19, 0x22);
        public static readonly Color Raised = Color.FromArgb(0x1E, 0x24, 0x2F);
        public static readonly Color Line = Color.FromArgb(0x26, 0x2D, 0x39);
        public static readonly Color LineHi = Color.FromArgb(0x3B, 0x45, 0x55);

        public static readonly Color Amber = Color.FromArgb(0xE8, 0xB6, 0x5A);
        public static readonly Color AmberDim = Color.FromArgb(0xB9, 0x8B, 0x3E);
        public static readonly Color Ivory = Color.FromArgb(0xF3, 0xEC, 0xDD);
        public static readonly Color Slate = Color.FromArgb(0x9A, 0xA6, 0xB4);
        public static readonly Color Slate2 = Color.FromArgb(0x7F, 0x8B, 0x9B);

        public static readonly Color Ember = Color.FromArgb(0xF0, 0x80, 0x5C);

        public static readonly Color MeterOff = Color.FromArgb(0x2F, 0x37, 0x45);
        public static readonly Color Groove = Color.FromArgb(0x2A, 0x31, 0x3D);
        public static readonly Color Playing = Color.FromArgb(0x1D, 0x1C, 0x1E);
        public static readonly Color PlayingEdge = Color.FromArgb(0x5C, 0x4B, 0x2B);
        public static readonly Color FaultEdge = Color.FromArgb(0x5A, 0x38, 0x30);
        public static readonly Color Stage = Color.FromArgb(0x22, 0x20, 0x1F);
        public static readonly Color CoverNight = Color.FromArgb(0x1C, 0x22, 0x33);
        public static readonly Color Selected = Color.FromArgb(0x3A, 0x2F, 0x1A);

        public static readonly Color OnAmber = Color.FromArgb(0x19, 0x13, 0x08);

        public const float RadCard = 20f;
        public const float RadControl = 12f;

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
        public static readonly Font Mono = new Font(HasFamily("Cascadia Mono") ? "Cascadia Mono" : "Consolas", 10f, FontStyle.Regular);
        public static readonly Font Button = new Font(TextFamily, 9.5f, FontStyle.Regular);

        public static readonly Pen PenLine = new(Line, 1f);

        public static string CurrentFormatLabel = "WAV 16-bit";

        public static string FormatPillText(KlangHub.Core.Models.SupportedStreamFormat format) => format switch
        {
            KlangHub.Core.Models.SupportedStreamFormat.Flac => "FLAC 24-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Flac_16bit => "FLAC 16-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Wav_16bit => "WAV 16-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Wav_24bit => "WAV 24-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Wav_32bit => "WAV 32-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Wav => "WAV 16-bit",
            KlangHub.Core.Models.SupportedStreamFormat.Mp3_320 => "MP3 320",
            KlangHub.Core.Models.SupportedStreamFormat.Mp3_128 => "MP3 128",
            _ => "HiFi",
        };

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
    }
}
