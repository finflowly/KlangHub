using System.Drawing;
using System.Windows.Forms;
using KlangHub.Classes;

namespace KlangHub.Look
{
    public static class DarkMenu
    {
        public static ContextMenuStrip Create()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new Renderer(),
                BackColor = Theme.Raised,
                ForeColor = Theme.Ivory,
                Font = Theme.Body,
                Padding = new Padding(4, 6, 4, 6),
                ShowCheckMargin = false,
                ShowImageMargin = true,
            };
            menu.HandleCreated += (s, e) => DwmChrome.RoundCorners(menu.Handle, Theme.LineHi);
            menu.ItemAdded += (s, e) =>
            {
                if (e.Item != null) e.Item.Padding = new Padding(0, 5, 0, 5);
            };
            return menu;
        }

        private sealed class Renderer : ToolStripProfessionalRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) => e.Graphics.Clear(Theme.Raised);

            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Selected) return;
                Ui.Smooth(e.Graphics);
                Theme.FillRounded(e.Graphics, new RectangleF(2, 1, e.Item.Width - 4, e.Item.Height - 2), 8f, Theme.LineHi);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                Ui.Smooth(e.Graphics);
                var r = e.ImageRectangle;
                using var amber = new SolidBrush(Theme.Amber);
                e.Graphics.FillEllipse(amber, r.X + r.Width / 2f - 4f, r.Y + r.Height / 2f - 4f, 8f, 8f);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = Theme.Ivory;
                base.OnRenderItemText(e);
            }
        }
    }
}
