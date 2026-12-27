using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace KlangHub.Classes
{
    public sealed class SingleInstance : IDisposable
    {
        public const string Name = @"Local\KlangHub-c0ffee42-9b1e-4f7a-8a53-3d2c6b5e10a4";

        private readonly Mutex? mutex;

        private SingleInstance(Mutex? mutexIn, bool isOnlyInstance)
        {
            mutex = mutexIn;
            IsOnlyInstance = isOnlyInstance;
        }

        public bool IsOnlyInstance { get; }

        public static SingleInstance TryAcquire() => TryAcquire(Name);

        public static SingleInstance TryAcquire(string name)
        {
            try
            {
                var mutex = new Mutex(initiallyOwned: true, name, out var createdNew);
                if (createdNew)
                    return new SingleInstance(mutex, true);

                mutex.Dispose();
                return new SingleInstance(null, false);
            }
            catch (Exception)
            {
                return new SingleInstance(null, true);
            }
        }

        public static readonly int ShowWindowMessage = RegisterWindowMessage("KlangHub.ShowExistingWindow");

        public static void AskTheRunningCopyToShowItself()
        {
            const int HWND_BROADCAST = 0xFFFF;
            PostMessage((IntPtr)HWND_BROADCAST, ShowWindowMessage, IntPtr.Zero, IntPtr.Zero);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string message);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public void Dispose()
        {
            if (mutex == null)
                return;

            try
            {
                mutex.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }

            mutex.Dispose();
        }
    }
}
