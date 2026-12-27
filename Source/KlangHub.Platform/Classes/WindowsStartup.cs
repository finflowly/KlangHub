using Microsoft.Win32;

namespace KlangHub.Classes
{
    public static class WindowsStartup
    {
        public static void StartApplicationWhenWindowsStarts(bool enable, string valueName, string exePath)
        {
            RegistryKey rk = Registry.CurrentUser.OpenSubKey
                ("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run", true)!;

            rk.DeleteValue("Desktop Audio Streamer", false);

            if (enable)
                rk.SetValue(valueName, "\"" + exePath + "\"");
            else
                rk.DeleteValue(valueName, false);
        }
    }
}
