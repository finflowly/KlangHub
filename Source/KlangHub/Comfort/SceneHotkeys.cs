using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KlangHub.Comfort
{
    public sealed class SceneHotkeys : NativeWindow, IDisposable
    {
        private const int WmHotkey = 0x0312;
        private const uint CtrlAltOnce = 0x4003;
        public const int Most = 9;

        private readonly Action<int> pressed;
        private int registered;

        public SceneHotkeys(Action<int> pressedIn)
        {
            pressed = pressedIn;
            CreateHandle(new CreateParams { Parent = new IntPtr(-3) });
        }

        public void Offer(int scenes)
        {
            var wanted = Math.Min(scenes, Most);
            for (; registered < wanted; registered++)
                RegisterHotKey(Handle, registered, CtrlAltOnce, (uint)Keys.F1 + (uint)registered);
            while (registered > wanted)
                UnregisterHotKey(Handle, --registered);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmHotkey)
                pressed((int)m.WParam);
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            Offer(0);
            DestroyHandle();
        }

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr window, int id);
    }
}
