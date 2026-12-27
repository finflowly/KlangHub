using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using KlangHub.Classes;

namespace KlangHub.UserControls
{
    public sealed class DarkComboBox : ComboBox
    {
        private const int WM_PAINT = 0x000F;

        internal Rectangle DropDownButtonBounds
        {
            get
            {
                if (IsHandleCreated)
                {
                    var info = new COMBOBOXINFO { cbSize = Marshal.SizeOf<COMBOBOXINFO>() };
                    if (GetComboBoxInfo(Handle, ref info) &&
                        info.rcButton.right > info.rcButton.left &&
                        info.rcButton.bottom > info.rcButton.top)
                    {
                        return Rectangle.FromLTRB(info.rcButton.left, info.rcButton.top,
                                                  info.rcButton.right, info.rcButton.bottom);
                    }
                }

                var width = Math.Max(12, SystemInformation.VerticalScrollBarWidth);
                return new Rectangle(Math.Max(0, Width - width - 2), 2, width, Math.Max(1, Height - 4));
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int left, top, right, bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct COMBOBOXINFO
        {
            public int cbSize;
            public RECT rcItem;
            public RECT rcButton;
            public int stateButton;
            public IntPtr hwndCombo, hwndItem, hwndList;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetComboBoxInfo(IntPtr hwnd, ref COMBOBOXINFO info);

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            bool isField = (e.State & DrawItemState.ComboBoxEdit) != 0;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var bounds = isField ? ClientRectangle : e.Bounds;

            var back = isField ? Theme.Ink2 : selected ? Theme.Raised : Theme.Surface;
            using (var b = new SolidBrush(back)) e.Graphics.FillRectangle(b, bounds);
            if (selected && !isField)
                using (var accent = new SolidBrush(Theme.Amber))
                    e.Graphics.FillRectangle(accent, bounds.X, bounds.Y, 3, bounds.Height);

            string text = isField
                ? Text ?? string.Empty
                : e.Index >= 0 && e.Index < Items.Count ? GetItemText(Items[e.Index]) ?? string.Empty : string.Empty;

            if (!string.IsNullOrEmpty(text))
            {
                var r = new Rectangle(bounds.X + 11, bounds.Y, bounds.Width - (isField ? 44 : 20), bounds.Height);
                TextRenderer.DrawText(e.Graphics, text, Font, r, Theme.Ivory,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
                    | TextFormatFlags.NoPrefix);
            }

            base.OnDrawItem(e);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        public DarkComboBox()
        {
            FlatStyle = FlatStyle.Flat;
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = 24;
            BackColor = Theme.Ink2;
            ForeColor = Theme.Ivory;
            Font = Theme.Body;
        }

        public void ClipToWell()
        {
            var r = new RectangleF(2, 2, Math.Max(4, Width - 4), Math.Max(4, Height - 4));
            using var path = Theme.RoundedRect(r, Math.Max(1f, Theme.RadControl - 1f));
            Region?.Dispose();
            Region = new Region(path);
        }

        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); ClipToWell(); }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_PAINT && IsHandleCreated)
                OverdrawFrame();
        }

        private void OverdrawFrame()
        {
            using var g = Graphics.FromHwnd(Handle);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var button = DropDownButtonBounds;
            var btn = Rectangle.FromLTRB(Math.Max(0, button.Left - (DropDownStyle == ComboBoxStyle.DropDownList ? 10 : 4)), 0, Width, Height);
            using (var b = new SolidBrush(Theme.Ink2)) g.FillRectangle(b, btn);
            int cx = button.Left + button.Width / 2 - (DropDownStyle == ComboBoxStyle.DropDownList ? 6 : 0), cy = Height / 2;
            using (var pen = new Pen(Theme.Amber, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(cx - 4.5f, cy - 2.2f), new PointF(cx, cy + 2.8f), new PointF(cx + 4.5f, cy - 2.2f) });

        }
    }

    public sealed class DarkTextBox : TextBox
    {
        public DarkTextBox()
        {
            BorderStyle = BorderStyle.None;
            BackColor = Theme.Ink2;
            ForeColor = Theme.Ivory;
            Font = Theme.Body;
        }
    }
}
