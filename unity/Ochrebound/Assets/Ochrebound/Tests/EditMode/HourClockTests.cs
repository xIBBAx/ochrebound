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
        public void TheClockChoosesTheHourAtItsEdges()
        {
            Assert.That(HourClock.HourAt(M(0, 0)), Is.EqualTo(GameSettings.SunNight));
            Assert.That(HourClock.HourAt(M(4, 59)), Is.EqualTo(GameSettings.SunNight));
            Assert.That(HourClock.HourAt(M(5, 0)), Is.EqualTo(GameSettings.SunMorning));
            Assert.That(HourClock.HourAt(M(8, 59)), Is.EqualTo(GameSettings.SunMorning));
            Assert.That(HourClock.HourAt(M(9, 0)), Is.EqualTo(GameSettings.SunAfternoon));
            Assert.That(HourClock.HourAt(M(15, 59)), Is.EqualTo(GameSettings.SunAfternoon));
            Assert.That(HourClock.HourAt(M(16, 0)), Is.EqualTo(GameSettings.SunDusk));
            Assert.That(HourClock.HourAt(M(19, 29)), Is.EqualTo(GameSettings.SunDusk));
            Assert.That(HourClock.HourAt(M(19, 30)), Is.EqualTo(GameSettings.SunNight));
            Assert.That(HourClock.HourAt(M(23, 59)), Is.EqualTo(GameSettings.SunNight));
        }

        [Test]
        public void EveryMinuteOfTheDayIsAnHourTheGameHasAndNeverOvercast()
        {
            for (int m = -1440; m < 2 * 1440; m++)
            {
                int h = HourClock.HourAt(m);
                Assert.That(System.Array.IndexOf(GameSettings.SunHours, h), Is.GreaterThanOrEqualTo(0), $"minute {m}");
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
            StringAssert.Contains($"m < {HourClock.MorningFrom} ? 4 : m < {HourClock.AfternoonFrom} ? 1 : m < {HourClock.DuskFrom} ? 0 : m < {HourClock.NightFrom} ? 2 : 4", html);
            StringAssert.Contains("\"As Outside\"", html);
            StringAssert.Contains("hour_clock: 0", html);
        }
    }
}
