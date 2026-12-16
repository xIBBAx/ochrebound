using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Settings;
using Ochrebound.Core.World;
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
        public void NightMistAcceptsDisplacementSoWindCannotRetimeTheWholeNight()
        {
            var shader = Resources.Load<Shader>("Shaders/OchreNightRain");
            Assert.IsNotNull(shader);
            Assert.That(shader.FindPropertyIndex("_Flow"), Is.GreaterThanOrEqualTo(0),
                "the renderer needs position even when the world clock is paused on the title");
            Assert.AreEqual(-1, shader.FindPropertyIndex("_Speed"));
        }

        [Test]
        public void NightMistHoldsThroughPauseAndClampsTheFirstFrameBack()
        {
            var drift = new MistFlow();
            for (int i = 0; i < 144 * 40; i++) drift.Advance(1f / 144f, 1f);
            var x = drift.Aqueduct;
            var y = drift.Roofs;
            for (int i = 0; i < 2000; i++) drift.Advance(MistFlow.Step(1f / 60f, true), 2f);
            drift.Advance(-1f, 0f);
            Assert.AreEqual(x, drift.Aqueduct);
            Assert.AreEqual(y, drift.Roofs);
            drift.Advance(4f, 2f);
            Assert.That(drift.Aqueduct - x, Is.InRange(0.00037f, 0.00038f));
            Assert.That(drift.Roofs - y, Is.InRange(0.00064f, 0.00065f));
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void NightMistCrossesTheTileJoinAtWalkingSpeed(int hz)
        {
            var drift = new MistFlow();
            for (int i = 0; i < hz * 310; i++)
            {
                var x = drift.Aqueduct;
                var y = drift.Roofs;
                drift.Advance(1f / hz, 1f);
                float dx = Mathf.Repeat(drift.Aqueduct - x, 1f);
                float dy = Mathf.Repeat(drift.Roofs - y, 1f);
                if (Mathf.Abs(dx - 0.0085f / hz) > 2e-7f || Mathf.Abs(dy - 0.0145f / hz) > 2e-7f)
                    Assert.Fail($"mist jumped at {hz} Hz on frame {i}: {dx}, {dy}");
            }
            Assert.AreEqual(0.635f, drift.Aqueduct, 1e-6f);
            Assert.AreEqual(0.495f, drift.Roofs, 1e-6f);
        }

        [Test]
        public void FootMistIsAvailableInAPlayerBuild()
        {
            var shader = Resources.Load<Shader>("Shaders/OchreFootMist");
            Assert.IsNotNull(shader, "the paving mist needs a boot-responsive sprite pass");
            Assert.IsTrue(shader.isSupported, "the paving mist must render on the active graphics API");
        }

        [Test]
        public void EachBootLeavesItsOwnHollowAndRaisedRimOnlyAtPavingHeight()
        {
            var wake = new MistWake(257);
            wake.Plant(12f, 1.25f, 1f, 3f);
            Assert.IsFalse(wake.Active, "an awning is too high");
            wake.Plant(8f, 0.02f, 0.32f, 3f);
            wake.Plant(16f, 0f, 1f, 0f);
            for (int i = 0; i < 6; i++) wake.Project(1f / 60f, 0f, 64f);
            Assert.That(wake.Hollow[32], Is.InRange(0.55f, 0.95f), "strolling boot");
            Assert.Greater(wake.Hollow[64], wake.Hollow[32], "stronger landing");
            Assert.Greater(wake.Lip[62], 0.4f);
            Assert.Greater(wake.Lip[66], 0.4f);
            Assert.AreEqual(0f, wake.Lip[64]);
            Assert.AreEqual(0f, wake.Hollow[48]);
            Assert.AreEqual(0f, wake.Lip[48]);
            Assert.AreEqual(0f, wake.Hollow[0]);
            float x = wake.Hollow[32];
            wake.Project(0f, 0f, 64f);
            Assert.AreEqual(x, wake.Hollow[32], "paused");
            for (int i = 0; i < 130; i++) wake.Project(1f / 60f, 0f, 64f);
            Assert.IsFalse(wake.Active);
            Assert.AreEqual(0f, wake.Hollow.Max());
            Assert.AreEqual(0f, wake.Lip.Max());
        }

        [Test]
        public void TurningMirrorsTheTrailingEdgeAndRepeatedImpactsRemainBounded()
        {
            var wake = new MistWake(257);
            wake.Plant(8f, 0f, 0.32f, 3f);
            wake.Plant(16f, 0f, 0.32f, -3f);
            for (int i = 0; i < 12; i++) wake.Project(1f / 60f, 0f, 64f);
            Assert.Greater(wake.Hollow[33], wake.Hollow[31]);
            Assert.AreEqual(wake.Hollow[33], wake.Hollow[63], 1e-5f);
            for (int i = 0; i < 150; i++)
            {
                wake.Plant(i % 2 == 0 ? 0f : 64f, 0f, 1f, 3.5f);
                wake.Project(1f / 60f, 0f, 64f);
            }
            Assert.That(wake.Hollow, Is.All.InRange(0f, 1f));
            Assert.That(wake.Lip, Is.All.InRange(0f, 1f));
            wake.Clear();
            Assert.IsFalse(wake.Active);
            Assert.AreEqual(0f, wake.Hollow.Max());
            Assert.AreEqual(0f, wake.Lip.Max());
        }

        [Test]
        public void SecondStitchArrivalWaitsForItsOwnBeat()
        {
            var wake = new MistWake(257);
            wake.Plant(12f, 0f, 0.86f, 3.6f);
            wake.Plant(10f, 0f, 0.86f, 3.6f, 0.05f);
            for (int i = 0; i < 4; i++) wake.Project(0.01f, 0f, 64f);
            Assert.Greater(wake.Hollow[48], 0.4f);
            Assert.AreEqual(0f, wake.Hollow[40]);
            for (int i = 0; i < 6; i++) wake.Project(0.01f, 0f, 64f);
            Assert.Greater(wake.Hollow[40], 0.5f);
        }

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
            // Deep midnight Purkinje shift: cool moonlight never falsely triggers the warm lamp mask (0.85 * L0.b threshold)
            var nv = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Shaders/NightVision.hlsl"));
            StringAssert.Contains("L0.r - 0.85 * L0.b", nv);
            StringAssert.Contains("OchreMoonlit", nv);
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
            // Full nocturnal curfew: all ten street workers retire indoors behind lit shutters, banked ovens & empty stalls
            var nb = System.AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType("Ochrebound.EditorTools.NightBuilder")).FirstOrDefault(t => t != null);
            Assert.IsNotNull(nb, "the night builder");
            Assert.AreEqual(0, ((string[])nb.GetField("NightShift").GetValue(null)).Length, "full curfew: every daytime worker retires indoors at night");
            // Comma by the warm kiln: her own drawings, both loops, cut from the press's stack (tools/art/comma_night.py)
            var cj = Path.Combine(Assets, "Ochrebound/Art/Night/comma/comma_night.json");
            Assert.IsTrue(File.Exists(cj), "Comma's night drawings");
            Assert.IsTrue(File.Exists(Path.Combine(Root, "tools/art/comma_night.py")), "they are reproducible");
            Assert.AreEqual(188, Directory.GetFiles(Path.Combine(Assets, "Ochrebound/Art/Night/comma/a"), "*.png").Length, "her sleep loop");
            Assert.AreEqual(188, Directory.GetFiles(Path.Combine(Assets, "Ochrebound/Art/Night/comma/b"), "*.png").Length, "her waking loop");
            StringAssert.Contains("m_Name: Night (Comma by the kiln door)", File.ReadAllText(Path.Combine(Assets, "Ochrebound/Scenes/HeroFrame_OldQuarter.unity")));
        }

        [System.Serializable] class SkyCutPlateJ { public string key, plate, renderer, atlas; public int[] plate_px, atlas_px, crops, at; }
        [System.Serializable] class SkyCutJ { public SkyCutPlateJ[] plates; }

        [Test]
        public void TheDaylightSkyPaintedInTheTreesIsTakenOutOnlyAtNight()
        {
            // round 6: the gaps between the Door's fig leaves, the stair tree's, the wall lantern's iron scrollwork and the
            // vines on the wall were opaque daylight sky in the street plates: pale day-blue holes in a moonlit tree. Each
            // plate has a night copy of those boxes with the sky taken out (tools/art/night_sky_cut.py)
            var dir = Path.Combine(Assets, "Ochrebound/Art/Night/skycut");
            var jp = Path.Combine(dir, "skycut.json");
            Assert.IsTrue(File.Exists(jp), "the night paint");
            Assert.IsTrue(File.Exists(Path.Combine(Root, "tools/art/night_sky_cut.py")), "it is reproducible");
            var j = JsonUtility.FromJson<SkyCutJ>(File.ReadAllText(jp));
            CollectionAssert.AreEquivalent(new[] { "L4", "L4 (panel 2)", "L4 (panel 3)", "Fig crown (top)", "L4 (panel 4)" }, j.plates.Select(x => x.renderer).ToArray());
            var scene = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Scenes/HeroFrame_OldQuarter.unity"));
            foreach (var pj in j.plates)
            {
                var plate = Png(Path.Combine(Assets, "..", pj.plate)); var atlas = Png(Path.Combine(dir, pj.atlas));
                try
                {
                    Assert.AreEqual(pj.plate_px[0], plate.width, pj.key); Assert.AreEqual(pj.plate_px[1], plate.height, pj.key);
                    Assert.AreEqual(pj.atlas_px[0], atlas.width, pj.key); Assert.AreEqual(pj.atlas_px[1], atlas.height, pj.key);
                    // Power-of-two dimensions unlock hardware WebGL BC7 compression WITH full trilinear mipmaps
                    Assert.IsTrue((atlas.width & (atlas.width - 1)) == 0 && (atlas.height & (atlas.height - 1)) == 0,
                        $"{pj.key}: atlas {atlas.width}x{atlas.height} must be power-of-two so WebGL BC7 compresses with mipmaps");
                    int n = pj.crops.Length / 4, W = plate.width, H = plate.height, AH = atlas.height;
                    Assert.That(n, Is.InRange(1, 3), $"{pj.key}: WorldLit takes three boxes a plate");
                    var P = plate.GetPixels32(); var A = atlas.GetPixels32();
                    long changed = 0;
                    for (int k = 0; k < n; k++)
                    {
                        int x0 = pj.crops[4 * k], y0 = pj.crops[4 * k + 1], x1 = pj.crops[4 * k + 2], y1 = pj.crops[4 * k + 3];
                        int ax0 = pj.at[4 * k], ay0 = pj.at[4 * k + 1], ay1 = pj.at[4 * k + 3];
                        // the same texels as the plate's, block for block: every box sits on 32 texture pixels (or the plate's
                        // edge), its rows counted from the bottom as the texture stores them
                        Assert.IsTrue(x0 % 32 == 0 && (x1 % 32 == 0 || x1 == W) && ((H - y1) % 32 == 0 || y1 == H) && ((H - y0) % 32 == 0 || y0 == 0), $"{pj.key} box {k} aligned");
                        Assert.IsTrue(ax0 % 32 == 0 && (AH - ay1) % 32 == 0, $"{pj.key} box {k} aligned in the atlas");
                        for (int y = y0; y < y1; y++)
                            for (int x = x0; x < x1; x++)
                            {
                                var a = P[(H - 1 - y) * W + x]; var b = A[(AH - 1 - (ay0 + y - y0)) * atlas.width + ax0 + x - x0];
                                if (a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a) continue;
                                changed++;
                                Assert.LessOrEqual(b.a, a.a + 1, $"{pj.key}: the night copy never adds coverage ({x}, {y})");
                                // the box's border is never cut: the swap can never show its edge (16 px of the plate's own paint)
                                bool edge = (x - x0 < 16 && x0 > 0) || (x1 - 1 - x < 16 && x1 < W) || (y - y0 < 16 && y0 > 0) || (y1 - 1 - y < 16 && y1 < H);
                                Assert.IsFalse(edge, $"{pj.key}: a cut pixel at ({x}, {y}) is within 16 px of box {k}'s border");
                            }
                    }
                    Assert.Greater(changed, 500, $"{pj.key}: the painted sky (or the sun's glints) really taken out");
                    var guid = UnityEditor.AssetDatabase.AssetPathToGUID($"Assets/Ochrebound/Art/Night/skycut/{pj.atlas}");
                    StringAssert.Contains(guid, scene, $"{pj.key}: the Night of the Basin binds it to its plate");
                }
                finally { Object.DestroyImmediate(plate); Object.DestroyImmediate(atlas); }
            }
            // WorldLit swaps it in only by the night's weight: by day nothing reads it
            StringAssert.Contains("if (_OchreNight <= 0.0) return 0;", File.ReadAllText(Path.Combine(Assets, "Ochrebound/Shaders/WorldLit.shader")));
        }

        [Test]
        public void NightPropsRipplesGlowAndTransitionsStayCohesiveAndDayIdentical()
        {
            // 1. 3D Poly Haven street props take the same Purkinje moonlit eye as the painted plates (0 by day = identity)
            var modelShader = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Shaders/StreetModel.shader"));
            StringAssert.Contains("#include \"Assets/Ochrebound/Shaders/NightVision.hlsl\"", modelShader, "3D props include NightVision.hlsl");
            StringAssert.Contains("OchreNightVision(c, i.lightingUV)", modelShader, "3D props apply lamp-aware night vision");

            // 2. Waving cloth/awnings apply OchreNightVision in un-premultiplied display space (matching WorldLit, no linear dark shift)
            var rippleShader = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Shaders/SpriteLitRipple.shader"));
            StringAssert.Contains("if (_OchreNight > 0.0)", rippleShader, "SpriteLitRipple gates night grading for exact day identity");
            StringAssert.Contains("OchreNightVision(ToDisplay(lin), input.lightingUV)", rippleShader, "SpriteLitRipple grades in display space");

            // 3. Night/glow.png fades cleanly to zero alpha at every border pixel (zero quad edge bands under halation)
            var glow = Png(Path.Combine(Assets, "Ochrebound/Art/Night/glow.png"));
            try
            {
                var px = glow.GetPixels32();
                int w = glow.width, h = glow.height;
                for (int x = 0; x < w; x++)
                {
                    Assert.AreEqual(0, px[x].a, $"glow.png bottom border x={x} must be alpha 0");
                    Assert.AreEqual(0, px[(h - 1) * w + x].a, $"glow.png top border x={x} must be alpha 0");
                }
                for (int y = 0; y < h; y++)
                {
                    Assert.AreEqual(0, px[y * w].a, $"glow.png left border y={y} must be alpha 0");
                    Assert.AreEqual(0, px[y * w + (w - 1)].a, $"glow.png right border y={y} must be alpha 0");
                }
            }
            finally { Object.DestroyImmediate(glow); }

            // 4. Hour-switch transition guards: HomeFilm.Rearm re-arms if Curfew flipped while parked; GiantDirector drops stale PendingHelp
            var homeFilm = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Runtime/Game/World/HomeFilm.cs"));
            StringAssert.Contains("if (wantNight != NightVisit) { Arm(); return; }", homeFilm, "HomeFilm.Rearm refreshes when Day/Night flipped while parked");
            var director = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Runtime/Game/World/GiantDirector.cs"));
            StringAssert.Contains("bool stalePending = g.PendingHelp >= 0 && g.HasNight && g.IsNight(g.PendingHelp) != Curfew;", director, "GiantDirector drops stale hour PendingHelp after a laugh");

            // 5. Premultiplied sprite shaders must never leak _SrcBlend=One into NormalsRendering (which outputs straight normalRGB)
            foreach (var sh in new[] { "WorldLit.shader", "GiantLit.shader", "GrassTuft.shader", "SpriteLitWind.shader" })
            {
                var txt = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Shaders/" + sh));
                int idx = txt.IndexOf("\"NormalsRendering\"", System.StringComparison.Ordinal);
                Assert.Greater(idx, 0, sh + " has NormalsRendering pass");
                var passSlice = txt.Substring(idx, System.Math.Min(450, txt.Length - idx));
                StringAssert.Contains("Blend SrcAlpha OneMinusSrcAlpha", passSlice, sh + " NormalsRendering pass overrides premul _SrcBlend");
            }

            // 6. Luminous midnight atmosphere (R7): periwinkle-indigo valley mist, luminous moonlit cumulus clouds, arch mist & calm night
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/OchreNightRain"), "OchreNightRain valley mist shader loads from Resources");
            var archSh = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Shaders/ArchView.shader"));
            StringAssert.Contains("lerp(dayMist, nightMist, _OchreNight)", archSh, "ArchView modulates intermediate arch mist at night");
            var mtnSh = File.ReadAllText(Path.Combine(Assets, "Ochrebound/Resources/Shaders/OchreMountainAtmo.shader"));
            StringAssert.Contains("_OchreNight", mtnSh, "MountainAtmo renders luminous moonlit cumulus clouds at night");
            StringAssert.Contains("half3(0.036, 0.068, 0.168)", mtnSh, "MountainAtmo night clouds carry the R7 midnight moonlit crests in linear space (73de966a shipped this value; the old 0.118/0.188/0.395 assertion was left behind)");
            Assert.AreEqual(0f, SceneLighting.LightningPulse, "lightning pulse is strictly 0 in clear starlit midnight");
        }

        static Texture2D Png(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(t.LoadImage(File.ReadAllBytes(path)), path);
            return t;
        }

        static int Regex(string s, string pattern) => System.Text.RegularExpressions.Regex.Matches(s, pattern).Count;
    }
}
