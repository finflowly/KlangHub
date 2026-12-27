using System;
using System.Timers;
using KlangHub.Application.Interfaces;

namespace KlangHub.Application
{
    public class DeviceStatusTimer : IDeviceStatusTimer
    {
        public const int Interval = 15000;
        private Action? onGetStatus;
        private Timer timer = null!;

        public void StartPollingDevice(Action onGetStatusIn)
        {
            onGetStatus = onGetStatusIn;

            timer = new Timer
            {
                Interval = Interval,
                Enabled = true
            };
            timer.Elapsed += new ElapsedEventHandler(OnGetStatus);
            timer.Start();
        }

        private void OnGetStatus(object? sender, ElapsedEventArgs e)
        {
            onGetStatus?.Invoke();
        }
    }
}
