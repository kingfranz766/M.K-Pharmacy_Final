using System;

namespace MK.Pharmacy.Services
{
    public static class TimeZoneHelper
    {
        // Use fixed offset to avoid OS-dependency issues with TimeZone IDs
        public static DateTime GetManilaTime()
        {
            return DateTime.UtcNow.AddHours(8);
        }

        public static DateTime ConvertToManilaTime(DateTime dates)
        {
            // Ensure inputs are treated as UTC, then shift
            if (dates.Kind == DateTimeKind.Local) dates = dates.ToUniversalTime();
            return dates.AddHours(8); // Simple shift for display
        }
    }
}
