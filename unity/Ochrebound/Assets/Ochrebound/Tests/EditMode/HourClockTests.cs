using NUnit.Framework;
using Ochrebound.Core.Settings;

namespace Ochrebound.Tests
{
    /// <summary>"As outside" (8 Dec 2026): the player's clock picks the quarter's hour at fixed edges, the choice is saved and
    /// read back like every other setting, and the page's own Options (webgl_living.html) use the same edges.</summary>
    public class HourClockTests
    {
        static int M(int h, int m) => h * 60 + m;

        [Test]
        public void TheSeasonMovesTheEdges()
        {
            // 8 December: about 9.6 hours of daylight, sunrise 07:43, sunset 17:17
            int dec8 = 342;
            Assert.That(HourClock.DayLength(dec8), Is.InRange(560, 590));
            Assert.That(HourClock.HourAt(M(7, 0), dec8), Is.EqualTo(GameSettings.SunNight), "still dark at seven in December");
            Assert.That(HourClock.HourAt(M(8, 0), dec8), Is.EqualTo(GameSettings.SunMorning));
            Assert.That(HourClock.HourAt(M(12, 0), dec8), Is.EqualTo(GameSettings.SunAfternoon));
            Assert.That(HourClock.HourAt(M(16, 30), dec8), Is.EqualTo(GameSettings.SunDusk));
            Assert.That(HourClock.HourAt(M(18, 30), dec8), Is.EqualTo(GameSettings.SunNight), "dark by half past six in December");
            // 21 June: about 14.5 hours, sunrise 05:15, sunset 19:45
            int jun21 = 172;
            Assert.That(HourClock.DayLength(jun21), Is.EqualTo(870));
            Assert.That(HourClock.HourAt(M(5, 0), jun21), Is.EqualTo(GameSettings.SunMorning), "June mornings start early");
            Assert.That(HourClock.HourAt(M(18, 0), jun21), Is.EqualTo(GameSettings.SunAfternoon), "still afternoon at six in June");
            Assert.That(HourClock.HourAt(M(19, 0), jun21), Is.EqualTo(GameSettings.SunDusk));
            Assert.That(HourClock.HourAt(M(21, 0), jun21), Is.EqualTo(GameSettings.SunNight));
        }

        [Test]
        public void EveryMinuteOfEveryDayIsAnHourTheGameHasAndNeverOvercast()
        {
            for (int d = 1; d <= 366; d += 5)
                for (int m = -60; m < 1500; m += 7)
                {
                    int h = HourClock.HourAt(m, d);
                    Assert.That(System.Array.IndexOf(GameSettings.SunHours, h), Is.GreaterThanOrEqualTo(0), $"day {d} minute {m}");
                    Assert.That(h, Is.Not.EqualTo(GameSettings.SunOvercast), "weather is the player's choice, never the clock's");
                }
        }

        [Test]
        public void FollowingTheClockIsSavedAndReadBack()
        {
            var on = new GameSettings { HourFromClock = true, SunHour = GameSettings.SunNight };
            var back = GameSettings.Parse(on.Serialize());
            Assert.That(back.HourFromClock, Is.True);
            Assert.That(back.SunHour, Is.EqualTo(GameSettings.SunNight));
            Assert.That(GameSettings.Parse(new GameSettings().Serialize()).HourFromClock, Is.False, "off unless chosen");
        }

        [Test]
        public void ThePageUsesTheSameEdges()
        {
            var html = System.IO.File.ReadAllText(System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "tools", "web", "webgl_living.html"));
            StringAssert.Contains($"720 + {HourClock.HalfSwing} * Math.cos(2 * Math.PI * (day - 172) / 365.25)", html);
            StringAssert.Contains($"rise = {HourClock.SolarNoon} - half, set = {HourClock.SolarNoon} + half", html);
            StringAssert.Contains($"m < rise - {HourClock.MorningLead} ? 4 : m < rise + {HourClock.AfternoonAfter} ? 1 : m < set - {HourClock.DuskLead} ? 0 : m < set + {HourClock.NightAfter} ? 2 : 4", html);
            StringAssert.Contains("opt.hour_clock ? \"Local time\"", html);
            StringAssert.Contains("hour_clock: 0", html);
        }
    }
}
