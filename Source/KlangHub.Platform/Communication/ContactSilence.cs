using System;

namespace KlangHub.Communication
{
    internal static class ContactSilence
    {
        public static bool LongerThan(DateTime lastReceived, DateTime now, TimeSpan limit)
        {
            if (lastReceived == DateTime.MinValue)
                return false;

            return now - lastReceived > limit;
        }
    }
}
