using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ochrebound.Core.Settings;
using Ochrebound.Core.Story;
using Ochrebound.Core.World;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The quarter's night, house by house (10 Dec 2026), engine-free: the promises the street makes to someone who stays
    /// out late. The street is never all dark; the lamps go out one at a time, never two together; nobody is in bed when
    /// the night falls, on any day of the year; the bakers' lamp is lit again before every dawn; the people the siblings
    /// helped are up later, by a better lamp; the night the player brings on plays its whole arc in a few minutes and then
    /// holds; and someone glimpsed through the glass only ever walks in and out of the light, never appears inside it.
    /// </summary>
    public class TownNightTests
    {
        static int M(int h, int m) => TownNight.At(h, m);
        static readonly string[] Learned = TownNight.All.Where(h => h.Learned != null).Select(h => h.Learned).ToArray();

        /// <summary>Every combination of better lamps the town can have (none, some, all).</summary>
        static IEnumerable<HashSet<string>> Learnings()
        {
            for (int mask = 0; mask < 1 << Learned.Length; mask++)
            {
                var s = new HashSet<string>();
                for (int i = 0; i < Learned.Length; i++) if ((mask & (1 << i)) != 0) s.Add(Learned[i]);
                yield return s;
            }
        }

        static int LitAt(int minute, HashSet<string> learned) =>
            TownNight.All.Count(h => TownNight.Lit(h, minute, h.Learned != null && learned.Contains(h.Learned)));

        [Test]
        public void EveryHouseholdIsOneWindowWithHoursThatMakeSense()
        {
            var windows = new HashSet<string>();
            foreach (var h in TownNight.All)
            {
                Assert.IsTrue(windows.Add(h.Window), $"{h.Window} has one household");
                Assert.IsNotEmpty(h.Who, $"{h.Window}: someone lives there");
                if (h.Up != TownNight.Never && h.Bed != TownNight.Never)
                    Assert.Less(TownNight.Evening(h.Up), TownNight.Evening(h.Bed), $"{h.Who}: lit before put out");
                if (h.Rise != TownNight.Never)
                    Assert.Greater(TownNight.Evening(h.Rise), TownNight.Evening(h.Bed), $"{h.Who}: up again after going to bed");
                if (h.Learned == null) { Assert.IsNull(h.Lamp, $"{h.Who}: no better lamp to speak of"); continue; }
                Assert.That(h.Learned == StoryBeats.Ch2Built || h.Learned == StoryBeats.Ch3Built || h.Learned == StoryBeats.Ch4Built,
                            $"{h.Who}: the better lamp comes with something the town built ({h.Learned})");
                Assert.Greater(TownNight.Evening(h.LateBed), TownNight.Evening(h.Bed), $"{h.Who}: up later by the better lamp");
                Assert.IsNotEmpty(h.Lamp, $"{h.Who}: the better lamp is said once");
                Assert.IsFalse(h.Lamp.Contains("—"), "no long dashes in the street's words");
            }
            Assert.AreEqual(19, TownNight.All.Length, "every lit window but the banked oven has a household");
            Assert.AreEqual(3, Learned.Length, "Hesper, Orrin and Saba: the three who built what they learned");
            Assert.AreEqual(3, Learned.Distinct().Count(), "one better lamp for each");
        }

        [Test]
        public void TheStreetIsNeverAllDark()
        {
            foreach (var learned in Learnings())
                for (int m = M(16, 0); m != M(7, 31); m = (m + 1) % 1440)
                    Assert.GreaterOrEqual(LitAt(m, learned), 2, $"at {m / 60:00}:{m % 60:00} at least two windows are lit");
            Assert.IsTrue(TownNight.All.Any(h => h.Bed == TownNight.Never), "one lamp is always left burning");
        }

        [Test]
        public void TheLampsGoOutOneAtATime()
        {
            foreach (var learned in Learnings())
            {
                var changes = new List<(int at, string who)>();
                foreach (var h in TownNight.All)
                {
                    int bed = h.BedTonight(h.Learned != null && learned.Contains(h.Learned));
                    if (bed != TownNight.Never) changes.Add((TownNight.Evening(bed), h.Who + " to bed"));
                    if (h.Rise != TownNight.Never) changes.Add((TownNight.Evening(h.Rise), h.Who + " up"));
                }
                changes.Sort((a, b) => a.at.CompareTo(b.at));
                for (int i = 1; i < changes.Count; i++)
                    Assert.GreaterOrEqual(changes[i].at - changes[i - 1].at, 10,
                                          $"{changes[i - 1].who} and {changes[i].who} are ten minutes apart at least, so each is seen on its own");
            }
        }

        [Test]
        public void ThePottersCloseTheShopAndGoUpstairs()
        {
            var shop = TownNight.For("potter's shutters");
            var upstairs = TownNight.For("potter's upper window");
            Assert.IsNotNull(shop); Assert.IsNotNull(upstairs);
            int gap = TownNight.Evening(upstairs.Up) - TownNight.Evening(shop.Bed);
            Assert.That(gap, Is.InRange(1, 5), "the upstairs lamp is lit a moment after the shop goes dark");
            Assert.IsFalse(TownNight.Lit(upstairs, TownNight.Dusk, false), "nobody upstairs yet at dusk");
            Assert.IsTrue(TownNight.Lit(upstairs, M(22, 30), false));
        }

        [Test]
        public void NobodyIsInBedWhenTheNightFallsOnAnyDayOfTheYear()
        {
            for (int day = 1; day <= 366; day++)
            {
                int m = M(15, 0);
                while (HourClock.HourAt(m, day) != GameSettings.SunNight) m++;
                foreach (var h in TownNight.All)
                {
                    if (h.Up != TownNight.Never) continue;      // the potters are still in the shop
                    Assert.IsTrue(TownNight.Lit(h, m, false), $"day {day}: {h.Who} is up when the night falls at {m / 60}:{m % 60:00}");
                }
            }
        }

        [Test]
        public void TheBakersLampIsLitBeforeEveryDawn()
        {
            var bakers = TownNight.For("bakery's upper window");
            Assert.IsNotNull(bakers);
            foreach (var h in TownNight.All)
            {
                if (h == bakers) continue;
                if (h.Bed != TownNight.Never) Assert.LessOrEqual(TownNight.Evening(bakers.Bed), TownNight.Evening(h.Bed), $"the bakers are in bed before {h.Who}");
                if (h.Rise != TownNight.Never) Assert.Less(TownNight.Evening(bakers.Rise), TownNight.Evening(h.Rise), $"and up before {h.Who}");
            }
            for (int day = 1; day <= 366; day++)
                Assert.AreEqual(GameSettings.SunNight, HourClock.HourAt(bakers.Rise + 5, day), $"day {day}: their lamp is lit while it is still night");
        }

        [Test]
        public void TheOnesWhoLearnedAreUpLaterByABetterLamp()
        {
            foreach (var h in TownNight.All.Where(x => x.Learned != null))
            {
                int justAfter = (h.Bed + 5) % 1440;
                Assert.IsFalse(TownNight.Lit(h, justAfter, false), $"{h.Who}: in bed by then with the old lamp");
                Assert.IsTrue(TownNight.Lit(h, justAfter, true), $"{h.Who}: still up with the better one");
                Assert.IsFalse(TownNight.Lit(h, (h.LateBed + 5) % 1440, true), $"{h.Who}: but not all night");
                // late enough to be among the last lit, but never the last lamp in the street
                int lateE = TownNight.Evening(h.LateBed);
                Assert.Greater(lateE, TownNight.Evening(M(0, 15)), $"{h.Who} is up past midnight");
                Assert.IsTrue(TownNight.All.Any(o => o.Bed == TownNight.Never || TownNight.Evening(o.Bed) > lateE), "someone is up later still");
            }
        }

        [Test]
        public void ThePlayersNightPlaysItsWholeArcAndHolds()
        {
            Assert.AreEqual(TownNight.Nightfall, TownNight.NightMinute(0));
            Assert.AreEqual(TownNight.Nightfall, TownNight.NightMinute(-5), "never before the nightfall");
            int lit0 = LitAt(TownNight.NightMinute(0), new HashSet<string>());
            Assert.GreaterOrEqual(lit0, TownNight.All.Length - 1, "every lamp lit when the night falls (the potters still downstairs)");
            // the first lamp goes out after half a minute of the night, not at once
            double first = double.MaxValue;
            for (double s = 0; s < 1200; s += 0.5)
                if (LitAt(TownNight.NightMinute(s), new HashSet<string>()) < lit0) { first = s; break; }
            Assert.That(first, Is.InRange(30.0, 60.0), "the street is seen lit before anyone goes to bed");
            // the bakers are up inside ten minutes
            var bakers = TownNight.For("bakery's upper window");
            double up = -1;
            for (double s = 60; s < 1200; s += 0.5)
                if (TownNight.Lit(bakers, TownNight.NightMinute(s), false)) { up = s; break; }
            Assert.That(up, Is.InRange(300.0, 600.0), "the bakers' lamp within ten minutes of the night");
            // it only runs forward, then holds in the small hours
            int prev = TownNight.Evening(TownNight.NightMinute(0));
            for (double s = 0; s < 3600; s += 1)
            {
                int e = TownNight.Evening(TownNight.NightMinute(s));
                Assert.GreaterOrEqual(e, prev, "the town's night only runs forward"); prev = e;
            }
            Assert.AreEqual(TownNight.SmallHours, TownNight.NightMinute(3600), "and holds");
            Assert.AreEqual(GameSettings.SunNight, HourClock.HourAt(TownNight.SmallHours, 172), "still night where it holds, even in June");
        }

        [Test]
        public void SomeoneAtTheWindowOnlyEverWalksInAndOutOfTheLight()
        {
            const float person = 0.72f, dt = 0.02f;
            int passes = 0, visits = 0;
            double seconds = 0;
            foreach (float openingW in new[] { 0.22f, 0.26f, 0.35f, 0.46f })
            {
                float quadHalf = openingW * 1.12f * 0.5f, edge = TownNight.Edge(quadHalf, person);
                float outside = quadHalf + TownNight.HalfBody * person;
                for (int seed = 0; seed < 12; seed++)
                {
                    var was = new TownNight.Figure();
                    float still = 0f;
                    for (double t = 0; t < 900; t += dt)
                    {
                        var f = TownNight.FigureAt(seed, t, openingW, quadHalf, person);
                        if (f.On != was.On && !(f.On && f.Since < t - dt))      // one already in the room when the watch began is never shown
                        {
                            float x = f.On ? f.X : was.X;
                            Assert.GreaterOrEqual(Math.Abs(x), outside - TownNight.Speed * person * dt * 1.01f,
                                                  $"window {seed} ({openingW} m) at {t:0.00} s: the figure {(f.On ? "enters" : "leaves")} wholly outside the lit pane");
                            if (f.On) passes++;
                        }
                        if (f.On && f.Since >= 0)
                        {
                            Assert.LessOrEqual(f.Since, t + 1e-9, "they came in before now");
                            Assert.LessOrEqual(Math.Abs(f.X), edge + 1e-4f, "never further than where it comes in");
                            Assert.LessOrEqual(Math.Abs(f.Bob), 0.01f * person, "a step, not a bounce");
                            if (was.On && Math.Abs(f.X - was.X) < 1e-6f) still += dt;
                            else if (still > 0f)
                            {
                                if (still >= TownNight.StandMin - 0.05f)
                                {
                                    visits++;
                                    Assert.LessOrEqual(Math.Abs(was.X), 0.25f * openingW + 1e-4f, "who stops to look out stands at the glass");
                                }
                                still = 0f;
                            }
                            Assert.LessOrEqual(Math.Abs(f.X - (was.On ? was.X : f.X)), TownNight.Speed * person * dt * 1.01f, "they walk; they never jump");
                        }
                        was = f;
                    }
                    seconds += 900;
                }
            }
            double perMinute = passes / (seconds / 60.0);
            Assert.That(perMinute, Is.InRange(0.4, 1.0), "about one figure a window every minute or two: alive, never busy");
            Assert.Greater(visits, passes / 6, "some come to the window and look out");
            Assert.Less(visits, passes * 2 / 3, "most only cross the room");
        }

        [Test]
        public void SomeoneInTheWindowIsSeenFromTheChestUpWithTheirHeadInTheGlass()
        {
            foreach (float person in new[] { 0.56f, 0.72f })
                for (float h = 0.2f; h <= 1.0f; h += 0.01f)
                {
                    float y = TownNight.HeadY(h, person);
                    Assert.That(y / h, Is.InRange(0.3f, 0.75f), $"a {h:0.00} m window, a {person} m person: the head is in the glass, never cut by the lintel or sunk under the sill");
                    Assert.LessOrEqual(y + 0.072f * person, h, "the whole head is under the lintel");
                }
        }

        [Test]
        public void GoingToBedAndGettingUpAreSeenWholeAndNeverJump()
        {
            const float person = 0.72f, quadHalf = 0.2f, dt = 0.01f;
            foreach (bool calm in new[] { false, true })
            {
                Assert.AreEqual(1f, TownNight.BedLight(0f, calm), 1e-4f, "the lamp is lit at its hour to go out");
                Assert.AreEqual(0f, TownNight.BedLight(TownNight.BedTime(calm), calm), 1e-4f, "and out at the end");
                Assert.AreEqual(0f, TownNight.RiseLight(0f, calm), 1e-4f);
                Assert.AreEqual(1f, TownNight.RiseLight(TownNight.RiseTime(calm), calm), 1e-4f);
                float prev = 1f;
                for (float u = 0; u <= TownNight.BedTime(calm); u += dt)
                {
                    float l = TownNight.BedLight(u, calm);
                    Assert.LessOrEqual(l, prev + 1e-5f, "a lamp going out never flares"); prev = l;
                }
                float peak = 0f;
                for (float u = 0; u <= TownNight.RiseTime(calm); u += dt) peak = Math.Max(peak, TownNight.RiseLight(u, calm));
                Assert.LessOrEqual(peak, calm ? 1f + 1e-4f : 1.26f, calm ? "under Reduced Motion the lamp only comes up" : "the wick takes with a small flare");
            }
            foreach (bool left in new[] { true, false })
            {
                float lampX = TownNight.LampX(3, 0.35f);
                var b0 = TownNight.BedFigure(0f, false, left, lampX, quadHalf, person);
                Assert.IsTrue(b0.On);
                Assert.GreaterOrEqual(Math.Abs(b0.X), quadHalf + TownNight.HalfBody * person, "comes in from outside the pane");
                Assert.AreEqual(lampX, TownNight.BedFigure(TownNight.BedWalk + 0.1f, false, left, lampX, quadHalf, person).X, 1e-5f, "and stands at the lamp as it goes out");
                Assert.Less(TownNight.BedLight(TownNight.BedWalk + TownNight.BedHold, false), 1.0001f);
                Assert.AreEqual(1f, TownNight.BedLight(TownNight.BedWalk, false), 1e-4f, "the light holds until they are at it");
                var r0 = TownNight.RiseFigure(0f, false, left, lampX, quadHalf, person);
                Assert.AreEqual(lampX, r0.X, 1e-5f, "who lit it stands at the lamp as it takes");
                var r1 = TownNight.RiseFigure(TownNight.RiseTime(false) - 1e-3f, false, left, lampX, quadHalf, person);
                Assert.GreaterOrEqual(Math.Abs(r1.X), quadHalf + TownNight.HalfBody * person - 0.01f, "and walks wholly out of the pane");
                Assert.IsFalse(TownNight.RiseFigure(TownNight.RiseTime(false) + 0.1f, false, left, lampX, quadHalf, person).On);
                Assert.IsFalse(TownNight.BedFigure(0.5f, true, left, lampX, quadHalf, person).On, "no one walks under Reduced Motion");
                Assert.IsFalse(TownNight.RiseFigure(0.5f, true, left, lampX, quadHalf, person).On);
                float prevX = b0.X;
                for (float u = 0; u <= TownNight.BedTime(false); u += dt)
                {
                    var f = TownNight.BedFigure(u, false, left, lampX, quadHalf, person);
                    Assert.LessOrEqual(Math.Abs(f.X - prevX), TownNight.Speed * person * dt * 2.2f, "a walk, never a jump"); prevX = f.X;
                }
            }
            Assert.That(Math.Abs(TownNight.LampX(7, 0.4f)), Is.LessThanOrEqualTo(0.06f + 1e-5f), "the lamp stands near the middle of the window");
        }
    }
}
