using System;
using KlangHub.Application.Interfaces;

namespace KlangHub.Application
{
    public class Logger : ILogger
    {
        private Action<string>? logCallback;

        public void Log(string message)
        {
            logCallback?.Invoke(message);
        }

        public void Log(Exception ex, string? message = null)
        {
            logCallback?.Invoke($"ex : [{message}] {ex.Message}");
        }

        public void SetCallback(Action<string> logCallbackIn)
        {
            logCallback = logCallbackIn;
        }
    }
}
