namespace Ochrebound.Core.Settings
{
    /// <summary>"As outside" (8 Dec 2026): which of the quarter's hours matches a time on the player's own clock. Early Morning
    /// from five until nine, Golden Afternoon until four, Amber Dusk until half past seven, then the Night of the Basin until
    /// five. Silver Overcast is weather, not a time, so the clock never chooses it; the player still can.</summary>
    public static class HourClock
    {
        public const int MorningFrom = 5 * 60, AfternoonFrom = 9 * 60, DuskFrom = 16 * 60, NightFrom = 19 * 60 + 30;

        /// <summary>The hour for a time of day in minutes after midnight (any value: it wraps).</summary>
        public static int HourAt(int minutesOfDay)
        {
            int m = ((minutesOfDay % 1440) + 1440) % 1440;
            if (m < MorningFrom) return GameSettings.SunNight;
            if (m < AfternoonFrom) return GameSettings.SunMorning;
            if (m < DuskFrom) return GameSettings.SunAfternoon;
            if (m < NightFrom) return GameSettings.SunDusk;
            return GameSettings.SunNight;
        }
    }
}
