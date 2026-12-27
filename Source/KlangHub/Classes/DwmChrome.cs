using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace KlangHub.Classes
{
    [SupportedOSPlatform("windows")]
    public static class DwmChrome
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

        private const uint SWP_NOMOVE = 0x0002, SWP_NOSIZE = 0x0001, SWP_NOZORDER = 0x0004, SWP_FRAMECHANGED = 0x0020;

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        public static void Apply(Form form, bool dark)
        {
            if (form == null || !form.IsHandleCreated) return;
            var hwnd = form.Handle;

            int useDark = dark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));

            if (dark)
            {
                int caption = ToColorRef(Theme.Ink);
                int text = ToColorRef(Theme.Ivory);
                int border = ToColorRef(Theme.Ink);
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref caption, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref text, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));
            }
            else
            {
                int auto = unchecked((int)0xFFFFFFFF);
                DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref auto, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref auto, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref auto, sizeof(int));
            }

            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_FRAMECHANGED);
        }

        public static void RoundCorners(IntPtr hwnd, Color edge)
        {
            int round = 2, border = ToColorRef(edge);
            DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));
            DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));
        }

        private static int ToColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr hwnd, string? subAppName, string? subIdList);

        public static void DisableVisualStyles(Control control)
        {
            if (control.IsHandleCreated) SetWindowTheme(control.Handle, string.Empty, string.Empty);
            else control.HandleCreated += (s, e) => SetWindowTheme(control.Handle, string.Empty, string.Empty);
        }

        public static void UseDarkScrollbars(Control control)
        {
            if (control == null) return;
            if (control.IsHandleCreated) SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
            else control.HandleCreated += (s, e) => SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
        }
    }
}
