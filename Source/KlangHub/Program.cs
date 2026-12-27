using System;
using System.Linq;
using System.Windows.Forms;
using KlangHub.Application;
using KlangHub.Streaming;
using KlangHub.Platform.Audio;
using KlangHub.Discover;
using KlangHub.Platform.Casting.Chromecast;
using KlangHub.Platform.Casting.AirPlay;
using KlangHub.Platform.Casting.Snapcast;
using KlangHub.Platform.Casting.Shared;

namespace KlangHub
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            var lang = args?.FirstOrDefault(a => a.StartsWith("--lang=", StringComparison.OrdinalIgnoreCase))?[7..];
            if (!string.IsNullOrWhiteSpace(lang) && MainForm.SupportedCultures.Contains(lang!.ToLowerInvariant()))
                Classes.StartupOptions.Culture = lang!.ToLowerInvariant();

            System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
            using var claim = Classes.SingleInstance.TryAcquire();
            if (!claim.IsOnlyInstance)
            {
                Classes.SingleInstance.AskTheRunningCopyToShowItself();
                return;
            }

            try
            {
                AppDomain currentDomain = AppDomain.CurrentDomain;
                currentDomain.UnhandledException += new System.UnhandledExceptionEventHandler(UnhandledHandler);

                var logger = new Logger();
                var devices = new Devices(logger);
                var discoverDevices = new DiscoverDevices(logger);
                var chromecastDiscovery = new ChromecastDeviceDiscovery(discoverDevices);
                chromecastDiscovery.DeviceDiscovered += (s, d) => { if (chromecastDiscovery.TryGetDevice(d.Id, out var full)) devices.OnDeviceAvailable(full); };
                var chromecastProvider = new ChromecastProvider(
                    chromecastDiscovery,
                    descriptor => devices.GetDeviceList()
                        .OfType<IPlaybackSession>()
                        .FirstOrDefault(s => s.Device.Id == descriptor.Id)!);
                var castProvider = new CompositeCastProvider(new ICastProvider[]
                {
                    chromecastProvider,
                    new SnapcastProvider(new SnapcastDiscovery(new MdnsDiscovery(logger))),
                    new AirPlayProvider(new AirPlayDiscovery(new MdnsDiscovery(logger), logger)),
                });
                castProvider.Discovery.DeviceDiscovered += (s, d) =>
                {
                    if (d.Provider != ProviderId.Chromecast)
                        logger.Log($"Discovered {d.Provider} endpoint: {d.Name} ({d.Id})");
                };
                var mainForm = new MainForm(
                        new ApplicationLogic(devices
                            , discoverDevices
                            , new Configuration()
                            , new StreamingRequestsListener()
                            , new DeviceStatusTimer()
                            , logger, castProvider)
                        , devices
                        , new LoopbackCaptureEngine(logger)
                        , logger
                        , castProvider);
                System.Windows.Forms.Application.Run(mainForm);
            }
            catch (Exception ex)
            {
                ReportAndRecord("KlangHub could not start.", ex);
            }
        }

        private static void UnhandledHandler(object sender, System.UnhandledExceptionEventArgs e)
        {
            ReportAndRecord("KlangHub has to close.", e.ExceptionObject as Exception);
        }

        private static void ReportAndRecord(string headline, Exception? ex)
        {
            var detail = ex?.ToString() ?? "No further detail.";

            var crashFile = string.Empty;
            try
            {
                var folder = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KlangHub");
                System.IO.Directory.CreateDirectory(folder);
                crashFile = System.IO.Path.Combine(folder, "startup-error.txt");
                System.IO.File.WriteAllText(crashFile,
                    $"{DateTimeOffset.Now:u}{Environment.NewLine}{headline}{Environment.NewLine}{detail}{Environment.NewLine}");
            }
            catch (Exception)
            {
            }

            try
            {
                var where = string.IsNullOrEmpty(crashFile)
                    ? string.Empty
                    : $"{Environment.NewLine}{Environment.NewLine}Written to:{Environment.NewLine}{crashFile}";

                MessageBox.Show($"{headline}{Environment.NewLine}{Environment.NewLine}{ex?.Message}{where}",
                    "KlangHub", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception)
            {
            }
        }
    }
}
