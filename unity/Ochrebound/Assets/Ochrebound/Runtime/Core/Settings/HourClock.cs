using System;

namespace Ochrebound.Core.Settings
{
    /// <summary>"As outside" (8 Dec 2026): which of the quarter's hours matches a moment on the player's own clock, through
    /// the year. The day's length follows the season the way it does at a mid-northern latitude (about 9.5 hours of
    /// daylight at the winter solstice, 14.5 at the summer one, sunrise and sunset either side of 12:30): Early Morning from
    /// half an hour before sunrise, Golden Afternoon from two and a half hours after it, Amber Dusk from an hour and a half
    /// before sunset, the Night of the Basin from forty minutes after it. Silver Overcast is weather, not a time, so the
    /// clock never chooses it; the player still can. The page's own Options (webgl_living.html) keep the same sums.</summary>
    public static class HourClock
    {
        public const int SolarNoon = 12 * 60 + 30, HalfSwing = 150;            // minutes
        public const int MorningLead = 30, AfternoonAfter = 150, DuskLead = 90, NightAfter = 40;

        /// <summary>Daylight in minutes on a day of the year (1..366).</summary>
        public static int DayLength(int dayOfYear) => (int)Math.Round(720 + HalfSwing * Math.Cos(2 * Math.PI * (dayOfYear - 172) / 365.25));

        /// <summary>The hour for a time of day (minutes after midnight, any value: it wraps) on a day of the year.</summary>
        public static int HourAt(int minutesOfDay, int dayOfYear)
        {
            int m = ((minutesOfDay % 1440) + 1440) % 1440;
            int half = DayLength(dayOfYear) / 2, rise = SolarNoon - half, set = SolarNoon + half;
            if (m < rise - MorningLead) return GameSettings.SunNight;
            if (m < rise + AfternoonAfter) return GameSettings.SunMorning;
            if (m < set - DuskLead) return GameSettings.SunAfternoon;
            if (m < set + NightAfter) return GameSettings.SunDusk;
            return GameSettings.SunNight;
        }
    }
}
