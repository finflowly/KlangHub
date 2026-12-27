using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NAudio.CoreAudioApi;

namespace KlangHub.Platform.Audio
{
    public static class SoundingApps
    {
        public static bool Supported => OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348);

        public static IReadOnlyList<string> Names(ILogger logger)
        {
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var enumerator = new MMDeviceEnumerator();
                foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, NAudio.CoreAudioApi.DeviceState.Active))
                {
                    using (device)
                    {
                        var sessions = device.AudioSessionManager.Sessions;
                        for (var i = 0; i < sessions.Count; i++)
                        {
                            var id = sessions[i].GetProcessID;
                            if (sessions[i].IsSystemSoundsSession || id == 0 || id == Environment.ProcessId)
                                continue;

                            if (NameOf((int)id) is { } name)
                                names.Add(name);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Log(ex, "SoundingApps.Names");
            }

            return names.ToList();
        }

        public static int? FindRoot(string name)
        {
            var all = Process.GetProcessesByName(name);
            try
            {
                return all.Select(p => (p.Id, Started: StartOf(p))).OrderBy(p => p.Started).Select(p => (int?)p.Id).FirstOrDefault();
            }
            finally
            {
                foreach (var process in all)
                    process.Dispose();
            }
        }

        private static DateTime StartOf(Process process)
        {
            try { return process.StartTime; }
            catch (Exception) { return DateTime.MaxValue; }
        }

        private static string? NameOf(int id)
        {
            try
            {
                using var process = Process.GetProcessById(id);
                return process.ProcessName;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
