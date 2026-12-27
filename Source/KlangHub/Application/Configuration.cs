using System;
using System.Configuration;
using KlangHub.Application.Interfaces;

namespace KlangHub.Application
{
    public class Configuration : IConfiguration
    {
        public void Load(Action<string, string, bool> configurationCallback, ILogger loggerIn)
        {
            try
            {
                string? showLagControl = ConfigurationManager.AppSettings["ShowLagControl"];
                bool.TryParse(showLagControl, out bool showLag);
                configurationCallback(ConfigurationManager.AppSettings["IpAddressesDevices"]!,
                    ConfigurationManager.AppSettings["IgnoreIpAddressesDevices"]!,
                    showLag);
            }
            catch (Exception ex)
            {
                loggerIn.Log(ex, "Configuration.Load");
            }
        }
    }
}
