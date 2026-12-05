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

        // ---- round 2 (5 Dec 2026): a night you can see, and its small lives --------------------------------------------

        [Test]
        public void TonightsMoonIsTheRealMoon()
        {
            // two eclipses fix the true phase to the minute: the sun's (new moon, 8 Apr 2024 18:21 UTC) and the moon's
            // (full moon, 18 Sep 2024 02:34 UTC); the mean month stays within about half a day (0.02 of a month)
            float AgeOff(float age, float want) { float d = Mathf.Abs(age - want); return Mathf.Min(d, 1f - d); }
            Assert.Less(AgeOff(NightOfTheBasin.MoonAgeAt(new System.DateTime(2024, 4, 8, 18, 21, 0, System.DateTimeKind.Utc)), 0f), 0.02f, "new at the solar eclipse");
            Assert.Less(AgeOff(NightOfTheBasin.MoonAgeAt(new System.DateTime(2024, 9, 18, 2, 34, 0, System.DateTimeKind.Utc)), 0.5f), 0.02f, "full at the lunar eclipse");
            Assert.Less(AgeOff(NightOfTheBasin.MoonAgeAt(new System.DateTime(2025, 3, 14, 6, 58, 0, System.DateTimeKind.Utc)), 0.5f), 0.02f, "full at the March 2025 lunar eclipse");
            var face = Path.Combine(Assets, "Ochrebound/Art/Night/moon_face.png");
            Assert.IsTrue(File.Exists(face), "the Moon's own face (tools/art/night_moon.py, NASA LRO)");
            Assert.IsTrue(File.Exists(Path.Combine(Root, "tools/art/night_moon.py")), "the face is reproducible");
            var t = new Texture2D(2, 2);
            try
            {
                Assert.IsTrue(t.LoadImage(File.ReadAllBytes(face)));
                Assert.AreEqual(512, t.width); Assert.AreEqual(512, t.height);
                Assert.Greater(t.GetPixel(256, 256).a, 0.99f, "the disk at the centre");
                Assert.Less(t.GetPixel(256 + 140, 256).a, 0.01f, "nothing past the disk's radius (128 px): the halo is the shader's");
                Assert.Less(t.GetPixel(4, 4).a, 0.01f);
            }
            finally { Object.DestroyImmediate(t); }
            Assert.IsNotNull(Shader.Find("Ochrebound/NightMoon"), "the moon is lit with its phase");
            StringAssert.Contains("Public domain", File.ReadAllText(Path.Combine(Assets, "Ochrebound/Art/Night/CREDITS.json")), "the face is credited");
        }

        [Test]
        public void TheShootingStarsKeepTheRealCalendar()
        {
            // the small hours (UTC) of each peak's own date: the table keeps a peak at 00:00 UTC of its day
            System.DateTime D(int m, int d) => new System.DateTime(2026, m, d, 3, 0, 0, System.DateTimeKind.Utc);
            Assert.AreEqual("Geminids", NightOfTheBasin.ShowerOn(D(12, 14), out float g)); Assert.Greater(g, 0.9f, "the Geminids at their peak");
            Assert.AreEqual("Perseids", NightOfTheBasin.ShowerOn(D(8, 12), out float p)); Assert.Greater(p, 0.9f);
            Assert.AreEqual("Quadrantids", NightOfTheBasin.ShowerOn(new System.DateTime(2027, 1, 3, 12, 0, 0, System.DateTimeKind.Utc), out _), "the year turns over");
            Assert.AreEqual("", NightOfTheBasin.ShowerOn(D(3, 1), out float none), "an ordinary night: the sky's own few");
            Assert.AreEqual(0f, none);
        }

        [Test]
        public void TheNightLightsTheStreetAndTheDayIsUntouched()
        {
            // the lanterns: a new flame burns exactly its day's light until the night scales it
            var go = new GameObject("flame");
            try
            {
                var f = go.AddComponent<LightFlicker>();
                Assert.AreEqual(1f, f.NightGain); Assert.AreEqual(1f, f.NightReach);
            }
            finally { Object.DestroyImmediate(go); }
            // the print: at night the lamps glow wider (a lower halation key) and stronger
            Assert.Less(Ochrebound.Game.Rendering.CinemaPrint.NightHalationFrom, Ochrebound.Game.Rendering.CinemaPrint.HalationFrom);
            Assert.Greater(Ochrebound.Game.Rendering.CinemaPrint.NightHalationStrength, Ochrebound.Game.Rendering.CinemaPrint.HalationStrength);
            // the moonlit colour keeps half the paint's colour (the first night kept 30 %: one grey street)
            var nv = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Shaders/NightVision.hlsl"));
            StringAssert.Contains("c * half3(0.88, 0.96, 1.10), 0.5)", nv);
            foreach (var f in new[] { "survey_beam.png", "eye.png" })
                Assert.IsTrue(File.Exists(Path.Combine(Assets, "Ochrebound/Art/Night", f)), f);
            Assert.IsTrue(File.Exists(Path.Combine(Root, "tools/art/night_round2.py")), "the beam and the eyes are reproducible");
        }

        [Test]
        public void TheNightsSmallLivesAreBuiltIntoTheStreet()
        {
            var scene = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Scenes/HeroFrame_OldQuarter.unity"));
            StringAssert.Contains("Night (survey lantern)", scene, "the Giant Survey Lantern");
            StringAssert.Contains("Night (creatures)", scene, "the cats and the wardens");
            Assert.AreEqual(18, Regex(scene, "m_Name: Night \\(cat eye\\)"), "nine nooks, two eyes each");
            Assert.AreEqual(2, Regex(scene, "m_Name: Night \\(warden's lantern\\)"), "two wardens on the far aqueduct");
            Assert.AreEqual(11, Regex(scene, "m_Name: Night \\(firefly\\)"), "fireflies in the greenery");
        }

        [Test]
        public void GiantsAndTheFarWorldFadeIntoTheNightSkyNotOverIt()
        {
            // round 3 (owner: the giants "should not look someone forcefully fitted in this world"): everything far takes
            // the night sky's own colour at its height (NightAir.hlsl), never one fixed haze lighter than the sky
            var sh = Path.Combine(Assets, "Ochrebound/Shaders");
            foreach (var f in new[] { "WorldLit.shader", "GiantLit.shader", "ArchView.shader" })
                StringAssert.Contains("NightAir.hlsl", File.ReadAllText(Path.Combine(sh, f)), f);
            // the King's and the Queen's night clips no longer carry their own daylight sky round the silhouette
            Assert.IsTrue(File.Exists(Path.Combine(Root, "tools/art/giant_night_edge.py")), "the edge cut is reproducible");
            var gs = Path.Combine(Assets, "StreamingAssets/giants");
            foreach (var clip in new[] { "G1_night_vigil.mp4", "G2_night_watch.mp4" })
                Assert.Less(new FileInfo(Path.Combine(gs, clip)).Length, 25L * 1024 * 1024, clip);
        }

        [Test]
        public void NoStarShinesThroughACloudAndTheNightHasItsPeople()
        {
            // round 4: the stars keep to the painted sky's clear parts (a mask baked from the sky plane's own painting)
            Assert.IsTrue(File.Exists(Path.Combine(Assets, "Ochrebound/Art/Night/star_mask.png")), "the clear-sky mask");
            var stars = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Ochrebound/Materials/Night_Stars.mat");
            Assert.IsNotNull(stars);
            Assert.IsNotNull(stars.GetTexture("_StarMask"), "the stars' material reads the mask");
            Assert.Greater(stars.GetVector("_StarMaskRect").z, 50f, "the mask spans the whole sky plane");
            // the night shift: the baker and the reader keep working; the others go home
            var nb = System.AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType("Ochrebound.EditorTools.NightBuilder")).FirstOrDefault(t => t != null);
            Assert.IsNotNull(nb, "the night builder");
            CollectionAssert.AreEquivalent(new[] { "baker", "reader" }, (string[])nb.GetField("NightShift").GetValue(null));
            // Comma by the warm kiln: her own drawings, both loops, cut from the press's stack (tools/art/comma_night.py)
            var cj = Path.Combine(Assets, "Ochrebound/Art/Night/comma/comma_night.json");
            Assert.IsTrue(File.Exists(cj), "Comma's night drawings");
            Assert.IsTrue(File.Exists(Path.Combine(Root, "tools/art/comma_night.py")), "they are reproducible");
            Assert.AreEqual(188, Directory.GetFiles(Path.Combine(Assets, "Ochrebound/Art/Night/comma/a"), "*.png").Length, "her sleep loop");
            Assert.AreEqual(188, Directory.GetFiles(Path.Combine(Assets, "Ochrebound/Art/Night/comma/b"), "*.png").Length, "her waking loop");
            StringAssert.Contains("m_Name: Night (Comma by the kiln door)", File.ReadAllText(Path.Combine(Assets, "Ochrebound/Scenes/HeroFrame_OldQuarter.unity")));
        }

        static int Regex(string s, string pattern) => System.Text.RegularExpressions.Regex.Matches(s, pattern).Count;
    }
}
