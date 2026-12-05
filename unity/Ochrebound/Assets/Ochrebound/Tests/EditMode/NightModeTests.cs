using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Settings;
using Ochrebound.Game.World;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>
    /// Night of the Basin (5 Dec 2026): the fifth hour, its data and the invariants that keep it safe. The street's live
    /// night (weights, the director's curfew, the room's night films) is covered in Play mode (NightModeLiveTests).
    /// </summary>
    public class NightModeTests
    {
        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        static string Assets => Application.dataPath;
        static string Flip => Path.Combine(Assets, "Ochrebound/Art/HeroFrame/flipbooks");
        static string Stalls => Path.Combine(Assets, "Ochrebound/Art/Night/stalls");

        [Test]
        public void NightIsTheFifthHourAndSurvivesTheClamp()
        {
            Assert.AreEqual(4, GameSettings.SunNight);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4 }, GameSettings.SunHours);
            Assert.AreEqual(GameSettings.SunNight, new GameSettings { SunHour = GameSettings.SunNight }.Clamped().SunHour);
            Assert.AreEqual(GameSettings.SunAfternoon, new GameSettings { SunHour = 5 }.Clamped().SunHour, "an hour past Night falls back to the afternoon");
            Assert.AreEqual(GameSettings.SunAfternoon, new GameSettings { SunHour = -1 }.Clamped().SunHour);
        }

        [Test]
        public void HAfterNightComesBackToTheAfternoon()
        {
            int h = GameSettings.SunAfternoon; var seen = new List<int>();
            for (int i = 0; i < GameSettings.SunHours.Length; i++) { h = (h + 1) % GameSettings.SunHours.Length; seen.Add(h); }
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 0 }, seen);
            Assert.AreEqual("Night", SceneLighting.HourName(GameSettings.SunNight));
            foreach (int k in GameSettings.SunHours) StringAssert.DoesNotContain("—", SceneLighting.HourName(k));
        }

        [Test]
        public void ByDayTheNightIsAtRest()
        {
            Assert.AreEqual(0f, SceneLighting.Night, "outside Play the night weight is 0 (the day's exact identity)");
            Assert.IsFalse(GiantDirector.Curfew);
        }

        static GiantActor Giant(params string[] keys)
        {
            var go = new GameObject("test giant");
            var g = go.AddComponent<GiantActor>();
            g.Loops = keys.Select(k => new GiantActor.Loop { Key = k, Laugh = k.StartsWith("laugh") }).ToArray();
            return g;
        }

        [Test]
        public void ANightLoopIsKnownByItsKey()
        {
            var g = Giant("help_a", "laugh_b", "night_vigil", "idle");
            try
            {
                Assert.IsFalse(g.IsNight(0)); Assert.IsFalse(g.IsNight(1)); Assert.IsTrue(g.IsNight(2)); Assert.IsFalse(g.IsNight(3));
                Assert.IsFalse(g.IsNight(-1)); Assert.IsFalse(g.IsNight(9));
                Assert.IsTrue(g.HasNight);
                Assert.IsFalse(Giant("help_a").HasNight);
            }
            finally { foreach (var a in Object.FindObjectsByType<GiantActor>(FindObjectsSortMode.None)) if (a.name == "test giant") Object.DestroyImmediate(a.gameObject); }
        }

        [Test]
        public void ByDayTheDirectorNeverPlaysANightLoop()
        {
            var g = Giant("help_a", "help_b", "laugh_c", "night_d", "help_e");
            var dgo = new GameObject("test director");
            try
            {
                var d = dgo.AddComponent<GiantDirector>();
                d.Giants = new[] { g };
                var rngF = typeof(GiantDirector).GetField("rng", BindingFlags.NonPublic | BindingFlags.Instance);
                rngF.SetValue(d, new System.Random(3));
                var next = typeof(GiantDirector).GetMethod("NextHelp", BindingFlags.NonPublic | BindingFlags.Instance);
                var got = new HashSet<int>();
                for (int i = 0; i < 30; i++) { int k = (int)next.Invoke(d, new object[] { g }); got.Add(k); g.LastHelp = k; }
                CollectionAssert.AreEquivalent(new[] { 0, 1, 4 }, got, "every day helping loop plays, never the laugh, never the night");
            }
            finally
            {
                Object.DestroyImmediate(dgo);
                foreach (var a in Object.FindObjectsByType<GiantActor>(FindObjectsSortMode.None)) if (a.name == "test giant") Object.DestroyImmediate(a.gameObject);
            }
        }

        [System.Serializable] class LoopJ { public string key, file; public bool laugh; public int frames; }
        [System.Serializable] class VideoJ { public string name; public LoopJ[] loops; }

        [Test]
        public void EveryGiantHasOneNightLoopAndItsClipIsShipped()
        {
            var names = new List<string>();
            foreach (var f in Directory.GetFiles(Flip, "giant_*_video.json", SearchOption.AllDirectories))
            {
                var j = JsonUtility.FromJson<VideoJ>(File.ReadAllText(f));
                var night = j.loops.Where(l => l.key.StartsWith("night")).ToArray();
                Assert.AreEqual(1, night.Length, $"{j.name}: one night loop");
                Assert.IsFalse(night[0].laugh, $"{j.name}: a night loop is never a laugh");
                Assert.Greater(night[0].frames, 100, $"{j.name}: the night loop has its frames");
                var clip = Path.Combine(Assets, "StreamingAssets", night[0].file);
                Assert.IsTrue(File.Exists(clip), $"{j.name}: {night[0].file} is shipped");
                Assert.Less(new FileInfo(clip).Length, 25L * 1024 * 1024, $"{night[0].file} stays under the host's 25 MiB");
                names.Add(j.name);
            }
            CollectionAssert.AreEquivalent(new[] { "the King", "the Queen", "Orom-Bael", "Ashkar-Dun" }, names);
        }

        [System.Serializable] class HomeJ { public string[] rest, night_rest; public string leave, night_leave; }

        [Test]
        public void TheRoomHasItsOwnNightFilms()
        {
            var j = JsonUtility.FromJson<HomeJ>(Resources.Load<TextAsset>("Home/home_films").text);
            Assert.GreaterOrEqual(j.night_rest.Length, 2, "at least two night room films (never the same one twice running)");
            Assert.IsFalse(string.IsNullOrEmpty(j.night_leave));
            CollectionAssert.IsEmpty(j.night_rest.Intersect(j.rest), "the night's films are its own");
            foreach (var f in j.night_rest.Append(j.night_leave))
            {
                var p = Path.Combine(Assets, "StreamingAssets", f);
                Assert.IsTrue(File.Exists(p), f);
                Assert.Less(new FileInfo(p).Length, 25L * 1024 * 1024, f);
                StringAssert.StartsWith("night_", Path.GetFileName(f), "night files are named night_ so the page fetches them last");
            }
        }

        static readonly string[] Workers = { "press", "market", "balcony", "smith", "carpenter", "baker", "scribe", "potter", "binder", "reader" };

        [Test]
        public void EveryEmptyStallHasItsBaseSizeAndItsBaseAlpha()
        {
            // the plate behind a cut-out has a hole in its shape: a night drawing with a single texel clearer than its base
            // opens it (the Arch View's daylight showed through as a pale ghost, 5 Dec 2026)
            foreach (var k in Workers)
            {
                string np = Path.Combine(Stalls, k + ".png"), bp = Path.Combine(Flip, k, "base.png");
                Assert.IsTrue(File.Exists(np), $"{k}: night drawing");
                var n = new Texture2D(2, 2); n.LoadImage(File.ReadAllBytes(np));
                var b = new Texture2D(2, 2); b.LoadImage(File.ReadAllBytes(bp));
                try
                {
                    Assert.AreEqual(b.width, n.width, $"{k}: width"); Assert.AreEqual(b.height, n.height, $"{k}: height");
                    var na = n.GetPixels32(); var ba = b.GetPixels32();
                    int worse = 0;
                    for (int i = 0; i < na.Length; i++) if (na[i].a + 1 < ba[i].a) worse++;
                    Assert.AreEqual(0, worse, $"{k}: texels clearer than the base");
                }
                finally { Object.DestroyImmediate(n); Object.DestroyImmediate(b); }
            }
        }

        [Test]
        public void TheNightBedIsAQuietRealRecordingAtItsOwnLevel()
        {
            var p = Path.Combine(Assets, "Ochrebound/Resources/Audio/night_bed.ogg");
            Assert.IsTrue(File.Exists(p));
            StringAssert.Contains("normalize: 0", File.ReadAllText(p + ".meta"), "never normalised: it is mastered to -30 LUFS under the score");
            Assert.IsNotNull(Resources.Load<AudioClip>("Audio/night_bed"));
            Assert.IsTrue(File.Exists(Path.Combine(Root, "tools/audio/night_bed.py")), "the bed is reproducible");
        }
    }
}
