using System.Globalization;

namespace KlangHub.Classes
{
    public static class Resource
    {
        public static string Get(string id, CultureInfo? cultureInfo = null)
        {
            if (string.IsNullOrEmpty(id))
                return string.Empty;

            if (cultureInfo == null)
                cultureInfo = CultureInfo.CurrentUICulture;

            return Properties.Strings.ResourceManager.GetString(id, cultureInfo)!;
        }
    }
}
