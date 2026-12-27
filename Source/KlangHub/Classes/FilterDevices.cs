using KlangHub.Application;

namespace KlangHub.Classes
{
    public static class FilterDevices
    {
        public static bool ShowFilterDevices(bool isGroup, FilterDevicesEnum value)
        {
            switch (value)
            {
                case FilterDevicesEnum.ShowAll:
                    return true;
                case FilterDevicesEnum.DevicesOnly:
                    return !isGroup;
                case FilterDevicesEnum.GroupsOnly:
                    return isGroup;
                default:
                    return true;
            }
        }
    }

}
