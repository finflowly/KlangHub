using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using KlangHub.Classes;
using KlangHub.Look;

namespace KlangHub.UserControls
{
    public sealed class NowPlayingStage : Panel
    {
        private const int WideFrom = 860;
        private const int ToolsWidth = 372;

        private string title = string.Empty, artist = string.Empty;
        private string headline = string.Empty, summary = string.Empty, format = string.Empty, quality = string.Empty;
        private Bitmap? cover;
        private Rectangle coverRect, textRect, waveRect;
        private bool playing;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public FlowLayoutPanel? Tools { get; private set; }

        public NowPlayingStage()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                     | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Stage;
            Tag = "backdrop";
        }

        public string Title => ShowsTrack ? title : headline;

        private bool ShowsTrack => playing && title.Length > 0;

        public void Host(FlowLayoutPanel tools)
        {
            Tools = tools;
            tools.Parent?.Controls.Remove(tools);
            tools.Dock = DockStyle.None;
            tools.AutoSize = false;
            tools.FlowDirection = FlowDirection.RightToLeft;
            tools.WrapContents = true;
            tools.BackColor = Theme.Stage;
            tools.Tag = "backdrop";
            Controls.Add(tools);
            Arrange();
        }

        public void SetTrack(string? titleIn, string? artistIn, byte[]? coverBytes)
        {
            title = titleIn?.Trim() ?? string.Empty;
            artist = artistIn?.Trim() ?? string.Empty;
            cover?.Dispose();
            cover = Shrink(coverBytes);
            Invalidate();
        }

        public void SetSummary(string headlineIn, string summaryIn, string formatIn, string qualityIn, bool playingIn)
        {
            if (headline == headlineIn && summary == summaryIn && format == formatIn && quality == qualityIn && playing == playingIn) return;
            headline = headlineIn;
            summary = summaryIn;
            format = formatIn;
            quality = qualityIn;
            playing = playingIn;
            Invalidate();
        }

        public void StepWave()
        {
            if (playing && !waveRect.IsEmpty) Invalidate(waveRect);
        }

        internal const int MaxCoverBytes = 8 * 1024 * 1024;
        internal const long MaxCoverPixels = 4096L * 4096L;

        internal static Bitmap? Shrink(byte[]? bytes)
        {
            if (bytes is not { Length: > 0 and <= MaxCoverBytes }) return null;
            try
            {
                using var stream = new MemoryStream(bytes);
                using var image = Image.FromStream(stream, false, false);
                if ((long)image.Width * image.Height > MaxCoverPixels) return null;
                const int size = 320;
                int side = Math.Min(image.Width, image.Height);
                var small = new Bitmap(size, size);
                using var g = Graphics.FromImage(small);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(image, new Rectangle(0, 0, size, size),
                            new Rectangle((image.Width - side) / 2, (image.Height - side) / 2, side, side), GraphicsUnit.Pixel);
                return small;
            }
            catch (Exception ex) when (ex is ArgumentException or System.Runtime.InteropServices.ExternalException or OutOfMemoryException)
            {
                return null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) cover?.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            Arrange();
        }

        public void Arrange()
        {
            if (Tools == null || Width <= 0) return;

            int pad = Ui.Px(this, 22), gap = Ui.Px(this, 24), art = Ui.Px(this, 120);
            bool wide = Width >= Ui.Px(this, WideFrom);
            int toolsWidth = wide ? Ui.Px(this, ToolsWidth) : Width - 2 * pad;

            foreach (Control c in Tools.Controls)
                if (c is MasterVolumeControl)
                    c.Width = toolsWidth - c.Margin.Horizontal;
            int toolsHeight = Tools.GetPreferredSize(new Size(toolsWidth, 0)).Height;

            int height = wide
                ? Math.Max(art, toolsHeight) + 2 * pad
                : art + toolsHeight + gap / 2 + 2 * pad;
            if (Height != height)
            {
                Height = height;
                return;
            }

            coverRect = new Rectangle(pad, wide ? (height - art) / 2 : pad, art, art);
            Tools.SetBounds(Width - pad - toolsWidth, wide ? (height - toolsHeight) / 2 : height - pad - toolsHeight,
                            toolsWidth, toolsHeight);

            int left = coverRect.Right + gap, right = wide ? Tools.Left - gap : Width - pad;
            int free = Math.Max(0, right - left);
            int waveWidth = free >= Ui.Px(this, 420) ? Math.Min(Ui.Px(this, 320), free - Ui.Px(this, 300)) : 0;
            textRect = new Rectangle(left, coverRect.Y, free - (waveWidth > 0 ? waveWidth + gap : 0), art);
            waveRect = waveWidth > 0
                ? new Rectangle(right - waveWidth, coverRect.Y + Ui.Px(this, 22), waveWidth, Ui.Px(this, 76))
                : Rectangle.Empty;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Ui.Scale(this);
            Ui.Smooth(g);
            g.Clear(Theme.Ink);
            Theme.FillRounded(g, new RectangleF(0, 0, Width, Height), 24 * s, Theme.Stage);

            DrawCover(g, s);
            DrawWords(g);
            if (!waveRect.IsEmpty)
                Ui.Wave(g, waveRect, playing, s);
        }

        private void DrawCover(Graphics g, float s)
        {
            using var frame = Theme.RoundedRect(coverRect, 16 * s);
            if (cover != null && ShowsTrack)
            {
                using var brush = new TextureBrush(cover) { WrapMode = WrapMode.Clamp };
                brush.TranslateTransform(coverRect.X, coverRect.Y);
                brush.ScaleTransform(coverRect.Width / (float)cover.Width, coverRect.Height / (float)cover.Height);
                g.FillPath(brush, frame);
                return;
            }

            using var night = new SolidBrush(Theme.CoverNight);
            g.FillPath(night, frame);
            float x = coverRect.X + coverRect.Width / 2f, y = coverRect.Y + coverRect.Height / 2f;
            for (int ring = 0; ring < 5; ring++)
            {
                float radius = (16 + ring * 10) * s;
                using var pen = new Pen(Color.FromArgb(230 - ring * 46, Theme.Amber), 1.3f * s);
                g.DrawEllipse(pen, x - radius, y - radius, radius * 2, radius * 2);
            }
            using var core = new SolidBrush(Theme.Amber);
            g.FillEllipse(core, x - 7 * s, y - 7 * s, 14 * s, 14 * s);
        }

        private void DrawWords(Graphics g)
        {
            var second = ShowsTrack ? artist : summary;
            var third = ShowsTrack ? $"{headline}, {format}" : format.Length > 0 ? $"{format}, {quality}" : string.Empty;
            int big = Ui.Px(this, 42), middle = Ui.Px(this, 24), small = Ui.Px(this, 26);
            int y = textRect.Y + (textRect.Height - big - middle - small) / 2;

            var font = Ui.Font(this, Face.Display, 31f);
            if (Ui.Width(Title, font) > textRect.Width)
                font = Ui.Font(this, Face.Display, 23f);
            Ui.Text(g, Title, font, Theme.Ivory, new Rectangle(textRect.X, y, textRect.Width, big));
            Ui.Text(g, second, Ui.Font(this, Face.Text, 16f), Theme.Blend(Theme.Ivory, Theme.Stage, 0.2f),
                    new Rectangle(textRect.X, y + big, textRect.Width, middle));
            Ui.Text(g, third, Ui.Font(this, Face.Text, 13f), Theme.Slate,
                    new Rectangle(textRect.X, y + big + middle, textRect.Width, small));
        }
    }
}
