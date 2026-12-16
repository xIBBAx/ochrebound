using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Movement;
using Ochrebound.Core.Performance;
using Ochrebound.Core.Settings;
using Ochrebound.Game;
using Ochrebound.Game.Audio;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using Ochrebound.Game.Rendering;
using Ochrebound.Game.World;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.Video;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The live game only (the Hero Frame street, HeroFrame_OldQuarter; never the dropped SunlitMargin): what a player
    /// sees and does, with the real menu over the street and simulated key events (the Input System's test fixture), at a
    /// fixed 1/60 s step. The player's save is never written; settings are restored after each test.
    /// Run: tests-run PlayMode, testClass Ochrebound.Tests.LiveStreetTests.
    /// </summary>
    public class LiveStreetTests : InputTestFixture
    {
        const string StreetPath = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";
        Keyboard kb; string savedSettings; bool hadSettings; string settingsFile; bool hadSettingsFile;

#if UNITY_EDITOR
        // The simulation advances 1/60 s per rendered frame. A developer's last Game view
        // (often 4K) otherwise changes how many frames fit before a wall-clock timeout.
        // Keep all the render-scale and quality transitions relative to the same view.
        TextViewport streetView;

        [UnitySetUp]
        public IEnumerator SetStreetViewport()
        {
            streetView = new TextViewport();
            yield return streetView.Set(1920, 1080);
        }
#endif

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>();
            // Scene reloads keep the session's place ledger. Start each test with a first visit,
            // even when another climb has just shown the parapet in this Play Mode run.
            foreach (var p in PlaceLedger.Places) { p.Seen = false; p.LeftAt = -1f; p.FarFrom = -1f; }
            GameControls.Fresh();          // a map built on this test's keyboard, carrying nothing from the test before it
            Time.captureDeltaTime = 1f / 60f;
            hadSettings = PlayerPrefs.HasKey("ochre.settings"); savedSettings = PlayerPrefs.GetString("ochre.settings", "");
            // the settings live in their own file (28 Nov 2026): a test that presses Save must leave the player's file as it was
            hadSettingsFile = System.IO.File.Exists(SettingsService.FilePath);
            settingsFile = hadSettingsFile ? System.IO.File.ReadAllText(SettingsService.FilePath) : null;
            // Isolate every street test from whatever Hour of the Quarter / accessibility toggle the developer last saved
            // locally (TearDown restores the player's exact saved file and PlayerPrefs after each test).
            SettingsService.Preview(s => { s.SunHour = GameSettings.SunAfternoon; s.ReducedMotion = false; });
            // a fresh story in memory for every test (10 Dec 2026): checking every smooth page walks Chapter 1 to the hatch,
            // which takes Comma off her stack; the next test must find her there, and nothing is ever saved
            Ochrebound.Game.Story.StoryService.Sandboxed();
        }

        public override void TearDown()
        {
            if (MenuRoot.Instance != null) Object.DestroyImmediate(MenuRoot.Instance.gameObject);
            foreach (var n in FieldLedger.Notes) n.Seen = false;
            Time.captureDeltaTime = 0f; Time.timeScale = 1f; AudioListener.pause = false;
            if (hadSettings) PlayerPrefs.SetString("ochre.settings", savedSettings); else PlayerPrefs.DeleteKey("ochre.settings");
            if (hadSettingsFile) System.IO.File.WriteAllText(SettingsService.FilePath, settingsFile);
            else if (System.IO.File.Exists(SettingsService.FilePath)) System.IO.File.Delete(SettingsService.FilePath);
            PlayerPrefs.Save(); SettingsService.Load(); SettingsService.Apply();
#if UNITY_EDITOR
            streetView?.Dispose();
            streetView = null;
#endif
            base.TearDown();
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl key)
        {
            Press(key, queueEventOnly: true); yield return null; yield return null;
            Release(key, queueEventOnly: true); yield return null;
        }

        /// <summary>The street, the children standing where asked, the camera settled on them.</summary>
        static IEnumerator Street(float ishiaX, bool scriptedTremors = false)
        {
            // Scene loads share the PlayMode clock. A random laugh can otherwise arrive at
            // the exact instant a test asks who woke Comma or whether one front settled.
            // Keep all four Giants playing. Only the first spontaneous notice is scheduled
            // after this scene's scripted observations. Feel() and the responses stay live.
            GiantDirector director = null;
            void Schedule(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != MenuRoot.StreetScene) return;
                director = Object.FindAnyObjectByType<GiantDirector>();
                if (director == null) return;
                director.FirstGap = LiveClock.Time + 60f;
                director.LiveReset();
            }
            if (scriptedTremors) SceneManager.sceneLoaded += Schedule;
            try
            {
                // The editor build profile does not enumerate the street.
#if UNITY_EDITOR
                UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(StreetPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
                SceneManager.LoadScene(MenuRoot.StreetScene);
#endif
                yield return null; yield return null;
            }
            finally
            {
                if (scriptedTremors) SceneManager.sceneLoaded -= Schedule;
            }
            if (scriptedTremors) Assert.That(director, Is.Not.Null, "the live Giant director owns spontaneous notices");
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(MenuRoot.StreetScene), "the live street, never a dropped scene");
            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(ishiaX, Ground(ishiaX, ishia)));
            kai.Teleport(new Vector2(ishiaX - 1.3f, Ground(ishiaX - 1.3f, kai)));
            yield return Frames(150);
        }

        /// <summary>The walkable top under x (the street's own colliders), so a child is set down ON the stone, never in it.</summary>
        static float Ground(float x, PlatformerController body)
        {
            var hit = Physics2D.Raycast(new Vector2(x, 9f), Vector2.down, 20f, body.WorldMask);
            Assert.That(hit.collider, Is.Not.Null, $"there is ground under x {x}");
            return hit.point.y;
        }

        static (PlatformerController ishia, PlatformerController kai) Kids()
        {
            PlatformerController i = null, k = null;
            foreach (var pc in Object.FindObjectsByType<PlatformerController>()) { if (pc.GetComponent<Companion>() == null) i = pc; else k = pc; }
            Assert.That(i, Is.Not.Null, "Ishia is in the street"); Assert.That(k, Is.Not.Null, "Kai is in the street");
            return (i, k);
        }

        static GiantActor Titan(string name)
        {
            foreach (var g in Object.FindObjectsByType<GiantActor>()) if (g.Titan && g.DisplayName.Contains(name)) return g;
            Assert.Fail($"{name} is in the street"); return null;
        }

        /// <summary>The menu exactly as the game makes it when it starts in the street (MenuRoot's own boot), then WANDER,
        /// which opens with the teaser (owner, 28 Nov 2026), skipped with Esc as a player would.</summary>
        IEnumerator MenuThenWander()
        {
            typeof(MenuRoot).GetMethod("Boot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            Assert.That(MenuRoot.Instance, Is.Not.Null, "the menu boots over the street");
            yield return Frames(30);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "the title holds the street still");
            yield return Tap(kb.enterKey);                                   // WANDER is the default word
            float wait = 0f;
            for (; wait < 12f && !MenuRoot.InFilm; wait += Time.unscaledDeltaTime) yield return null;
            Assert.That(MenuRoot.InFilm, Is.True, "WANDER opens with the teaser");
            for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime) yield return null;   // the film shows (skips count after 0.4 s)
            yield return Tap(kb.escapeKey);                                  // Esc skips it
            for (float k = 0f; k < 3f && MenuRoot.InFilm; k += Time.unscaledDeltaTime) yield return null;   // a 0.9 s veil
            Assert.That(MenuRoot.InFilm, Is.False, "Esc skips the teaser");
            // by the clock, not by frames (29 Nov 2026): the hand-over takes ~3.8 s of unscaled time (fades, the gold, the
            // camera settling); 600 frames were 4.2 s at the GUI editor's 144 Hz but under 3 s in an uncapped headless editor
            for (float k = 0f; k < 6f && MenuRoot.Blocking; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(MenuRoot.Blocking, Is.False, "WANDER leads into the street");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            yield return Frames(60);
        }

        /// <summary>Every local transform from the Giant up to (not including) its plane, as text to the last bit: if none
        /// changes and the plane sits exactly on its parallax, the Giant is exactly where it was on screen.</summary>
        static string PlaneLocal(GiantActor g)
        {
            var plane = g.GetComponentInParent<ParallaxLayer>();
            Assert.That(plane, Is.Not.Null, $"{g.DisplayName} lives on a plane");
            var sb = new System.Text.StringBuilder();
            for (var t = g.transform; t != plane.transform; t = t.parent)
                sb.Append(t.localPosition.ToString("R")).Append(t.localRotation.ToString("R")).Append(t.localScale.ToString("R")).Append('|');
            return sb.ToString();
        }

        [UnityTest]
        public IEnumerator SeismicShakesTheTownButNeverTheGiants()
        {
            yield return Street(38.6f, scriptedTremors: true);
            // the shudder is motion: Reduced Motion rightly keeps the street still, so this test sets its own precondition
            // (motion on) instead of reading whatever the editor last saved (5 Dec 2026: it failed only on a saved RM 1)
            bool rm = SettingsService.Current.ReducedMotion;
            SettingsService.Preview(s => s.ReducedMotion = false);
            var se = SeismicEmpowerment.Instance;
            Assert.That(se, Is.Not.Null, "the street feels its Giants");
            var cam = Camera.main.transform;
            var layers = Object.FindObjectsByType<ParallaxLayer>();
            var giants = Object.FindObjectsByType<GiantActor>();
            Assert.That(giants.Length, Is.EqualTo(4), "King, Queen, Orom-Bael and Ashkar-Dun");
            var giantRel = new Dictionary<GiantActor, string>();
            foreach (var g in giants) giantRel[g] = PlaneLocal(g);
            var flocks = Object.FindObjectsByType<PigeonFlock>();
            int perchedBefore = 0; foreach (var f in flocks) if (f.Perched) perchedBefore++;
            var fx = Object.FindAnyObjectByType<GroundFX>();

            int fronts = SeismicEmpowerment.Fronts;
            se.Feel(Titan("Orom-Bael"));
            float t0 = LiveClock.Time, maxStreet = 0f, maxFar = 0f; int giantMoves = 0, motesAfter = 0, leftPerch = 0;
            var endOfFrame = new WaitForEndOfFrame();
            for (int i = 0; i < 120; i++)
            {
                yield return endOfFrame;                                   // every script and the render done: what is drawn
                foreach (var l in layers)
                {
                    float fy = l.VerticalFactor < 0 ? l.Factor : l.VerticalFactor;
                    var formula = new Vector2(cam.position.x * l.Factor + l.Offset.x, cam.position.y * fy + l.Offset.y);
                    var dev = (Vector2)l.transform.position - formula;
                    if (l.TremorWeight > 0f)
                    {
                        Assert.That((dev - SeismicEmpowerment.Tremor * l.TremorWeight).magnitude, Is.LessThan(1e-4f), $"{l.name} carries exactly its share of the tremor");
                        if (l.name == "Plane L4") maxStreet = Mathf.Max(maxStreet, dev.magnitude);
                    }
                    else maxFar = Mathf.Max(maxFar, dev.magnitude);
                }
                // with its plane exactly on its parallax (maxFar), a Giant whose transforms below the plane never change keeps
                // its place on screen to the last bit
                foreach (var g in giants) if (PlaneLocal(g) != giantRel[g]) giantMoves++;
                if (LiveClock.Time - t0 > 0.6f && motesAfter == 0) foreach (Transform m in fx.transform) if (m.GetComponent<SpriteRenderer>().enabled) motesAfter++;
                if (LiveClock.Time - t0 < 0.4f) { int p = 0; foreach (var f in flocks) if (!f.Perched) p++; leftPerch = Mathf.Max(leftPerch, p); }
                Assert.That(PlayerInput2D.Blocked, Is.False, "the shockwave never takes the player's controls");
            }
            foreach (var l in layers)
            {
                bool giantPlane = l.GetComponentInChildren<GiantActor>(true) != null;
                bool far = l.name == "Plane L0" || l.name == "Plane L1" || l.name == "Plane L2";
                if (giantPlane || far) Assert.That(l.TremorWeight, Is.EqualTo(0f), $"{l.name} (sky, far town or a Giant's plane) never shakes");
            }
            Assert.That(maxFar, Is.EqualTo(0f), "the sky, the far planes and the Giants' planes sit exactly on their parallax");
            Assert.That(giantMoves, Is.EqualTo(0), "no Giant or Titan moves by a pixel (every local transform bit-identical)");
            Assert.That(maxStreet, Is.GreaterThan(0.004f), "the street itself shudders");
            Assert.That(SeismicEmpowerment.Fronts - fronts, Is.EqualTo(1), "one scripted front crossed the street");
            Assert.That(SeismicEmpowerment.Tremor, Is.EqualTo(Vector2.zero), "and settles");
            Assert.That(leftPerch, Is.GreaterThan(0), $"the pigeons lift before the town feels it ({perchedBefore} flocks perched before)");
            Assert.That(motesAfter, Is.GreaterThan(0), "dust and mortar sift off the eaves in view");
            SettingsService.Preview(s => s.ReducedMotion = rm);
        }

        [UnityTest]
        public IEnumerator EscFreezesTheWorldExactlyAndResumesFromTheSameInstant()
        {
            yield return Street(38.6f);
            yield return MenuThenWander();
            var se = SeismicEmpowerment.Instance;
            se.Feel(Titan("Orom-Bael"));
            float t0 = LiveClock.Time; float lastBefore = t0;
            while (LiveClock.Time - t0 < 0.5f) { lastBefore = LiveClock.Time; yield return null; }
            lastBefore = LiveClock.Time;
            yield return Tap(kb.escapeKey);
            for (int i = 0; i < 30 && Time.timeScale > 0f; i++) yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(0f), "Esc pauses");
            yield return null;
            float held = LiveClock.Time; var tremor = SeismicEmpowerment.Tremor;
            Assert.That(held, Is.GreaterThanOrEqualTo(lastBefore - 1e-4f), "the pause never sends the world back");
            Assert.That(held - lastBefore, Is.LessThan(0.05f), "the pause catches the world where it was");
            var fx = Object.FindAnyObjectByType<GroundFX>();
            var motes = new List<(Transform, Vector3)>(); foreach (Transform m in fx.transform) motes.Add((m, m.position));
            var videos = new List<(VideoPlayer, long)>(); foreach (var v in Object.FindObjectsByType<VideoPlayer>()) videos.Add((v, v.frame));
            for (int i = 0; i < 300; i++)                                    // five seconds of real frames
            {
                yield return null;
                Assert.That(LiveClock.Time, Is.EqualTo(held), "world time stands still");
                Assert.That(SeismicEmpowerment.Tremor, Is.EqualTo(tremor), "the tremor holds mid-shudder");
            }
            foreach (var (m, p) in motes) Assert.That(m.position, Is.EqualTo(p), "dust and mortar hang where they were");
            foreach (var (v, f) in videos) Assert.That(v.frame, Is.EqualTo(f), $"{v.name} holds its frame");
            yield return Tap(kb.escapeKey);                                  // back: resume
            for (int i = 0; i < 30 && Time.timeScale < 1f; i++) yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Esc again resumes");
            float after = LiveClock.Time;
            Assert.That(after - held, Is.InRange(0f, 0.05f), "play carries on from the same instant (< 0.05 s)");
        }

        [UnityTest]
        public IEnumerator SpaceJumpsAndWNeverJumps()
        {
            yield return Street(24f);
            var (ishia, _) = Kids();
            float y0 = ishia.Position.y; bool rose = false;
            yield return Tap(kb.wKey);
            for (int i = 0; i < 40; i++) { yield return null; rose |= ishia.Position.y > y0 + 0.02f; }
            Assert.That(rose, Is.False, "W is never a jump");
            float top = y0; bool fired = false, seen = false; float vy = 0f;
            Press(kb.spaceKey, queueEventOnly: true);
            for (int i = 0; i < 60; i++)
            {
                if (i == 30) Release(kb.spaceKey, queueEventOnly: true);     // held: the full jump (a tap is a shorter hop)
                yield return null;
                fired |= GameControls.Jump.WasPressedThisFrame(); seen |= ishia.LastInput.JumpPressed; vy = Mathf.Max(vy, ishia.Model.Velocity.Y);
                top = Mathf.Max(top, ishia.Position.y);
            }
            Assert.That(top - y0, Is.InRange(0.85f, 1.15f), $"Space held jumps about a metre (grounded {ishia.Contacts.Grounded}, blocked {PlayerInput2D.Blocked}, jump bound to {GameControls.Jump.controls.Count} control(s), keyboard {Keyboard.current?.deviceId} vs {kb.deviceId}, action fired {fired}, body saw it {seen}, max vy {vy:0.00}, scripted {ishia.Input != null && ishia.Input.Script != null}, y0 {y0:0.000}, x {ishia.Position.x:0.00})");
            for (int i = 0; i < 90 && !ishia.Contacts.Grounded; i++) yield return null;
            Assert.That(ishia.Contacts.Grounded, Is.True, "and lands");
        }

        // ------------------------------------------------------------------------------------------------ footing
        /// <summary>A block of solid stone for a test (on a layer the children collide with), removed with the scene.</summary>
        static GameObject Block(PlatformerController body, string name, Vector2 centre, Vector2 size)
        {
            int layer = 0; while (layer < 31 && ((1 << layer) & body.WorldMask.value) == 0) layer++;
            var go = new GameObject("test: " + name) { layer = layer };
            go.transform.position = centre;
            go.AddComponent<BoxCollider2D>().size = size;
            Physics2D.SyncTransforms();
            return go;
        }

        /// <summary>Found live 28 Nov 2026: a child set 0.46 m inside the road at x 24 read as grounded and could never jump.
        /// She is freed onto the road at once, her drawing eases up (no frame jumps more than a step's lift), and a held
        /// Space then gives the usual metre.</summary>
        [UnityTest]
        public IEnumerator EmbeddedInTheRoadFreesItselfSmoothlyAndJumps()
        {
            yield return Street(24f);
            var (ishia, _) = Kids();
            float road = Ground(24f, ishia);
            int before = ishia.Recoveries;
            ishia.Teleport(new Vector2(24f, road - 0.46f));
            Assert.That(ishia.Embedded(ishia.Position), Is.True, "set inside the road");
            float lastY = ishia.Visual.position.y, maxJump = 0f;
            for (int i = 0; i < 45; i++)
            {
                yield return new WaitForEndOfFrame();
                float y = ishia.Visual.position.y; maxJump = Mathf.Max(maxJump, Mathf.Abs(y - lastY)); lastY = y;
            }
            Assert.That(ishia.Recoveries, Is.GreaterThan(before), "she freed herself");
            Assert.That(ishia.LastRecovery, Does.Contain("embedded"));
            Assert.That(ishia.Embedded(ishia.Position), Is.False, "out of the stone");
            Assert.That(ishia.Position.y, Is.EqualTo(road).Within(0.03f), "standing on the road, not above or in it");
            Assert.That(ishia.Contacts.Grounded, Is.True);
            Assert.That(maxJump, Is.LessThan(0.1f), "her drawing eased up: no frame moved it more than 10 cm (no pop)");
            float y0 = ishia.Position.y, top = y0;
            Press(kb.spaceKey, queueEventOnly: true);
            for (int i = 0; i < 60; i++) { if (i == 30) Release(kb.spaceKey, queueEventOnly: true); yield return null; top = Mathf.Max(top, ishia.Position.y); }
            Assert.That(top - y0, Is.InRange(0.85f, 1.15f), "and the jump is a jump again");
        }

        /// <summary>Standing still half off a ledge's lip (the middle of her over nothing), she steps back onto the stone.</summary>
        [UnityTest]
        public IEnumerator PerchedHalfOffALipStepsBackOn()
        {
            yield return Street(30f);
            var (ishia, kai) = Kids();
            float road = Ground(30f, ishia);
            kai.Teleport(new Vector2(26f, Ground(26f, kai)));
            var ledge = Block(ishia, "ledge", new Vector2(29.5f, road + 0.25f), new Vector2(1.0f, 0.5f));   // right lip at x 30.0
            int before = ishia.Recoveries;
            ishia.Teleport(new Vector2(30.12f, road + 0.5f + 0.012f));        // her box's left part on the lip, her middle over air
            yield return Frames(70);
            Assert.That(ishia.Recoveries, Is.GreaterThan(before), "she noticed she was perched");
            Assert.That(ishia.LastRecovery, Does.Contain("perched"));
            Assert.That(ishia.Position.x, Is.LessThan(30.0f), "back on the stone (her middle over the ledge)");
            Assert.That(ishia.Position.y, Is.EqualTo(road + 0.5f).Within(0.03f), "on the ledge's top");
            Object.Destroy(ledge);
        }

        /// <summary>A seam lip lower than any step (3 cm: two pavings that do not meet) never stalls a walk.</summary>
        [UnityTest]
        public IEnumerator SeamLipNeverStallsTheWalk()
        {
            yield return Street(27f);
            var (ishia, kai) = Kids();
            float road = Ground(28.6f, ishia);
            kai.Teleport(new Vector2(24.5f, Ground(24.5f, kai)));
            var lip = Block(ishia, "seam lip", new Vector2(29.5f, road + 0.015f), new Vector2(1.6f, 0.03f));
            Press(kb.dKey, queueEventOnly: true);
            float x0 = ishia.Position.x;
            for (int i = 0; i < 150; i++) yield return null;                 // 2.5 s at the walk
            Release(kb.dKey, queueEventOnly: true);
            yield return Frames(10);
            Assert.That(ishia.Position.x, Is.GreaterThan(29.6f), $"walked over the seam (from {x0:0.00}; last recovery: {ishia.LastRecovery})");
            Object.Destroy(lip);
        }

        /// <summary>Kai, cut off behind a wall he cannot climb while she walks on, first hops, then rejoins his place
        /// behind her (owner: stranded more than 0.6 s), never inside her.</summary>
        [UnityTest]
        public IEnumerator StrandedKaiHopsThenRejoinsHer()
        {
            yield return Street(31f);
            var (ishia, kai) = Kids();
            var comp = kai.GetComponent<Companion>();
            float road = Ground(30f, kai);
            kai.Teleport(new Vector2(29.2f, Ground(29.2f, kai)));
            var wall = Block(kai, "wall", new Vector2(30.0f, road + 2.5f), new Vector2(0.3f, 5f));
            yield return Frames(20);
            int strand0 = comp.Strandings;
            Press(kb.dKey, queueEventOnly: true);
            for (int i = 0; i < 60; i++) yield return null;                  // she walks off east, he is held by the wall
            Release(kb.dKey, queueEventOnly: true);
            for (int i = 0; i < 180 && kai.Position.x < 30.2f; i++) yield return null;
            Assert.That(comp.Strandings - strand0, Is.GreaterThanOrEqualTo(2), "a hop first, then the rejoin");
            Assert.That(kai.Position.x, Is.GreaterThan(30.2f), "past the wall, at his place");
            Assert.That(Mathf.Abs(kai.Position.x - ishia.Position.x), Is.GreaterThanOrEqualTo(0.84f), "never inside her");
            Assert.That(kai.Embedded(kai.Position), Is.False);
            Object.Destroy(wall);
        }
        // ------------------------------------------------------------------------------------------------ Stage B (29 Nov)
        /// <summary>The menu's Esc, ten times in quick succession while she walks, jumps and the town shudders: every
        /// pause catches the world where it was, every resume carries on from the same instant (< 0.05 s), the frozen
        /// frame is released each time, and the music is never left muffled.</summary>
        [UnityTest]
        public IEnumerator TenRapidPausesMidWalkJumpAndShockwaveStayContinuous()
        {
            yield return Street(30f);
            yield return MenuThenWander();
            var se = SeismicEmpowerment.Instance;
            Press(kb.dKey, queueEventOnly: true);
            yield return Frames(20);
            for (int cycle = 0; cycle < 10; cycle++)
            {
                if (cycle == 3 || cycle == 4) { Press(kb.spaceKey, queueEventOnly: true); yield return Frames(6); }   // mid-jump
                if (cycle == 5) se.Feel(Titan("Orom-Bael"));                                                         // mid-shockwave
                if (cycle == 6) yield return Frames(20);
                float before = LiveClock.Time;
                yield return Tap(kb.escapeKey);
                for (int i = 0; i < 90 && Time.timeScale > 0f; i++) yield return null;
                Assert.That(Time.timeScale, Is.EqualTo(0f), $"pause {cycle + 1} took");
                float held = LiveClock.Time;
                Assert.That(held - before, Is.InRange(0f, 0.08f), $"pause {cycle + 1} catches the world where it was");
                yield return Frames(4);
                Assert.That(LiveClock.Time, Is.EqualTo(held), $"pause {cycle + 1}: world time stands still");
                Assert.That(FrozenFrames(), Is.AtMost(1), $"pause {cycle + 1}: one frozen frame, never a pile");
                if (cycle == 3 || cycle == 4) Release(kb.spaceKey, queueEventOnly: true);
                yield return Tap(kb.escapeKey);
                for (int i = 0; i < 90 && Time.timeScale < 1f; i++) yield return null;
                Assert.That(Time.timeScale, Is.EqualTo(1f), $"resume {cycle + 1} took");
                Assert.That(LiveClock.Time - held, Is.InRange(0f, 0.05f), $"resume {cycle + 1} carries on from the same instant");
                // (1 Dec 2026) the sepia sketch dissolves back into living colour over 0.22 s after the resume (MenuRoot.Resume:
                // no pop), then its frame is released: never kept, never piled up across the ten pauses
                float dissolve = 0f;
                for (; dissolve < 0.3f && FrozenFrames() > 0; dissolve += Time.unscaledDeltaTime) yield return null;
                Assert.That(FrozenFrames(), Is.EqualTo(0), $"resume {cycle + 1} released the pause's frozen frame (after its {dissolve:F2} s dissolve)");
                yield return Frames(3);
            }
            Release(kb.dKey, queueEventOnly: true);
            for (float k = 0f; k < 0.8f; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(MenuRoot.Blocking, Is.False);
            Assert.That(AudioListener.pause, Is.False, "audio is not left paused");
            if (StreetMusic.Instance != null) Assert.That(StreetMusic.Instance.MuffleAmount, Is.EqualTo(0f), "the music is not left muffled");
            var (ishia, _) = Kids();
            Assert.That(ishia.Embedded(ishia.Position), Is.False, "she is standing, not caught in the stone");
        }

        static int FrozenFrames()
        {
            int n = 0; foreach (var rt in Resources.FindObjectsOfTypeAll<RenderTexture>()) if (rt != null && rt.name == "Frozen frame") n++;
            return n;
        }

        static int CoverageTargets()
        {
            int n = 0; foreach (var rt in Resources.FindObjectsOfTypeAll<RenderTexture>()) if (rt != null && rt.name.StartsWith("Shadow coverage")) n++;
            return n;
        }

        static IEnumerator Tier(QualityPreset p)
        {
            SettingsService.Preview(s => s.Quality = (int)p);
            yield return null; yield return null;
            Assert.That(PerformanceGovernor.ActiveTier, Is.EqualTo((QualityTier)(int)p), $"{p} applied");
        }

        /// <summary>Settings by domain (4 Dec 2026, owner: "changing ONE option must never break ANY unrelated subsystem"): in
        /// the street, a volume, the interface size and the wind never re-resolve the picture; an unchanged set applies
        /// nothing; the picture never touches the sound; each change is told once, by its own domain only.</summary>
        [UnityTest]
        public IEnumerator EachSettingTouchesOnlyItsOwnDomain()
        {
            yield return Street(36f);
            yield return MenuThenWander();
            var heard = new List<Ochrebound.Core.Settings.SettingsDomain>();
            System.Action<Ochrebound.Core.Settings.SettingsDomain> listen = d => heard.Add(d);
            SettingsService.Changed += listen;
            int picture = PerformanceGovernor.SettingsApplies;
            var tier = PerformanceGovernor.ActiveTier;
            try
            {
                SettingsService.Preview(s => s.Master = 0.37f);
                yield return Frames(2);
                Assert.That(SettingsService.LastApplied, Is.EqualTo(Ochrebound.Core.Settings.SettingsDomain.Audio), "a volume is Audio");
                Assert.That(AudioListener.volume, Is.EqualTo(0.37f).Within(1e-4f), "the volume applied");
                Assert.That(PerformanceGovernor.SettingsApplies, Is.EqualTo(picture), "a volume never re-resolves the picture");
                SettingsService.Preview(s => s.UiScale = 1.15f);
                yield return Frames(2);
                Assert.That(SettingsService.LastApplied, Is.EqualTo(Ochrebound.Core.Settings.SettingsDomain.Hud));
                Assert.That(PerformanceGovernor.SettingsApplies, Is.EqualTo(picture), "the interface size never re-resolves the picture");
                SettingsService.Preview(s => s.WindMood = Ochrebound.Core.Settings.GameSettings.WindBrisk);
                yield return Frames(2);
                Assert.That(SettingsService.LastApplied, Is.EqualTo(Ochrebound.Core.Settings.SettingsDomain.World));
                Assert.That(PerformanceGovernor.SettingsApplies, Is.EqualTo(picture), "the wind never re-resolves the picture");
                SettingsService.Preview(s => s.Master = 0.37f);
                yield return Frames(2);
                Assert.That(SettingsService.LastApplied, Is.EqualTo(Ochrebound.Core.Settings.SettingsDomain.None), "nothing changed: nothing applied");
                SettingsService.Preview(s => s.Quality = tier == QualityTier.Eco ? (int)QualityPreset.Balanced : (int)QualityPreset.Eco);
                yield return Frames(2);
                Assert.That(SettingsService.LastApplied, Is.EqualTo(Ochrebound.Core.Settings.SettingsDomain.Graphics));
                Assert.That(PerformanceGovernor.SettingsApplies, Is.EqualTo(picture + 1), "the picture re-resolved once");
                Assert.That(PerformanceGovernor.ActiveTier, Is.Not.EqualTo(tier), "the tier changed");
                Assert.That(AudioListener.volume, Is.EqualTo(0.37f).Within(1e-4f), "the picture never touches the sound");
                SettingsService.Preview(s => s.ReducedMotion = !s.ReducedMotion);
                yield return Frames(2);
                Assert.That(SettingsService.LastApplied, Is.EqualTo(Ochrebound.Core.Settings.SettingsDomain.Accessibility));
                Assert.That(heard, Is.EqualTo(new[] { Ochrebound.Core.Settings.SettingsDomain.Audio, Ochrebound.Core.Settings.SettingsDomain.Hud,
                    Ochrebound.Core.Settings.SettingsDomain.World, Ochrebound.Core.Settings.SettingsDomain.Graphics, Ochrebound.Core.Settings.SettingsDomain.Accessibility }),
                    "each change told once, by its own domain");
            }
            finally
            {
                SettingsService.Changed -= listen;
                SettingsService.Revert();
            }
            yield return Frames(2);
            Assert.That(SettingsService.Dirty, Is.False, "Discard: back to the saved settings");
            Assert.That(PerformanceGovernor.ActiveTier, Is.EqualTo(tier), "and to the saved picture");
        }

        /// <summary>Eco, Painterly High, Discard and Save, round and round: each tier draws its own shadow set and nature,
        /// Eco keeps no shadow target, the targets never pile up (released on every change), Discard returns to the saved
        /// tier and Save keeps the one on screen.</summary>
        [UnityTest]
        public IEnumerator TierSwitchingDiscardAndSaveLeaveNoTargetsBehind()
        {
            yield return Street(36f);
            yield return MenuThenWander();
            Assert.That(OchreShadowSystem.Instance, Is.Not.Null, "the merged shadows joined the street");
            Assert.That(NatureFX.Instance, Is.Not.Null, "the nature joined the street");
            SettingsService.Set(s => s.Quality = (int)QualityPreset.Balanced);       // the saved tier for Discard
            yield return Frames(2);
            for (int round = 0; round < 5; round++)
            {
                yield return Tier(QualityPreset.Eco);
                yield return Frames(30);
                Assert.That(OchreShadowSystem.Active, Is.EqualTo(ShadowSet.Contact), "Eco: contact shadows only");
                Assert.That(OchreShadowSystem.HasTarget, Is.False, "Eco keeps no shadow target");
                Assert.That(CoverageTargets(), Is.EqualTo(0), "Eco: every shadow target released");
                Assert.That(NatureFX.LiveParticles, Is.EqualTo(0), "Eco: no fog, leaves, embers or chalk");
                yield return Tier(QualityPreset.PainterlyHigh);
                yield return Frames(30);
                Assert.That(OchreShadowSystem.Active, Is.EqualTo(ShadowSet.Painterly));
                Assert.That(OchreShadowSystem.HasTarget, Is.True, "Painterly High renders its coverage");
                Assert.That(CoverageTargets(), Is.InRange(1, 2), "one coverage target (+ its blur), never a pile");
                Assert.That(OchreShadowSystem.DrawnSilhouettes, Is.GreaterThan(0), "the children cast silhouettes");
                SettingsService.Revert();                                             // Discard
                yield return Frames(30);
                Assert.That(PerformanceGovernor.ActiveTier, Is.EqualTo(QualityTier.Balanced), "Discard returns to the saved tier");
                Assert.That(OchreShadowSystem.Active, Is.EqualTo(ShadowSet.Street));
                Assert.That(CoverageTargets(), Is.InRange(1, 2));
                yield return Tier(QualityPreset.LaptopCool);
                yield return Frames(10);
                Assert.That(OchreShadowSystem.Active, Is.EqualTo(ShadowSet.Heroes), "Laptop Cool: the children's silhouettes");
                SettingsService.Commit();                                             // Save
                Assert.That(SettingsService.Dirty, Is.False, "saved");
                SettingsService.Set(s => s.Quality = (int)QualityPreset.Balanced);
                yield return Frames(10);
            }
            Assert.That(CoverageTargets(), Is.InRange(1, 2), "after twenty switches: still one target (+ blur)");
        }

        /// <summary>The fog, leaves and smoke hold still in the pause, exactly (the air's particles live on scaled time).</summary>
        [UnityTest]
        public IEnumerator NatureHoldsStillInThePause()
        {
            yield return Street(13f);
            yield return MenuThenWander();
            yield return Tier(QualityPreset.PainterlyHigh);
            for (int i = 0; i < 360 && NatureFX.LiveParticles < 4; i++) yield return null;
            Assert.That(NatureFX.LiveParticles, Is.GreaterThanOrEqualTo(4), "the air is alive on Painterly High");
            var systems = new List<ParticleSystem>();
            foreach (var ps in NatureFX.Instance.GetComponentsInChildren<ParticleSystem>()) if (ps.particleCount > 0) systems.Add(ps);
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>()) if (ps.particleCount > 0 && ps.name.StartsWith("Leaves") && !systems.Contains(ps)) systems.Add(ps);
            Assert.That(systems.Count, Is.GreaterThan(0));
            yield return Tap(kb.escapeKey);
            for (int i = 0; i < 90 && Time.timeScale > 0f; i++) yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            var before = new List<Vector3[]>();
            var buf = new ParticleSystem.Particle[256];
            foreach (var ps in systems) { int n = ps.GetParticles(buf); var p = new Vector3[n]; for (int k = 0; k < n; k++) p[k] = buf[k].position; before.Add(p); }
            yield return Frames(90);
            for (int s = 0; s < systems.Count; s++)
            {
                int n = systems[s].GetParticles(buf);
                Assert.That(n, Is.EqualTo(before[s].Length), $"{systems[s].name}: none born or lost in the pause");
                for (int k = 0; k < n; k++) Assert.That(buf[k].position, Is.EqualTo(before[s][k]), $"{systems[s].name}: particle {k} holds still");
            }
            yield return Tap(kb.escapeKey);
            for (int i = 0; i < 90 && Time.timeScale < 1f; i++) yield return null;
        }

        /// <summary>W at the stair's foot climbs to the High Parapet, which names itself on arrival; S brings them down.</summary>
        [UnityTest]
        public IEnumerator WClimbsToTheHighParapetWhichNamesItself()
        {
            yield return Street(43.1f);
            yield return MenuThenWander();
            var path = DepthClimbPath.Instance;
            Assert.That(path, Is.Not.Null, "the climb to the High Parapet is in the street");
            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(path.FootX, Ground(path.FootX, ishia)));
            kai.Teleport(new Vector2(path.FootX - 1.2f, Ground(path.FootX - 1.2f, kai)));
            yield return Frames(30);
            // the walkway bridge's depth (BridgeDepth): the whole arcade, drawn from where the camera is, in the street
            var bridge = BridgeDepth.Instance;
            Assert.That(bridge, Is.Not.Null, "the bridge's depth is built in the street");
            Assert.That(bridge.Quads, Is.EqualTo(3), "the arcade end to end");
            Assert.That(bridge.Shown, Is.True, "the bridge's depth is drawn in the street");
            var eye = Shader.GetGlobalVector("_OchreBridgeEye"); var camAt = Camera.main.transform.position;
            Assert.That(eye.z, Is.GreaterThan(0f), "the march has a depth");
            Assert.That(Mathf.Abs(eye.x - camAt.x) + Mathf.Abs(eye.y - camAt.y), Is.LessThan(0.15f), $"the depth is seen from the camera (eye {eye}, camera {camAt})");
            yield return Tap(kb.wKey);
            bool named = false;
            for (int i = 0; i < 900 && !(path.Vista != null && path.Vista.OnParapet && path.Vista.Settled); i++) { yield return null; named |= PlaceLedger.Showing == "parapet"; }
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Top), "W climbed");
            Assert.That(path.Vista.OnParapet && path.Vista.Settled, Is.True, "on the High Parapet, the crane settled");
            for (int i = 0; i < 240 && !named; i++) { yield return null; named |= PlaceLedger.Showing == "parapet"; }
            Assert.That(named, Is.True, "THE HIGH PARAPET names itself on arrival");
            Assert.That(bridge.Shown, Is.False, "the bridge's depth leaves with the street on the parapet");
            yield return Frames(60);
            yield return Tap(kb.sKey);
            for (int i = 0; i < 900 && path.State != DepthClimbPath.Stage.Street; i++) yield return null;
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Street), "S brought them back down");
            Assert.That(ishia.Embedded(ishia.Position), Is.False);
            for (int i = 0; i < 300 && !(path.Vista != null && !path.Vista.OnParapet); i++) yield return null;
            yield return Frames(2);
            Assert.That(bridge.Shown, Is.True, "the bridge's depth comes back with the street");
        }

        /// <summary>(owner, 2 Dec 2026: "W should work immediately ... it gets stuck because i have to position it rightly")
        /// W works anywhere within reach of the stair's foot, pressed while she walks, not only standing exactly on it.</summary>
        [UnityTest]
        public IEnumerator WClimbsFromAnywhereWithinReachEvenWhileWalking()
        {
            yield return Street(43.1f);
            yield return MenuThenWander();
            var path = DepthClimbPath.Instance;
            Assert.That(path, Is.Not.Null, "the climb to the High Parapet is in the street");
            var (ishia, kai) = Kids();
            float x0 = path.FootX + path.ReachHalf - 0.2f;
            ishia.Teleport(new Vector2(x0, Ground(x0, ishia)));
            kai.Teleport(new Vector2(x0 + 1.0f, Ground(x0 + 1.0f, kai)));
            yield return Frames(30);
            Press(kb.aKey, queueEventOnly: true);                              // walking toward the stair
            yield return Frames(10);
            float vx = Mathf.Abs(ishia.Model.Velocity.X), dx = Mathf.Abs(ishia.RenderPosition.x - path.FootX);
            yield return Tap(kb.wKey);
            Release(kb.aKey, queueEventOnly: true);
            for (int i = 0; i < 90 && path.State == DepthClimbPath.Stage.Street; i++) yield return null;
            Assert.That(path.State, Is.Not.EqualTo(DepthClimbPath.Stage.Street),
                $"W while walking ({vx:0.00} m/s, {dx:0.00} m from the foot, reach {path.ReachHalf:0.00}) starts the climb");
            if (StairFireflies.Instance != null) Assert.That(StairFireflies.Count, Is.GreaterThan(0), "the stair's fireflies are there");
            // her drawing walks to the foot and onto the treads (stop short of the parapet: its name is shown on a first visit
            // only, which WClimbsToTheHighParapetWhichNamesItself checks)
            for (int i = 0; i < 300 && !(ishia.DrawOverride is Vector3 d && d.y > path.Bottom.y + 0.5f); i++) yield return null;
            Assert.That(ishia.DrawOverride is Vector3 up && up.y > path.Bottom.y + 0.5f, Is.True, "she is on her way up the treads");
        }

        /// <summary>(12 Dec 2026, reproduced on the live site: an hour changed on the High Parapet brought the street's night
        /// stalls over the terrace, and after the night the day's stall and its bookbinder, cut off at the street's lowered
        /// height.) On the parapet nothing of the street is drawn, through every hour (the night faded in and out twice) and
        /// every line of the picture the Options offer, at night and by day; the children and the parapet's painting are. Back
        /// down, nothing of the street is left held, and at night its night stalls are drawn as the night has them.</summary>
        [UnityTest]
        public IEnumerator TheHighParapetHoldsTheStreetThroughEveryHourAndPicture()
        {
            yield return Street(43.1f);
            yield return MenuThenWander();
            var path = DepthClimbPath.Instance;
            Assert.That(path, Is.Not.Null, "the climb to the High Parapet is in the street");
            var night = NightOfTheBasin.Instance;
            Assert.That(night, Is.Not.Null, "the night is in the street");
            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(path.FootX, Ground(path.FootX, ishia)));
            kai.Teleport(new Vector2(path.FootX - 1.2f, Ground(path.FootX - 1.2f, kai)));
            yield return Frames(30);
            yield return Tap(kb.wKey);
            for (int i = 0; i < 900 && !(path.Vista != null && path.Vista.OnParapet && path.Vista.Settled); i++) yield return null;
            Assert.That(path.Vista != null && path.Vista.OnParapet && path.Vista.Settled, Is.True, "on the High Parapet, the crane settled");
            var vista = path.Vista;
            var street = StreetRenderers(vista);
            Assert.That(street.Count, Is.GreaterThan(100), "the street's renderers are found");
            string at = "on arrival";
            var found = new List<string>();                                          // every step's findings, reported together
            IEnumerator Hour(int h)
            {
                SettingsService.Preview(s => { s.SunHour = h; s.HourFromClock = false; });
                for (float k = 0f; k < 3f; k += Time.deltaTime) yield return null;          // the light's own fade, ~1.5 s
                at = "hour " + SceneLighting.HourName(h);
            }
            IEnumerator Picture(System.Action<GameSettings> edit, string what)
            {
                SettingsService.Preview(edit);
                yield return Frames(20);
                at = what;
            }
            yield return Frames(2);
            OnlyTheParapet(street, ishia, kai, vista, at, found);
            // the hours as H turns them, through the night twice (its stalls fade in, then the day's stall and bookbinder)
            foreach (int h in new[] { GameSettings.SunMorning, GameSettings.SunDusk, GameSettings.SunOvercast, GameSettings.SunNight,
                                      GameSettings.SunAfternoon, GameSettings.SunNight })
            { yield return Hour(h); OnlyTheParapet(street, ishia, kai, vista, at, found); }
            // every line of the picture, at night (the stalls are in) and then by day
            for (int pass = 0; pass < 2; pass++)
            {
                string when = pass == 0 ? " at night" : " by day";
                if (pass == 1) { yield return Hour(GameSettings.SunAfternoon); OnlyTheParapet(street, ishia, kai, vista, at, found); }
                foreach (int q in new[] { 2, 1, 0, -1, 3 }) { yield return Picture(s => s.Quality = q, $"quality {q}{when}"); OnlyTheParapet(street, ishia, kai, vista, at, found); }
                foreach (float rs in GameSettings.RenderScales) { yield return Picture(s => s.RenderScale = rs, $"resolution {rs}{when}"); OnlyTheParapet(street, ishia, kai, vista, at, found); }
                foreach (int p in new[] { 0, 1, 2, -1 }) { yield return Picture(s => s.Print = p, $"film print {p}{when}"); OnlyTheParapet(street, ishia, kai, vista, at, found); }
                foreach (int m in new[] { 0, 1, 2, -1 }) { yield return Picture(s => s.Motion = m, $"world life {m}{when}"); OnlyTheParapet(street, ishia, kai, vista, at, found); }
                foreach (int c in GameSettings.FpsCaps) { yield return Picture(s => s.FpsCap = c, $"frame cap {c}{when}"); OnlyTheParapet(street, ishia, kai, vista, at, found); }
                foreach (bool on in new[] { true, false }) { yield return Picture(s => s.CoolLaptop = on, $"cool laptop {on}{when}"); OnlyTheParapet(street, ishia, kai, vista, at, found); }
                foreach (bool on in new[] { true, false }) { yield return Picture(s => s.ReducedMotion = on, $"reduced motion {on}{when}"); OnlyTheParapet(street, ishia, kai, vista, at, found); }
                if (pass == 0) continue;
                yield return Hour(GameSettings.SunNight);
            }
            Assert.That(found, Is.Empty, "on the parapet:\n" + string.Join("\n", found));
            // down the stair at night: the street comes back as its owners have it now
            yield return Tap(kb.sKey);
            for (int i = 0; i < 900 && path.State != DepthClimbPath.Stage.Street; i++) yield return null;
            for (int i = 0; i < 300 && vista.OnParapet; i++) yield return null;
            yield return Frames(30);
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Street), "S brought them back down");
            Assert.That(vista.OnParapet, Is.False, "the street is the set again");
            var held = new List<string>();
            foreach (var r in street) if (RenderHolds.Held(r)) held.Add(r.name);
            Assert.That(held, Is.Empty, $"nothing of the street is left held ({held.Count})");
            Assert.That(vista.Held.Count, Is.EqualTo(0), "the view holds nothing in the street");
            int stalls = 0;
            if (night.RetireNight != null)
                foreach (var n in night.RetireNight)
                    if (n != null) { stalls++; Assert.That(RenderHolds.Drawn(n), Is.True, $"{n.name}: the night's stall is drawn in the street at night"); }
            Assert.That(stalls, Is.GreaterThan(0), "the street has night stalls to show");
        }

        /// <summary>(12 Dec 2026) The other places a player changes the hour or the picture in: the street itself and the
        /// children's home behind the laundry arch. Through every hour and every quality preset the street holds nothing and
        /// draws the children; at home they stay hidden inside while the room's film stays up; back out, they are drawn.</summary>
        [UnityTest]
        public IEnumerator TheStreetAndHomeKeepTheirPictureThroughEveryHourAndQuality()
        {
            yield return Street(16.8f);
            yield return MenuThenWander();
            var home = HomeArch.Instance;
            Assert.That(home, Is.Not.Null, "the laundry arch leads home");
            var vista = VistaOverlookZone.Instance;
            var (ishia, kai) = Kids();
            var iSr = home.IshiaAnim.Sprite; var kSr = home.KaiAnim.Sprite;
            var found = new List<string>();
            IEnumerator Cycle(string where, System.Func<string> check)
            {
                foreach (int h in new[] { GameSettings.SunMorning, GameSettings.SunDusk, GameSettings.SunOvercast, GameSettings.SunNight, GameSettings.SunAfternoon })
                {
                    SettingsService.Preview(s => { s.SunHour = h; s.HourFromClock = false; });
                    for (float k = 0f; k < 2.5f; k += Time.deltaTime) yield return null;
                    var p = check(); if (p != null) found.Add($"{where}, hour {SceneLighting.HourName(h)}: {p}");
                }
                foreach (int q in new[] { 2, 1, 0, -1, 3 })
                {
                    SettingsService.Preview(s => s.Quality = q);
                    yield return Frames(20);
                    var p = check(); if (p != null) found.Add($"{where}, quality {q}: {p}");
                }
            }
            string InStreet()
            {
                if (vista != null && vista.Held.Count > 0) return $"the parapet's view holds {vista.Held.Count} renderers in the street";
                if (!RenderHolds.Drawn(iSr) || !RenderHolds.Drawn(kSr)) return "a child is not drawn";
                return null;
            }
            yield return Cycle("in the street", InStreet);
            ishia.Teleport(new Vector2(home.CentreX, Ground(home.CentreX, ishia)));
            kai.Teleport(new Vector2(home.CentreX - 1.2f, Ground(home.CentreX - 1.2f, kai)));
            yield return Frames(40);
            yield return Tap(kb.wKey);
            for (int i = 0; i < 900 && home.State != HomeArch.Stage.Inside; i++) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Inside), "W took them home");
            var film = HomeFilm.Instance;
            Assert.That(film, Is.Not.Null, "the house has its room");
            for (float k = 0f; k < 12f && film.Visible < 0.999f; k += Time.unscaledDeltaTime) yield return null;
            string AtHome()
            {
                if (iSr.enabled || kSr.enabled) return "a child is drawn over the room";
                if (film.Visible < 0.999f) return $"the room's film is not up ({film.Visible:0.000})";
                return null;
            }
            yield return Cycle("at home", AtHome);
            yield return Tap(kb.sKey);
            for (float k = 0f; k < 30f && home.State != HomeArch.Stage.Street; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Street), "S brought them back to the street");
            yield return Frames(30);
            var back = InStreet(); if (back != null) found.Add("back in the street: " + back);
            Assert.That(found, Is.Empty, string.Join("\n", found));
        }

        /// <summary>Everything the street draws: under its three planes and its effects' roots (the view's own list is not
        /// what is tested).</summary>
        static List<Renderer> StreetRenderers(VistaOverlookZone vista)
        {
            var list = new List<Renderer>();
            foreach (var pl in Object.FindObjectsByType<ParallaxLayer>())
                if (pl.name == "Plane L3" || pl.name == "Plane L4" || pl.name == "Plane L5") list.AddRange(pl.GetComponentsInChildren<Renderer>(true));
            foreach (var t in Object.FindObjectsByType<Transform>())
                if (t.parent == null && System.Array.IndexOf(vista.StreetEffects, t.name) >= 0) list.AddRange(t.GetComponentsInChildren<Renderer>(true));
            return list;
        }

        /// <summary>On the parapet: no street renderer drawn (enabled, unheld, in an active object); the children and the
        /// parapet's own painting drawn. What is wrong is added to <paramref name="found"/>.</summary>
        static void OnlyTheParapet(List<Renderer> street, PlatformerController ishia, PlatformerController kai, VistaOverlookZone vista, string when, List<string> found)
        {
            Assert.That(vista.OnParapet, Is.True, $"{when}: still on the parapet");
            var drawn = new List<string>();
            foreach (var r in street) if (RenderHolds.Drawn(r)) drawn.Add(r.name);
            if (drawn.Count > 0) found.Add($"{when}: {drawn.Count} of the street's renderers drawn over the parapet ({string.Join(", ", drawn.GetRange(0, Mathf.Min(8, drawn.Count)))})");
            foreach (var kid in new[] { ishia, kai })
            {
                var sr = kid.Visual != null ? kid.Visual.GetComponent<SpriteRenderer>() : null;
                if (!(sr != null && RenderHolds.Drawn(sr))) found.Add($"{when}: {kid.name} is not drawn on the terrace");
            }
            bool painting = false;
            if (vista.Parapet != null) foreach (var r in vista.Parapet.GetComponentsInChildren<Renderer>()) painting |= RenderHolds.Drawn(r);
            if (!painting) found.Add($"{when}: the parapet's painting is not drawn");
        }

        /// <summary>(29 Nov 2026) W under the laundry arch takes both children home: they go in over the sill, are drawn
        /// behind the arch's stone, and are gone (drawings, scarf and shadows), nobody laughing at the empty street; S
        /// brings them back out, drawn in front of the street again, standing apart, the input theirs again.</summary>
        [UnityTest]
        public IEnumerator WTakesThemHomeThroughTheLaundryArchAndSBringsThemBack()
        {
            yield return Street(16.8f);
            yield return MenuThenWander();
            var home = HomeArch.Instance;
            Assert.That(home, Is.Not.Null, "the laundry arch leads home");
            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(home.CentreX, Ground(home.CentreX, ishia)));
            kai.Teleport(new Vector2(home.CentreX - 1.2f, Ground(home.CentreX - 1.2f, kai)));
            yield return Frames(40);
            var iSr = home.IshiaAnim.Sprite; var kSr = home.KaiAnim.Sprite;
            int iOrder = iSr.sortingOrder, kOrder = kSr.sortingOrder;
            Assert.That(home.Occluder.enabled, Is.False, "the arch's stone is drawn once, by the plane, while they are on the street");
            Assert.That(home.GlyphW.enabled, Is.True, "the inked W breathes on the sill");
            yield return Tap(kb.wKey);
            bool behind = false;
            for (int i = 0; i < 900 && home.State != HomeArch.Stage.Inside; i++)
            { yield return null; behind |= home.Occluder.enabled && iSr.sortingOrder < home.Occluder.sortingOrder; }
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Inside), "W took them home");
            Assert.That(behind, Is.True, "over the sill her drawing is behind the arch's stone");
            Assert.That(iSr.enabled || kSr.enabled, Is.False, "both are gone inside");
            Assert.That(HomeArch.KidsAway && PlayerInput2D.Blocked, Is.True, "away: the street's input is held");
            Assert.That(ishia.GetComponentInChildren<GroundShadow>().Fade, Is.EqualTo(0f), "her shadow went in with her");
            // their room (owner, 2 Dec 2026: "play a video where Kai and Ishia relax ... every time doing some random
            // actions"): a film of the two at home comes up over the street, and when it ends another, different one follows
            var film = HomeFilm.Instance;
            Assert.That(film, Is.Not.Null, "the house has its room");
            Assert.That(film.RestCount, Is.GreaterThanOrEqualTo(2), "more than one film of the room, so a visit is never the same");
            for (float k = 0f; k < 12f && film.Visible < 0.999f; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(film.Visible, Is.GreaterThanOrEqualTo(0.999f), "the room's film is up over the street");
            int first = film.CurrentRest;
            Assert.That(first, Is.GreaterThanOrEqualTo(0), "one of the room's films plays");
            for (float k = 0f; k < 16f && film.RestShown < 2; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(film.RestShown, Is.GreaterThanOrEqualTo(2), "when it ends the room goes on with another");
            Assert.That(film.CurrentRest, Is.Not.EqualTo(first), "never the same film twice running");
            Assert.That(film.Visible, Is.GreaterThanOrEqualTo(0.999f), "the street never shows between two films of the room");
            for (int i = 0; i < 300 && !home.GlyphS.enabled; i++) yield return null;
            Assert.That(home.GlyphS.enabled, Is.True, "after a couple of seconds the inked S offers the way out");
            Assert.That(film.CueShown, Is.GreaterThan(0.1f), "the S is offered over the film too");
            yield return Tap(kb.sKey);
            yield return Frames(3);
            Assert.That(film.LeavingNow, Is.True, "S plays the way out: they gather their things and go out of the door");
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Inside), "the street waits for the film of their leaving");
            // by the clock: the way-out film (about 8 s), then the alley's stair and the street (about 4 s)
            for (float k = 0f; k < 25f && home.State != HomeArch.Stage.Street; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Street), "S brought them back to the street");
            Assert.That(film.Visible, Is.EqualTo(0f), "the room's film is gone from over the street");
            Assert.That(iSr.enabled && kSr.enabled && iSr.color.a > 0.99f && kSr.color.a > 0.99f, Is.True, "both drawn whole again");
            Assert.That(iSr.sortingOrder == iOrder && kSr.sortingOrder == kOrder, Is.True, "in front of the street again");
            Assert.That(home.Occluder.enabled || ishia.DrawOverride != null || kai.DrawOverride != null, Is.False, "nothing left over");
            Assert.That(Mathf.Abs(kai.Position.x - ishia.Position.x), Is.GreaterThanOrEqualTo(0.85f), "they stand apart");
            Assert.That(ishia.Embedded(ishia.Position) || kai.Embedded(kai.Position), Is.False);
            yield return Frames(30);
            Assert.That(PlayerInput2D.Blocked, Is.False, "the input is hers again");
        }

        // ---- quick hands at the arch and the stair (owner, 3 Dec 2026: "when clicking on W they immediately enter ... when I
        // immediately do S to come back then it should react properly and instantly come back ... smooth rapid key clicks
        // should be supported ... with every edge case covered")

        /// <summary>Both kids' drawn feet this frame (their drawing's override, or the body when none).</summary>
        static Vector2 DrawnAt(PlatformerController b)
            => b.DrawOverride is Vector3 o ? new Vector2(o.x, o.y) : new Vector2(b.RenderPosition.x, b.RenderPosition.y + b.DepthY);

        /// <summary>The largest step either drawing takes between two frames (a pop or a restart shows as a jump).</summary>
        sealed class StepWatch
        {
            readonly PlatformerController a, b; Vector2 pa, pb; public float Max; public string Where = "";
            public StepWatch(PlatformerController a, PlatformerController b) { this.a = a; this.b = b; pa = DrawnAt(a); pb = DrawnAt(b); }
            public void Tick(string label)
            {
                Vector2 na = DrawnAt(a), nb = DrawnAt(b);
                float sa = (na - pa).magnitude, sb = (nb - pb).magnitude;
                if (sa > Max) { Max = sa; Where = $"{label}: Ishia {pa} -> {na} (override {a.DrawOverride != null}, dt {Time.deltaTime:0.000})"; }
                if (sb > Max) { Max = sb; Where = $"{label}: Kai {pb} -> {nb} (override {b.DrawOverride != null}, dt {Time.deltaTime:0.000})"; }
                pa = na; pb = nb;
            }
        }

        /// <summary>The home arch: W, and S a moment later while they are still walking to the threshold, turns both round on
        /// the press's own frame from exactly where they are; they walk back to where they set off, drawn whole, in front of
        /// the street, the room never shown, the street's input theirs again.</summary>
        [UnityTest]
        public IEnumerator QuickWThenSAtTheArchBringsThemStraightBack()
        {
            yield return Street(16.8f);
            yield return MenuThenWander();
            var home = HomeArch.Instance;
            var (ishia, kai) = Kids();
            float ix0 = home.CentreX - 0.6f, kx0 = home.CentreX - 1.8f;
            ishia.Teleport(new Vector2(ix0, Ground(ix0, ishia)));
            kai.Teleport(new Vector2(kx0, Ground(kx0, kai)));
            yield return Frames(40);
            ix0 = ishia.Position.x; kx0 = kai.Position.x;
            var iSr = home.IshiaAnim.Sprite; var kSr = home.KaiAnim.Sprite;
            int iOrder = iSr.sortingOrder, kOrder = kSr.sortingOrder;
            yield return Tap(kb.wKey);
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.In), "W: on their way in");
            var watch = new StepWatch(ishia, kai);
            for (float k = 0f; k < 0.3f; k += Time.deltaTime) { yield return null; watch.Tick("in"); }
            Assert.That(DrawnAt(ishia).x, Is.GreaterThan(ix0 + 0.1f), "she is walking to the threshold");
            Press(kb.sKey, queueEventOnly: true);
            int turnedAt = -1;
            for (int i = 0; i < 4; i++) { yield return null; watch.Tick("turn"); if (turnedAt < 0 && home.State == HomeArch.Stage.Out) turnedAt = i; }
            Release(kb.sKey, queueEventOnly: true);
            Assert.That(turnedAt, Is.InRange(0, 1), "S turns them round on its own frame, not after the way in");
            for (float k = 0f; k < 3f && home.State != HomeArch.Stage.Street; k += Time.deltaTime) { yield return null; watch.Tick("back"); }
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Street), "back in the street about as fast as they walked in");
            Assert.That(ishia.Position.x, Is.EqualTo(ix0).Within(0.06f), "she is back where she set off");
            Assert.That(kai.Position.x, Is.EqualTo(kx0).Within(0.06f), "Kai is back where he stood");
            Assert.That(watch.Max, Is.LessThan(0.12f), $"no jump on the way in, the turn or the way back ({watch.Max:0.000} m at {watch.Where})");
            Assert.That(iSr.enabled && kSr.enabled && iSr.color.a > 0.99f && kSr.color.a > 0.99f, Is.True, "both drawn whole");
            Assert.That(iSr.sortingOrder == iOrder && kSr.sortingOrder == kOrder, Is.True, "in front of the street");
            Assert.That(home.Occluder.enabled || ishia.DrawOverride != null || kai.DrawOverride != null, Is.False, "nothing left over");
            var film = HomeFilm.Instance;
            Assert.That(film == null || !film.Showing, Is.True, "their room never came up over the street");
            yield return Frames(30);
            Assert.That(PlayerInput2D.Blocked, Is.False, "the input is hers again");
            // readied for a visit that turned back: put away once its players are done preparing (never cut off mid-prepare)
            for (float k = 0f; k < 15f && film != null && !film.Off; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(film == null || film.Off, Is.True, "the room's films are put away a moment after");
        }

        /// <summary>The home arch under quick hands: W and S one after another at every part of the way (the walk to the
        /// threshold, the turn, the stair, two frames apart), each turning them round on its own frame with never a jump;
        /// W and S on the same frame change nothing; a W right after they are back is taken; they end in the street whole.</summary>
        [UnityTest]
        public IEnumerator RapidWAndSAtTheArchTurnThemRoundEveryTime()
        {
            yield return Street(16.8f);
            yield return MenuThenWander();
            var home = HomeArch.Instance;
            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(home.CentreX - 0.4f, Ground(home.CentreX - 0.4f, ishia)));
            kai.Teleport(new Vector2(home.CentreX - 1.6f, Ground(home.CentreX - 1.6f, kai)));
            yield return Frames(40);
            var watch = new StepWatch(ishia, kai);
            IEnumerator Wait(float s, string label) { for (float k = 0f; k < s; k += Time.deltaTime) { yield return null; watch.Tick(label); } }
            IEnumerator PressAndCheck(UnityEngine.InputSystem.Controls.ButtonControl key, HomeArch.Stage want, string why)
            {
                Press(key, queueEventOnly: true);
                int at = -1;
                for (int i = 0; i < 3; i++) { yield return null; watch.Tick(why); if (at < 0 && home.State == want) at = i; }
                Release(key, queueEventOnly: true); yield return null; watch.Tick(why);
                Assert.That(at, Is.InRange(0, 1), $"{why}: on the press's own frame (state {home.State})");
            }
            yield return PressAndCheck(kb.wKey, HomeArch.Stage.In, "W");
            yield return Wait(0.5f, "walk in");
            yield return PressAndCheck(kb.sKey, HomeArch.Stage.Out, "S on the walk in");
            yield return Wait(0.15f, "walk back");
            yield return PressAndCheck(kb.wKey, HomeArch.Stage.In, "W on the walk back");
            yield return Wait(0.9f, "the turn");
            yield return PressAndCheck(kb.sKey, HomeArch.Stage.Out, "S in the turn");
            yield return PressAndCheck(kb.wKey, HomeArch.Stage.In, "W two frames later");
            yield return Wait(1.6f, "the stair");
            Assert.That(ishia.DrawOverride is Vector3 up && up.y > home.SillY, Is.True, "she is on the alley's stair");
            yield return PressAndCheck(kb.sKey, HomeArch.Stage.Out, "S on the stair");
            yield return PressAndCheck(kb.wKey, HomeArch.Stage.In, "W on the stair, two frames later");
            yield return PressAndCheck(kb.sKey, HomeArch.Stage.Out, "S again, two frames later");
            // W and S on one frame: nothing changes
            var before = home.State;
            InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(UnityEngine.InputSystem.Key.W, UnityEngine.InputSystem.Key.S));
            yield return null; watch.Tick("W+S"); yield return null; watch.Tick("W+S");
            InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null; watch.Tick("W+S");
            Assert.That(home.State, Is.EqualTo(before), "W and S on the same frame change nothing");
            for (float k = 0f; k < 6f && home.State != HomeArch.Stage.Street; k += Time.deltaTime) { yield return null; watch.Tick("out"); }
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Street), "the last S brought them back to the street");
            // a W right after they are back (the street's input is handed back 0.2 s later) is theirs
            yield return Tap(kb.wKey);
            for (int i = 0; i < 60 && home.State == HomeArch.Stage.Street; i++) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.In), "a W the moment they are back takes them in again");
            yield return Wait(0.3f, "in again");
            yield return PressAndCheck(kb.sKey, HomeArch.Stage.Out, "S");
            for (float k = 0f; k < 6f && home.State != HomeArch.Stage.Street; k += Time.deltaTime) { yield return null; watch.Tick("out"); }
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Street));
            Assert.That(watch.Max, Is.LessThan(0.12f), $"never a jump ({watch.Max:0.000} m at {watch.Where})");
            var iSr = home.IshiaAnim.Sprite; var kSr = home.KaiAnim.Sprite;
            Assert.That(iSr.enabled && kSr.enabled && iSr.color.a > 0.99f && kSr.color.a > 0.99f, Is.True, "both drawn whole");
            Assert.That(home.Occluder.enabled || ishia.DrawOverride != null || kai.DrawOverride != null, Is.False, "nothing left over");
            Assert.That(Mathf.Abs(kai.Position.x - ishia.Position.x), Is.GreaterThanOrEqualTo(0.84f), "they stand apart");
            Assert.That(ishia.Embedded(ishia.Position) || kai.Embedded(kai.Position), Is.False);
            yield return Frames(30);
            Assert.That(PlayerInput2D.Blocked, Is.False, "the input is hers again");
            var film = HomeFilm.Instance;                                     // put away once its players are done preparing
            for (float k = 0f; k < 15f && film != null && !film.Off; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(film == null || film.Off, Is.True, "the room's films are put away a moment after");
        }

        /// <summary>Their room: S before it is up brings them out at once (it fades away); from the room fully up S plays the way
        /// out, W during it keeps them in (the room comes back up), a double tap of S is one S, and a second S skips the way
        /// out: they come down at once.</summary>
        [UnityTest]
        public IEnumerator SFromTheRoomComesBackAtOnceAndWDuringTheWayOutKeepsThemIn()
        {
            yield return Street(16.8f);
            yield return MenuThenWander();
            var home = HomeArch.Instance; var film = HomeFilm.Instance;
            Assert.That(film, Is.Not.Null);
            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(home.CentreX, Ground(home.CentreX, ishia)));
            kai.Teleport(new Vector2(home.CentreX - 1.2f, Ground(home.CentreX - 1.2f, kai)));
            yield return Frames(40);
            yield return Tap(kb.wKey);
            for (int i = 0; i < 900 && home.State != HomeArch.Stage.Inside; i++) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Inside), "W took them home");
            Assert.That(film.FullyUp, Is.False, "the room is not up yet");
            yield return Tap(kb.sKey);
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Out), "S before the room is up: out at once, no waiting on it");
            for (float k = 0f; k < 6f && home.State != HomeArch.Stage.Street; k += Time.deltaTime) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Street), "back in the street");
            Assert.That(film.Showing, Is.False, "nothing of the room over the street");
            // a full visit: the room up, S, then W during the way out
            yield return Frames(30);
            ishia.Teleport(new Vector2(home.CentreX, Ground(home.CentreX, ishia)));
            yield return Frames(20);
            yield return Tap(kb.wKey);
            for (int i = 0; i < 900 && home.State != HomeArch.Stage.Inside; i++) yield return null;
            for (float k = 0f; k < 12f && !film.FullyUp; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(film.FullyUp, Is.True, "the room's film is up");
            yield return Tap(kb.sKey);
            Assert.That(film.LeavingNow, Is.True, "S from the room plays the way out");
            for (float k = 0f; k < 0.6f; k += Time.unscaledDeltaTime) yield return null;
            yield return Tap(kb.wKey);
            Assert.That(film.LeavingNow, Is.False, "W during the way out: they stay in");
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Inside));
            for (float k = 0f; k < 4f && !film.FullyUp; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(film.FullyUp, Is.True, "the room comes back up");
            // a double tap: two presses a frame apart (well within 0.2 s) are one S
            float tap0 = Time.unscaledTime;
            Press(kb.sKey, queueEventOnly: true); yield return null; Release(kb.sKey, queueEventOnly: true); yield return null;
            Press(kb.sKey, queueEventOnly: true); yield return null; Release(kb.sKey, queueEventOnly: true); yield return null;
            Assert.That(Time.unscaledTime - tap0, Is.LessThan(0.2f), "the two presses came within the double-tap window");
            Assert.That(film.LeavingNow, Is.True, "S: the way out again");
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Inside), "a double tap does not skip the way out");
            for (float k = 0f; k < 0.3f; k += Time.unscaledDeltaTime) yield return null;
            yield return Tap(kb.sKey);
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Out), "a second S skips the way out: they come down at once");
            for (float k = 0f; k < 6f && home.State != HomeArch.Stage.Street; k += Time.deltaTime) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Street), "back in the street");
            for (float k = 0f; k < 2f && film.Showing; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(film.Showing, Is.False, "the room has faded away");
            var iSr = home.IshiaAnim.Sprite; var kSr = home.KaiAnim.Sprite;
            Assert.That(iSr.enabled && kSr.enabled && iSr.color.a > 0.99f && kSr.color.a > 0.99f, Is.True, "both drawn whole");
            Assert.That(Mathf.Abs(kai.Position.x - ishia.Position.x), Is.GreaterThanOrEqualTo(0.85f), "they stand apart");
            yield return Frames(30);
            Assert.That(PlayerInput2D.Blocked, Is.False, "the input is hers again");
        }

        /// <summary>The dye-makers' stair under quick hands: S on the treads brings them straight back to where they set off,
        /// quick W and S turn them round each time; S at the top works before the view has settled, W while the view turns
        /// back takes them up again; they end in the street with her own walk, the camera and the input as they were.</summary>
        [UnityTest]
        public IEnumerator QuickWAndSOnTheStairTurnThemRoundEveryTime()
        {
            yield return Street(43.1f);
            yield return MenuThenWander();
            var path = DepthClimbPath.Instance;
            var (ishia, kai) = Kids();
            float ix0 = path.FootX - 0.6f, kx0 = path.FootX - 1.8f;
            ishia.Teleport(new Vector2(ix0, Ground(ix0, ishia)));
            kai.Teleport(new Vector2(kx0, Ground(kx0, kai)));
            yield return Frames(40);
            ix0 = ishia.Position.x; kx0 = kai.Position.x;
            var filter0 = ishia.Filter;
            var watch = new StepWatch(ishia, kai);
            yield return Tap(kb.wKey);
            for (int i = 0; i < 400 && !(ishia.DrawOverride is Vector3 d && d.y > path.Bottom.y + 0.3f); i++) { yield return null; watch.Tick("up"); }
            Assert.That(ishia.DrawOverride is Vector3 up && up.y > path.Bottom.y + 0.3f, Is.True, "she is on the treads");
            Press(kb.sKey, queueEventOnly: true);
            int at = -1;
            for (int i = 0; i < 3; i++) { yield return null; watch.Tick("turn"); if (at < 0 && path.Direction < 0) at = i; }
            Release(kb.sKey, queueEventOnly: true);
            Assert.That(at, Is.InRange(0, 1), "S on the treads turns them round on its own frame");
            for (float k = 0f; k < 6f && path.State != DepthClimbPath.Stage.Street; k += Time.deltaTime) { yield return null; watch.Tick("back"); }
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Street), "back in the street");
            Assert.That(ishia.Position.x, Is.EqualTo(ix0).Within(0.06f), "where she set off");
            Assert.That(kai.Position.x, Is.EqualTo(kx0).Within(0.06f), "Kai where he stood");
            Assert.That(ishia.DrawOverride == null && kai.DrawOverride == null, Is.True);
            // quick presses on the way up, then all the way to the top
            yield return Tap(kb.wKey);
            for (float k = 0f; k < 0.4f; k += Time.deltaTime) { yield return null; watch.Tick("up 2"); }
            yield return Tap(kb.sKey);
            Assert.That(path.Direction, Is.EqualTo(-1), "S: back down");
            yield return Tap(kb.wKey);
            Assert.That(path.Direction, Is.EqualTo(1), "W two frames later: up again");
            for (float k = 0f; k < 12f && path.State != DepthClimbPath.Stage.Top; k += Time.deltaTime) { yield return null; watch.Tick("up 3"); }
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Top), "at the top");
            Assert.That(watch.Max, Is.LessThan(0.12f), $"never a jump on the stair ({watch.Max:0.000} m at {watch.Where})");
            // S at once, while the view still rises; then W while it turns back
            yield return Tap(kb.sKey);
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Down), "S at the top works before the view has settled");
            for (float k = 0f; k < 0.4f; k += Time.unscaledDeltaTime) yield return null;
            yield return Tap(kb.wKey);
            Assert.That(path.State == DepthClimbPath.Stage.Top || path.Direction < 0, Is.True,
                "W while the view turns back (or they have set off down the landing): turned round at once");
            for (float k = 0f; k < 6f && path.State != DepthClimbPath.Stage.Top; k += Time.deltaTime) yield return null;
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Top), "back on the landing where they stood, the view comes up again");
            for (float k = 0f; k < 12f && !(path.Vista == null || (path.Vista.OnParapet && path.Vista.K >= 1f)); k += Time.unscaledDeltaTime) yield return null;
            if (path.Vista != null) Assert.That(path.Vista.OnParapet && path.Vista.K >= 1f, Is.True, "the parapet's view is up");
            yield return Frames(20);
            yield return Tap(kb.sKey);
            for (float k = 0f; k < 20f && path.State != DepthClimbPath.Stage.Street; k += Time.deltaTime) yield return null;
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Street), "S brought them down");
            Assert.That(ishia.Filter, Is.SameAs(filter0), "her own walk is hers again (the parapet's limits gone)");
            Assert.That(CameraFocus.XOverride.HasValue, Is.False, "the camera follows her again");
            Assert.That(ishia.Embedded(ishia.Position) || kai.Embedded(kai.Position), Is.False);
            Assert.That(Mathf.Abs(kai.Position.x - ishia.Position.x), Is.GreaterThanOrEqualTo(0.84f), "they stand apart");
            yield return Frames(30);
            Assert.That(PlayerInput2D.Blocked, Is.False, "the input is hers again");
        }

        /// <summary>(29 Nov 2026, owner: "they cannot go to the absolute left") the street's west end is the painting's own
        /// edge, past the print shop's front.</summary>
        /// <summary>(2 Dec 2026, owner: "a teleportation speed power ... on multiple clicks the fast teleportation should happen
        /// again and again ... as if the pixels of their body are deteriorating and then coming back") Noor's thimbles: Q
        /// takes both children a stitch along the street the way the stick points (Stride: 2.5 m since 3 Dec, "slightly shorter"), Kai keeping his place beside her; (4 Dec
        /// 2026, the cells replaced: StitchInk) where they stood an ink husk is left and a seam snaps shut, with one impact
        /// frame, while their drawings are whole where they land on the press frame and never hidden; quick presses chain;
        /// the west end's wall stops a stitch at the painting's edge; nothing happens in the pause.</summary>
        [UnityTest]
        public IEnumerator QStitchesThemAlongAndQuickPressesChain()
        {
            yield return Street(22f);
            yield return MenuThenWander();
            var (ishia, kai) = Kids();
            var st = StitchStep.Instance;
            Assert.That(st, Is.Not.Null, "the thimbles are on in the street");
            Assert.That(st.Stride, Is.EqualTo(StitchStep.DefaultStride).And.LessThan(3f), "a stitch is a little shorter than the first 3 m");
            for (float k = 0f; k < 0.5f; k += Time.deltaTime) yield return null;      // a press that closed a menu is not a stitch
            Press(kb.dKey, queueEventOnly: true);
            for (float k = 0f; k < 0.4f; k += Time.deltaTime) yield return null;
            float x0 = ishia.Position.x, k0 = kai.Position.x; int s0 = st.Stitches;
            yield return Tap(kb.qKey);
            Assert.That(st.Stitches, Is.EqualTo(s0 + 1), "one press, one stitch");
            Assert.That(st.LastLatencyFrames, Is.EqualTo(0), "on the very frame of the press");
            Assert.That(ishia.Position.x - x0, Is.InRange(st.Stride - 0.1f, st.Stride + 0.3f), "a stitch is Stride metres (and the few frames' walk)");
            Assert.That(kai.Position.x - k0, Is.InRange(st.Stride - 0.4f, st.Stride + 0.6f), "Kai comes along");
            Assert.That(Mathf.Abs(ishia.Position.x - kai.Position.x), Is.GreaterThanOrEqualTo(0.84f), "and never lands in her");
            Assert.That(ishia.Contacts.Grounded || ishia.Model.Velocity.Y <= 0f, Is.True, "set down on the stone");
            var sr = ishia.GetComponent<CharacterAnimationDriver>().Sprite;
            Assert.That(sr.forceRenderingOff || sr.color.a < 1f, Is.False, "her drawing is whole where she landed, never hidden");
            Assert.That(st.IshiaInk.HusksShown, Is.GreaterThanOrEqualTo(1), "the husk of the pose she left");
            Assert.That(st.IshiaInk.PopFrames, Is.GreaterThanOrEqualTo(1), "one impact frame");
            yield return null;
            Assert.That(st.IshiaInk.PopShown, Is.False, "the impact frame is one frame");
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            Assert.That(sr.forceRenderingOff || sr.color.a < 1f, Is.False, "whole");
            Assert.That(st.IshiaInk.HusksShown + st.IshiaInk.SeamsShown, Is.EqualTo(0), "the husk and the seam are gone");
            Assert.That(st.IshiaInk.Stretch, Is.EqualTo(Vector2.one), "her drawing at rest");
            Assert.That(st.IshiaInk.Active, Is.False);
            // quick presses: three taps two frames apart all go, one after the other
            float x1 = ishia.Position.x; int s1 = st.Stitches;
            for (int i = 0; i < 3; i++) { yield return Tap(kb.qKey); yield return null; }
            for (float k = 0f; k < 1.6f; k += Time.deltaTime) yield return null;
            Assert.That(st.Stitches, Is.EqualTo(s1 + 3), "every quick press is a stitch, in turn");
            Assert.That(ishia.Position.x - x1, Is.GreaterThan(3f * st.Stride - 0.5f), "three stitches on (and the walk)");
            Release(kb.dKey, queueEventOnly: true);
            Assert.That(ishia.Embedded(ishia.Position), Is.False); Assert.That(kai.Embedded(kai.Position), Is.False);
            for (float k = 0f; k < 0.8f; k += Time.deltaTime) yield return null;
            // the west end: the painting's edge stops the stitch
            kai.Teleport(new Vector2(4.4f, Ground(4.4f, kai))); ishia.Teleport(new Vector2(3.0f, Ground(3.0f, ishia)));
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            // (a frame between: the fixture queues a whole keyboard state per press, so two presses queued in one frame
            // keep only the second)
            Press(kb.aKey, queueEventOnly: true); yield return null; yield return null;
            yield return Tap(kb.qKey);
            Release(kb.aKey, queueEventOnly: true);
            for (float k = 0f; k < 0.8f; k += Time.deltaTime) yield return null;
            Assert.That(ishia.Position.x, Is.InRange(0.55f, 2.3f), $"west, as far as the edge lets her (stitches {st.Stitches}, last {st.LastTravel}, {st.LastWhy})");
            Assert.That(ishia.Embedded(ishia.Position), Is.False, "never into the wall");
            Assert.That(kai.Position.x - ishia.Position.x, Is.GreaterThanOrEqualTo(0.84f), "Kai on his side of her");
            // the pause: nothing
            yield return Tap(kb.escapeKey);
            for (float k = 0f; k < 0.5f; k += Time.unscaledDeltaTime) yield return null;
            int s2 = st.Stitches; float x2 = ishia.Position.x;
            yield return Tap(kb.qKey);
            Assert.That(st.Stitches, Is.EqualTo(s2), "no stitch in the pause"); Assert.That(ishia.Position.x, Is.EqualTo(x2));
            yield return Tap(kb.escapeKey);
            for (float k = 0f; k < 0.5f; k += Time.unscaledDeltaTime) yield return null;
        }

        /// <summary>(3 Dec 2026) the thimbles' one hint waits for a few seconds of walking: on the web the street is free from
        /// boot, so a hint on a clock was said under the page's loading cover and read by no one.</summary>
        [UnityTest]
        public IEnumerator TheThimblesHintWaitsForAWalk()
        {
            yield return Street(22f);
            yield return MenuThenWander();
            typeof(StitchStep).GetField("told", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, false);
            var noteField = typeof(Postcard).GetField("note", BindingFlags.Static | BindingFlags.NonPublic);
            TextMeshProUGUI Note() => noteField.GetValue(null) as TextMeshProUGUI;
            if (Note() != null) Note().text = "";                                   // an earlier test's walk may have said it
            bool Said() => Note() != null && Note().text.Contains("thimbles");
            for (float k = 0f; k < 4f; k += Time.deltaTime) yield return null;
            Assert.That(Said(), Is.False, "standing still, the street keeps quiet however long it waits");
            // StitchStep measures walking in the unscaled player clock. The captured scene
            // clock can advance more slowly if a rendered frame takes longer than 1/60 s.
            Press(kb.dKey, queueEventOnly: true);
            float walked = 0f;
            for (; walked < 4f && !Said(); walked += Time.unscaledDeltaTime) yield return null;
            Release(kb.dKey, queueEventOnly: true);
            Assert.That(Said(), Is.True, "a short walk, then the hint");
            Assert.That(walked, Is.GreaterThan(2.3f), $"after a few seconds of it, not at once ({walked:0.00} s)");
        }

        [UnityTest]
        public IEnumerator TheWestEndIsThePaintingsOwnEdge()
        {
            yield return Street(6.5f);
            yield return MenuThenWander();
            var (ishia, kai) = Kids();
            Press(kb.aKey, queueEventOnly: true);
            // by the clock: 5.3 m at the walk's 1.5 m/s is ~3.5 s; Kai (a step to her left) reaches the wall first and she
            // keeps her 0.85 m from him there
            for (float k = 0f; k < 8f && Mathf.Min(ishia.Position.x, kai.Position.x) > 1.2f; k += Time.deltaTime) yield return null;
            for (float k = 0f; k < 1.5f; k += Time.deltaTime) yield return null;
            Release(kb.aKey, queueEventOnly: true);
            float west = Mathf.Min(ishia.Position.x, kai.Position.x);
            Assert.That(west, Is.LessThan(1.2f), "they walk on past the print shop to the painting's edge");
            Assert.That(west, Is.GreaterThan(0.6f), "and stop there, inside the picture");
            Assert.That(ishia.Position.x, Is.LessThan(5.3f - 2f), "she is well past the print shop's front (the old end)");
        }

        /// <summary>(29 Nov 2026) every working chimney smokes (the terrace house, the forge, the kiln's two stacks, the bakery), and the
        /// pause holds the smoke where it is.</summary>
        [UnityTest]
        public IEnumerator EveryWorkingChimneySmokes()
        {
            yield return Street(20f);
            yield return MenuThenWander();
            var plumes = Object.FindObjectsByType<ChimneySmoke>(FindObjectsInactive.Exclude);
            Assert.That(plumes.Length, Is.EqualTo(5), "the four working chimneys and the bakery behind its ridge");
            yield return Frames(30);
            foreach (var p in plumes) Assert.That(p.GetComponent<ParticleSystem>().particleCount, Is.GreaterThan(10), $"{p.name} smokes");
            // Esc: the sepia pause holds every billow where it is (none born, none lost, none moved); the street's first
            // moments ignore input (the hand-over's quarantine), so it settles first
            for (float k = 0f; k < 2f; k += Time.unscaledDeltaTime) yield return null;
            yield return Tap(kb.escapeKey);
            for (float k = 0f; k < 3f && Time.timeScale > 0f; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            var buf = new ParticleSystem.Particle[512]; var before = new List<Vector3[]>();
            foreach (var p in plumes) { int n = p.GetComponent<ParticleSystem>().GetParticles(buf); var at = new Vector3[n]; for (int k = 0; k < n; k++) at[k] = buf[k].position; before.Add(at); }
            yield return Frames(90);
            for (int s = 0; s < plumes.Length; s++)
            {
                int n = plumes[s].GetComponent<ParticleSystem>().GetParticles(buf);
                Assert.That(n, Is.EqualTo(before[s].Length), $"{plumes[s].name}: none born or lost in the pause");
                for (int k = 0; k < n; k++) Assert.That(buf[k].position, Is.EqualTo(before[s][k]), $"{plumes[s].name}: billow {k} holds still");
            }
            yield return Tap(kb.escapeKey);
            for (float k = 0f; k < 3f && Time.timeScale < 1f; k += Time.unscaledDeltaTime) yield return null;
        }

        /// <summary>(1 Dec 2026) Comma, the cat, sleeps on the press's fresh sheets; children walking past at a stroll never
        /// wake her; a child who stops beside her does, at her next resting drawing (within a few seconds), she looks and
        /// settles back to sleep, and the pause holds her on one drawing.</summary>
        [UnityTest]
        public IEnumerator CommaSleepsAndWakesWhenAChildStopsBesideHer()
        {
            yield return Street(9f, scriptedTremors: true);
            yield return MenuThenWander();
            var cat = Object.FindAnyObjectByType<CommaCat>();
            Assert.That(cat, Is.Not.Null, "Comma is on the street");
            Assert.That(cat.Loop, Is.EqualTo(cat.SleepLoop), "she is asleep when they arrive");
            Assert.That(cat.SleepRestFrames, Is.Not.Null.And.Not.Empty, "her resting drawings are known (she can wake mid-loop)");
            var (ishia, kai) = Kids();
            // a stroll past her (west), without stopping: she sleeps on
            Press(kb.aKey, queueEventOnly: true);
            for (float k = 0f; k < 10f && ishia.Position.x > cat.CentreX - 2.5f; k += Time.deltaTime) yield return null;
            Release(kb.aKey, queueEventOnly: true);
            yield return Frames(30);
            Assert.That(cat.WokenByChildren, Is.EqualTo(0), "children walking past never wake her");
            // then the two of them stand right beside her (set down there, as Street() sets them down; in this fixture a
            // queued D straight after a long-held A trips the Input System's own value-cache check in the GUI editor)
            ishia.Teleport(new Vector2(cat.CentreX + 0.5f, Ground(cat.CentreX + 0.5f, ishia)));
            kai.Teleport(new Vector2(cat.CentreX - 0.9f, Ground(cat.CentreX - 0.9f, kai)));
            float stopped = Time.time;
            for (float k = 0f; k < 9f && cat.Loop != cat.WakeLoop; k += Time.deltaTime) yield return null;
            string state = $"her middle x {cat.CentreX:0.00}; Ishia x {ishia.Position.x:0.00}, Kai x {kai.Position.x:0.00}; children seen "
                + $"{(Field<PlatformerController[]>(cat, "kids") is PlatformerController[] ks ? ks.Length : -1)}; linger {Field<float>(cat, "linger"):0.00} s; "
                + $"wantWake {Field<bool>(cat, "wantWake")}; calmUntil {Field<float>(cat, "calmUntil"):0.0}; clock {LiveClock.Time:0.0}";
            Assert.That(cat.WokenByTremor, Is.Zero, "the children's approach is the only wake event in this scene");
            Assert.That(cat.Loop, Is.EqualTo(cat.WakeLoop), "a child standing beside her wakes her (" + state + ")");
            Assert.That(cat.WokenByChildren, Is.EqualTo(1));
            Assert.That(Time.time - stopped, Is.LessThan(0.9f + 4.5f), "she notices within a few seconds (at her next resting drawing)");
            // the pause holds her on one drawing
            var sr = cat.GetComponent<SpriteRenderer>();
            for (float k = 0f; k < 1.5f; k += Time.unscaledDeltaTime) yield return null;
            yield return Tap(kb.escapeKey);
            for (float k = 0f; k < 3f && Time.timeScale > 0f; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            var held = sr.sprite;
            yield return Frames(90);
            Assert.That(sr.sprite, Is.SameAs(held), "the pause holds her where she is");
            yield return Tap(kb.escapeKey);
            for (float k = 0f; k < 3f && Time.timeScale < 1f; k += Time.unscaledDeltaTime) yield return null;
            // she settles back to sleep, and the same children standing there do not wake her again at once
            for (float k = 0f; k < 12f && cat.Loop == cat.WakeLoop; k += Time.deltaTime) yield return null;
            Assert.That(cat.Loop, Is.EqualTo(cat.SleepLoop), "she settles back to sleep");
            for (float k = 0f; k < 4f; k += Time.deltaTime) yield return null;
            Assert.That(cat.WokenByChildren, Is.EqualTo(1), "and is left to sleep a while before they can wake her again");
        }

        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(o);

        /// <summary>A place's card is really drawn on arrival: its canvas on, the vellum and its sigil shown, the name in
        /// iron-gall in the brand serif, fully faded in during the hold; and nothing of it is drawn between places.</summary>
        [UnityTest]
        public IEnumerator ThePlaceCardIsDrawnOnArrivalAndNotBetween()
        {
            yield return Street(8.6f);
            yield return MenuThenWander();
            var ledger = PlaceLedger.Instance;
            Assert.That(ledger, Is.Not.Null);
            // a fresh session's ledger: the places are static (they stay walked for the whole session, so an earlier test
            // that stood the children by the Door has already had its card, and the 90 s cooldown rightly keeps it quiet)
            foreach (var p in PlaceLedger.Places) { p.Seen = false; p.LeftAt = -1f; p.FarFrom = -1f; }
            var canvas = Field<Canvas>(ledger, "cardCanvas");
            var (ishia, _) = Kids();
            // arrival: set down by the Door (the ledger reads where the lead stands; walking in is covered by the other tests)
            ishia.Teleport(new Vector2(12.2f, Ground(12.2f, ishia)));
            yield return Frames(10);
            Assert.That(ishia.Position.x, Is.InRange(11.2f, 15f), "she is by the Door");
            bool shown = false;
            for (int i = 0; i < 900 && !shown; i++) { yield return null; shown = PlaceLedger.Showing == "door"; }
            Assert.That(shown, Is.True, "THE DOOR OF THE KILN introduces itself on arrival");
            yield return Frames(60);                                               // inside the 3.2 s hold
            Assert.That(canvas.enabled, Is.True, "the card's canvas draws");
            var ribbon = Field<UnityEngine.UI.Image>(ledger, "ribbon");
            var name = Field<TextMeshProUGUI>(ledger, "nameText");
            var sigil = Field<UnityEngine.UI.RawImage>(ledger, "sigil");
            Assert.That(ribbon.enabled && ribbon.sprite != null, Is.True, "the vellum is there");
            Assert.That(ribbon.GetComponent<CanvasGroup>().alpha, Is.GreaterThan(0.99f), "the vellum is fully in");
            Assert.That(name.text, Is.EqualTo("THE DOOR OF THE KILN"));
            Assert.That(name.GetComponent<CanvasGroup>().alpha, Is.GreaterThan(0.99f), "the name is fully in");
            Assert.That(name.color, Is.EqualTo(PlaceLedger.IronGallDeep), "iron-gall ink");
            StringAssert.Contains("Cormorant", name.font.name);
            Assert.That(sigil.enabled && sigil.color.a > 0.9f, Is.True, "the door's sigil is inked");
            Assert.That(sigil.uvRect.width, Is.EqualTo(1f / 8f).Within(1e-5f), "one sigil of the eight");
            int gap = 0;                                                            // a real gap: no card for half a second
            for (int i = 0; i < 1500 && gap < 30; i++) { yield return null; gap = PlaceLedger.Showing == null ? gap + 1 : 0; }
            Assert.That(gap, Is.GreaterThanOrEqualTo(30), "the cards ended");
            Assert.That(canvas.enabled, Is.False, "between places nothing of the card is drawn");
        }

        /// <summary>P keeps a postcard: a real PNG lands on disk (written off the main thread), the ink mark is released.</summary>
        [UnityTest]
        public IEnumerator APostcardIsKept()
        {
            yield return Street(20f);
            yield return MenuThenWander();
            string where = null; bool done = false;
            Postcard.KeepAsync(w => { where = w; done = true; });
            for (int i = 0; i < 1200 && !done; i++) yield return null;
            Assert.That(done, Is.True, "the postcard finished");
            Assert.That(where, Is.Not.Null, "and was kept");
            string path = Postcard.LastPath;
            try
            {
                Assert.That(System.IO.File.Exists(path), Is.True, path);
                var head = new byte[8];
                using (var f = System.IO.File.OpenRead(path)) { Assert.That(f.Read(head, 0, 8), Is.EqualTo(8)); Assert.That(f.Length, Is.GreaterThan(10000)); }
                Assert.That(head[1] == 'P' && head[2] == 'N' && head[3] == 'G', Is.True, "a PNG");
            }
            finally { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }        // the test's card, not the player's
            yield return Frames(30);
            Assert.That(InkMark.Pending, Is.EqualTo(0), "the ink mark is released");
            Assert.That(Postcard.Keeping, Is.False);
        }

        /// <summary>No text in the street, the menu or its pause page is set in anything but the game's own fonts.</summary>
        [UnityTest]
        public IEnumerator EveryLiveTextIsSetInTheGamesOwnFonts()
        {
            yield return Street(36f);
            yield return MenuThenWander();
            yield return Tap(kb.escapeKey);
            for (int i = 0; i < 90 && Time.timeScale > 0f; i++) yield return null;
            yield return Frames(30);
            int n = 0;
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include))
            {
                n++;
                Assert.That(t.font, Is.Not.Null, $"{t.name} has a font");
#if UNITY_EDITOR
                string at = UnityEditor.AssetDatabase.GetAssetPath(t.font);
                Assert.That(at.StartsWith("Assets/Ochrebound/Fonts/"), Is.True, $"{t.name} is set in {t.font.name} ({at})");
#endif
                StringAssert.DoesNotContain("Liberation", t.font.name, t.name);
            }
            Assert.That(n, Is.GreaterThan(10), "the menu's and the street's texts were found");
            Assert.That(Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Include).Length, Is.EqualTo(0), "no legacy UI.Text (system font)");
            yield return Tap(kb.escapeKey);
            for (int i = 0; i < 90 && Time.timeScale < 1f; i++) yield return null;
        }

        /// <summary>Chalk-Moths: a child standing still by the Door for more than four seconds draws them down to her boots;
        /// her first step scatters them up and away. The Walled-Up Arch has its own swarm.</summary>
        [UnityTest]
        public IEnumerator ChalkMothsSettleAtStillBootsAndScatterOnTheFirstStep()
        {
            yield return Street(13.3f);
            Assert.That(GameObject.Find("Chalk-moths (the Walled-Up Arch)"), Is.Not.Null, "the arch's own swarm");
            ChalkMoths door = null;
            foreach (var m in Object.FindObjectsByType<ChalkMoths>()) if (m.SpawnArchSwarm) door = m;
            Assert.That(door, Is.Not.Null, "the Door's swarm");
            var (ishia, _) = Kids();
            for (int i = 0; i < 60 * 16 && door.Gathered < 0.99f; i++) yield return null;
            Assert.That(door.Gathered, Is.GreaterThan(0.99f), "down at the boots after standing still");
            yield return Frames(120);
            int near = 0;
            foreach (Transform t in door.transform)
                if (Mathf.Abs(t.position.x - ishia.Position.x) < 1.6f && t.position.y - ishia.Position.y < 0.6f && t.position.y > ishia.Position.y - 0.1f) near++;
            Assert.That(near, Is.GreaterThanOrEqualTo(1), "at least one moth is down by the children's boots");
            int kidOrder = ishia.Visual.GetComponent<SpriteRenderer>().sortingOrder;
            foreach (Transform t in door.transform)
                Assert.That(t.GetComponent<SpriteRenderer>().sortingOrder, Is.GreaterThan(kidOrder), "down by the boots they draw in front of the children (never hidden by their boots)");
            Press(kb.dKey, queueEventOnly: true);
            bool scattered = false;
            for (int i = 0; i < 40 && !scattered; i++) { yield return null; scattered = door.Scattering; }
            Release(kb.dKey, queueEventOnly: true);
            Assert.That(scattered, Is.True, "the first step scatters them");
            yield return Frames(60);
            Assert.That(door.Gathered, Is.LessThan(0.9f), "and they leave the boots");
        }

        /// <summary>What the street is doing, by kind: each entry a thing that moves and its state now.</summary>
        static Dictionary<string, Dictionary<Object, string>> Snapshot((PlatformerController ishia, PlatformerController kai) kids)
        {
            var d = new Dictionary<string, Dictionary<Object, string>>();
            Dictionary<Object, string> K(string k) { if (!d.TryGetValue(k, out var m)) d[k] = m = new Dictionary<Object, string>(); return m; }
            string Sr(Component c) { var sb = new System.Text.StringBuilder(); foreach (var r in c.GetComponentsInChildren<SpriteRenderer>()) sb.Append(r.enabled).Append(r.sprite != null ? r.sprite.name : "-").Append(r.transform.position.ToString("R")).Append(r.color.a.ToString("R")).Append('|'); return sb.ToString(); }
            foreach (var f in Object.FindObjectsByType<FlipbookActor>()) K("workers' flipbooks")[f] = Sr(f);
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>()) if (ps.isPlaying && ps.particleCount > 0) K("fires, sparks, smoke, motes")[ps] = ps.time.ToString("R") + "/" + ps.particleCount;
            foreach (var c in Object.FindObjectsByType<VerletCloth2D>()) { var m = c.GetComponent<MeshFilter>().sharedMesh; var v = m != null ? m.vertices : new Vector3[0]; var sb = new System.Text.StringBuilder(); for (int i = 0; i < v.Length; i += 3) sb.Append(v[i].ToString("R")); K("cloths and vines")[c] = sb.ToString(); }
            foreach (var v in Object.FindObjectsByType<VideoPlayer>()) if (v.isPlaying) K("giants")[v] = v.frame.ToString();
            foreach (var b in Object.FindObjectsByType<PigeonFlock>()) K("birds and moths")[b] = Sr(b);
            foreach (var b in Object.FindObjectsByType<KilnSwifts>()) K("birds and moths")[b] = Sr(b);
            foreach (var b in Object.FindObjectsByType<PerchedBird>()) K("birds and moths")[b] = Sr(b);
            foreach (var b in Object.FindObjectsByType<ChalkMoths>()) K("birds and moths")[b] = Sr(b);
            K("the children's idle")[kids.ishia] = Sr(kids.ishia.Visual); K("the children's idle")[kids.kai] = Sr(kids.kai.Visual);
            return d;
        }

        static Dictionary<string, int> Changed(Dictionary<string, Dictionary<Object, string>> a, Dictionary<string, Dictionary<Object, string>> b)
        {
            var n = new Dictionary<string, int>();
            foreach (var kv in a)
            {
                int c = 0;
                if (b.TryGetValue(kv.Key, out var m)) foreach (var e in kv.Value) if (e.Key != null && m.TryGetValue(e.Key, out var s2) && s2 != e.Value) c++;
                n[kv.Key] = c;
            }
            return n;
        }

        /// <summary>Everything that should move keeps moving while the children stand still (owner, 28 Nov 2026: "nothing
        /// frozen in idle, like the fires"), and the pause holds every bit of it exactly.</summary>
        [UnityTest]
        public IEnumerator TheStreetLivesInIdleAndThePauseHoldsItAll()
        {
            yield return Street(18.5f);
            yield return MenuThenWander();
            var kids = Kids();
            yield return Frames(360);                                               // past the moths' first seconds
            var a = Snapshot(kids);
            yield return Frames(180);
            var b = Snapshot(kids);
            var idle = Changed(a, b);
            var report = new System.Text.StringBuilder();
            foreach (var kv in idle) report.Append($"{kv.Key}: {kv.Value} of {a[kv.Key].Count} moved; ");
            foreach (var kind in new[] { "workers' flipbooks", "fires, sparks, smoke, motes", "birds and moths", "the children's idle" })
            {
                Assert.That(idle.ContainsKey(kind), Is.True, $"{kind} are in the street ({report})");
                Assert.That(idle[kind], Is.GreaterThan(0), $"{kind} keep moving in idle ({report})");
            }
            Assert.That(idle["the children's idle"], Is.EqualTo(2), $"both children breathe at rest ({report})");
            if (a.ContainsKey("cloths and vines")) Assert.That(idle["cloths and vines"], Is.GreaterThan(0), $"the cloths sway ({report})");
            if (a.ContainsKey("giants")) Assert.That(idle["giants"], Is.GreaterThan(0), $"the giants' clips run ({report})");
            yield return Tap(kb.escapeKey);
            for (int i = 0; i < 90 && Time.timeScale > 0f; i++) yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            yield return Frames(2);
            var p0 = Snapshot(kids);
            yield return Frames(180);
            var p1 = Snapshot(kids);
            var held = Changed(p0, p1);
            foreach (var kv in held) Assert.That(kv.Value, Is.EqualTo(0), $"the pause holds {kv.Key} still");
            yield return Tap(kb.escapeKey);
            for (int i = 0; i < 90 && Time.timeScale < 1f; i++) yield return null;
        }

        /// <summary>(1 Dec 2026) Old 25 Nov additive kiln emitters stay off (no backward white streaks over the new
        /// ChimneySmoke plumes), while KilnSwifts still knows both kiln flues and startles on a Giant's laugh, and
        /// Comma wakes on the tremor too without counting it as woken by the children.</summary>
        [UnityTest]
        public IEnumerator SeismicLaughStartlesKilnSwiftsAndWakesComma()
        {
            yield return Street(9f, scriptedTremors: true);
            yield return MenuThenWander();
            foreach (var oldName in new[] { "Kiln chimney smoke (left)", "Kiln chimney smoke (right)" })
                foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
                    if (tr.name == oldName) Assert.That(tr.gameObject.activeSelf, Is.False, $"{oldName} is switched off");

            var swifts = Object.FindAnyObjectByType<KilnSwifts>();
            var cat = Object.FindAnyObjectByType<CommaCat>();
            var se = SeismicEmpowerment.Instance;
            Assert.That(swifts, Is.Not.Null, "KilnSwifts is on the street");
            Assert.That(cat, Is.Not.Null, "Comma is on the street");
            Assert.That(se, Is.Not.Null, "SeismicEmpowerment is on the street");
            int sortiesBefore = swifts.Sorties;
            se.Feel(Titan("Orom-Bael"));
            Assert.That(swifts.Sorties, Is.GreaterThan(sortiesBefore), "the kiln-swifts lift on Beat 1");
            Assert.That(FieldLedger.HasWitnessed("laugh"), Is.True, "the Field Ledger notes the mountain's laugh");
            for (float k = 0f; k < 9f && cat.WokenByTremor == 0; k += Time.deltaTime) yield return null;
            Assert.That(cat.WokenByTremor, Is.EqualTo(1), "Comma hears the tremor and lifts her head");
            Assert.That(cat.WokenByChildren, Is.EqualTo(0), "a Giant's laugh is not counted as children waking her");
        }

        /// <summary>(1 Dec 2026) Climbing to the High Parapet and returning to the street restores ONLY what the vista
        /// hid — never re-enabling HomeArch's occluder or hidden PigeonFlock flight sprites.</summary>
        [UnityTest]
        public IEnumerator HighParapetRoundTripKeepsDisabledOccludersAndFlightPigeonsOff()
        {
            yield return Street(43.1f);
            yield return MenuThenWander();
            var path = Object.FindAnyObjectByType<DepthClimbPath>();
            var home = Object.FindAnyObjectByType<HomeArch>();
            Assert.That(path, Is.Not.Null); Assert.That(home, Is.Not.Null);
            Assert.That(home.Occluder.enabled, Is.False, "HomeArch occluder starts off on the street");
            // the street's first moments ignore input (the hand-over's quarantine), so it settles first: a W tapped inside
            // it was swallowed at real frame pacing and the climb never began (2 Dec 2026)
            for (float k = 0f; k < 2f; k += Time.unscaledDeltaTime) yield return null;
            var (ishiaW, kaiW) = Kids();
            string atW = $"at W: input blocked {PlayerInput2D.Blocked}, menu {MenuRoot.Blocking}, timeScale {Time.timeScale}, Ishia {ishiaW.Model.Phase} vx {ishiaW.Model.Velocity.X:F2} x {ishiaW.RenderPosition.x:F2}, Kai {kaiW.Model.Phase}";
            yield return Tap(kb.wKey);
            for (float k = 0f; k < 20f && (path.State != DepthClimbPath.Stage.Top || !path.Vista.Settled); k += Time.unscaledDeltaTime) yield return null;   // the walk to the stair foot, the climb, the crane: by the clock, not by frames
            var (ishiaUp, kaiUp) = Kids();
            Assert.That(path.Vista.OnParapet && path.Vista.Settled, Is.True, $"reached the High Parapet (path {path.State}, vista on {path.Vista.OnParapet} settled {path.Vista.Settled}; foot {path.FootX:F2}; Ishia {ishiaUp.Position.x:F2},{ishiaUp.Position.y:F2}; Kai {kaiUp.Position.x:F2},{kaiUp.Position.y:F2}; {atW})");
            Assert.That(FieldLedger.HasWitnessed("parapet"), Is.True, "Field Ledger notes the High Parapet");
            Assert.That(FacadeDepth.Instance, Is.Not.Null);
            for (float k = 0f; k < 1.5f && FacadeDepth.Instance.Strength > 0f; k += Time.deltaTime) yield return null;
            Assert.That(FacadeDepth.Instance.Strength, Is.EqualTo(0f), "the street's recesses ease out on the parapet (the street is hidden)");
            yield return Frames(30);
            yield return Tap(kb.sKey);
            for (float k = 0f; k < 20f && path.State != DepthClimbPath.Stage.Street; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Street), "back on the street");
            for (float k = 0f; k < 1.5f && FacadeDepth.Instance.Strength < 1f; k += Time.deltaTime) yield return null;
            Assert.That(FacadeDepth.Instance.Strength, Is.EqualTo(1f), "and back in on the street");
            Assert.That(home.Occluder.enabled, Is.False, "HomeArch occluder stays off after returning from the parapet");
            foreach (var fl in Object.FindObjectsByType<PigeonFlock>())
                if (fl.Flights != null)
                    foreach (var f in fl.Flights)
                        if (f.R != null && !f.Out) Assert.That(f.R.enabled, Is.False, $"{fl.name} hidden flight sprite stays off");
        }

        /// <summary>(1 Dec 2026) Inspecting the Walled-Up Arch with E wakes its three-beat harmonic resonance, shows the
        /// parchment margin slip, stamps the Field Ledger's Listening Stone note, and L opens/tabs/closes the Field Ledger
        /// cleanly while holding the world frozen.</summary>
        [UnityTest]
        public IEnumerator StreetInspectionAtWalledUpArchResonatesAndOpensFieldLedger()
        {
            yield return Street(59.95f);
            yield return MenuThenWander();
            var insp = StreetInspections.Instance;
            Assert.That(insp, Is.Not.Null, "StreetInspections boots on the live street");
            yield return Frames(30);
            yield return Tap(kb.eKey);
            yield return Frames(15);
            Assert.That(StreetInspections.Showing, Is.EqualTo("arch"), "E opens the Walled-Up Arch margin slip");
            Assert.That(StreetInspections.ArchResonances, Is.EqualTo(1), "the arch answers with its three-beat resonance");
            Assert.That(StreetInspections.ArchResonating, Is.True, "harmonic rings are live");
            Assert.That(FieldLedger.HasWitnessed("arch"), Is.True, "the Field Ledger stamps The Listening Stone");
            // L opens the Field Ledger directly over the paused street
            yield return Tap(kb.lKey);
            for (float k = 0f; k < 3f && !MenuRoot.LedgerOpen; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(MenuRoot.LedgerOpen, Is.True, "L opens the Field Ledger");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "the Field Ledger pauses the street");
            Assert.That(MenuRoot.Ledger.Tab, Is.EqualTo(0), "opens on Places Walked");
            yield return Tap(kb.tabKey);
            yield return Frames(6);
            Assert.That(MenuRoot.Ledger.Tab, Is.EqualTo(1), "Tab turns to Living Notes");
            yield return Tap(kb.escapeKey);
            for (float k = 0f; k < 3f && (MenuRoot.LedgerOpen || Time.timeScale < 1f); k += Time.unscaledDeltaTime) yield return null;
            Assert.That(MenuRoot.LedgerOpen, Is.False, "Esc closes the Field Ledger");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "closing the Field Ledger resumes the street");
        }

        // ------------------------------------------------------------------------------- the thimbles, every edge (3 Dec 2026)

        /// <summary>(3 Dec 2026, owner: five quick Shift presses open Windows' Sticky Keys prompt) No play key is a key
        /// Windows answers itself: Shift pressed six times stitches nothing, no action is bound to Shift or Num Lock, a saved
        /// rebinding onto Shift goes back to Q, and Q stitches.</summary>
        [UnityTest]
        public IEnumerator ShiftNeverStitchesAndNoPlayKeyIsAWindowsShortcut()
        {
            yield return Street(22f);
            yield return MenuThenWander();
            var st = StitchStep.Instance;
            for (float k = 0f; k < 0.5f; k += Time.deltaTime) yield return null;
            foreach (var a in GameControls.Map.actions)
                foreach (var b in a.bindings) Assert.That(GameControls.IsOsShortcut(b.effectivePath), Is.False, $"{a.name} is bound to {b.effectivePath}");
            int s0 = st.Stitches;
            for (int i = 0; i < 6; i++) { yield return Tap(kb.leftShiftKey); yield return null; }
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            Assert.That(st.Stitches, Is.EqualTo(s0), "Shift is not the stitch");
            GameControls.Stitch.ApplyBindingOverride(0, "<Keyboard>/leftShift");    // an older settings file's rebinding
            Assert.That(GameControls.ScrubOsShortcuts(), Is.EqualTo(1), "a binding onto Shift is scrubbed");
            Assert.That(GameControls.Stitch.bindings[0].effectivePath, Is.EqualTo("<Keyboard>/q"), "back to Q");
            yield return Tap(kb.qKey);
            for (float k = 0f; k < 0.2f; k += Time.deltaTime) yield return null;
            Assert.That(st.Stitches, Is.EqualTo(s0 + 1), "Q stitches");
        }

        /// <summary>Each press keeps the way it was made, in order: right, right, left clicked within a few frames are a
        /// stitch right, a stitch right and a stitch left (never three of the last), each no longer than Stride.</summary>
        [UnityTest]
        public IEnumerator EveryClickKeepsItsOwnWayAndItsTurn()
        {
            yield return Street(24f);
            yield return MenuThenWander();
            var (ishia, _) = Kids();
            var st = StitchStep.Instance;
            var mouse = InputSystem.AddDevice<Mouse>();
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            var cam = Camera.main;
            Vector2 At(float dx)
            {
                var p = cam.WorldToScreenPoint(new Vector3(ishia.RenderPosition.x + dx, ishia.RenderPosition.y + 0.7f, 0f));
                return new Vector2(p.x, p.y);
            }
            var travels = new List<Vector2>(); int seen = st.Stitches;
            foreach (float dx in new[] { 3f, 3f, -3f })
            {
                Set(mouse.position, At(dx), queueEventOnly: true); yield return null;
                Press(mouse.leftButton, queueEventOnly: true); yield return null;
                if (st.Stitches != seen) { seen = st.Stitches; travels.Add(st.LastTravel); }
                Release(mouse.leftButton, queueEventOnly: true); yield return null;
                if (st.Stitches != seen) { seen = st.Stitches; travels.Add(st.LastTravel); }
            }
            for (float k = 0f; k < 2f && travels.Count < 3; k += Time.deltaTime)
            {
                yield return null;
                if (st.Stitches != seen) { seen = st.Stitches; travels.Add(st.LastTravel); }
            }
            Assert.That(travels.Count, Is.EqualTo(3), $"three clicks, three stitches (coalesced {st.Coalesced}, refused {st.Refused})");
            Assert.That(travels[0].x, Is.GreaterThan(0.5f), "right"); Assert.That(travels[1].x, Is.GreaterThan(0.5f), "right");
            Assert.That(travels[2].x, Is.LessThan(-0.5f), "then left, in its turn");
            foreach (var t in travels) Assert.That(Mathf.Abs(t.x), Is.LessThanOrEqualTo(st.Stride + 1e-3f), "never longer than a stitch");
        }

        /// <summary>(3 Dec 2026, owner: "even if the player clicks teleport every millisecond ... it must never break"; then
        /// "resolve the teleport IMMEDIATELY on that exact click frame ... clicks never pile up or fire late") A flood: first Q
        /// and a click in the same frames (two devices, one press), then a press every frame, the way reversed every half
        /// second, jumps among them; four seconds. Every press stitches on its own frame or is refused at a wall; every
        /// frame both bodies are finite and never in a wall, and no stitch is longer than Stride. Nothing logs a warning or an
        /// error, nothing stitches after the presses stop, and once the last stitch settles both drawings, scarves and shadows
        /// are whole and exactly as before, Kai keeps his side of her, and they walk and jump as ever. Once the presses chain,
        /// both children are drawn whole on every frame and no cloud of block grain is left standing (owner, 3 Dec 2026).</summary>
        [UnityTest]
        public IEnumerator AFloodOfPressesNeverBreaksThem()
        {
            yield return Street(30f);
            yield return MenuThenWander();
            var (ishia, kai) = Kids();
            var st = StitchStep.Instance;
            var mouse = InputSystem.AddDevice<Mouse>();
            var cam = Camera.main;
            var isr = ishia.GetComponent<CharacterAnimationDriver>().Sprite; var ksr = kai.GetComponent<CharacterAnimationDriver>().Sprite;
            var iMat = isr.sharedMaterial; var kMat = ksr.sharedMaterial; var iCol = isr.color; var kCol = ksr.color;
            var bad = new List<string>();
            void Hook(string msg, string trace, LogType type) { if (type != LogType.Log) bad.Add($"{type}: {msg}"); }
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            int s0 = st.Stitches, d0 = st.Coalesced, r0 = st.Refused, atRelease = 0; float longest = 0f, tail = 0f; int lastSeen = st.Stitches;
            Application.logMessageReceived += Hook;
            try
            {
                int f = 0; bool popLast = false;
                for (float t = 0f; t < 4f; t += Time.deltaTime, f++)
                {
                    bool same = t < 1.5f;                                        // phase 1: Q and a click in the same frame
                    float side = ((int)(t / 0.5f) % 2 == 0) ? 3f : -3f;            // the click's way flips every half second
                    var at = cam.WorldToScreenPoint(new Vector3(ishia.RenderPosition.x + side, ishia.RenderPosition.y + 0.7f, 0f));
                    Set(mouse.position, new Vector2(at.x, at.y), queueEventOnly: true);
                    if (same)
                    {
                        if (f % 2 == 0) { Press(kb.qKey, queueEventOnly: true); Press(mouse.leftButton, queueEventOnly: true); }
                        else { Release(kb.qKey, queueEventOnly: true); Release(mouse.leftButton, queueEventOnly: true); }
                    }
                    else
                    {   // phase 2: a press every frame (Q on one, a click on the next), a jump now and then on the keyboard's free frames
                        if (f % 4 == 0) Press(kb.qKey, queueEventOnly: true);
                        else if (f % 4 == 2) Release(kb.qKey, queueEventOnly: true);
                        else if (f % 24 == 1) Press(kb.spaceKey, queueEventOnly: true);
                        else if (f % 24 == 3) Release(kb.spaceKey, queueEventOnly: true);
                        if (f % 2 == 1) Press(mouse.leftButton, queueEventOnly: true); else Release(mouse.leftButton, queueEventOnly: true);
                    }
                    yield return null;
                    Assert.That(float.IsNaN(ishia.Position.x) || float.IsNaN(ishia.Position.y) || float.IsNaN(kai.Position.x) || float.IsNaN(kai.Position.y), Is.False, $"finite at {t:0.00} s");
                    Assert.That(ishia.Embedded(ishia.Position), Is.False, $"Ishia never in a wall ({ishia.Position}, {t:0.00} s)");
                    Assert.That(kai.Embedded(kai.Position), Is.False, $"Kai never in a wall ({kai.Position}, {t:0.00} s)");
                    // (3 Dec 2026, owner: rapid presses must never show broken bodies; 4 Dec: the cells replaced) from the
                    // flood's first frame both children are drawn whole every frame (never hidden, never in pieces), the
                    // husks and seams stay within their pools, and no two impact frames come one after the other
                    Assert.That(isr.forceRenderingOff || ksr.forceRenderingOff || isr.color.a < 1f || ksr.color.a < 1f, Is.False, $"both drawn whole in a chain ({t:0.00} s)");
                    Assert.That(st.IshiaInk.HusksShown <= StitchInk.Husks && st.KaiInk.HusksShown <= StitchInk.Husks
                                && st.IshiaInk.SeamsShown <= StitchInk.Seams && st.KaiInk.SeamsShown <= StitchInk.Seams, Is.True, $"never more husks or seams than the pools hold ({t:0.00} s)");
                    Assert.That(st.IshiaInk.PopShown && popLast, Is.False, $"never two impact frames in a row ({t:0.00} s)");
                    popLast = st.IshiaInk.PopShown;
                    if (st.Stitches != lastSeen) { lastSeen = st.Stitches; longest = Mathf.Max(longest, Mathf.Abs(st.LastTravel.x)); Assert.That(st.LastLatencyFrames, Is.EqualTo(0), "on the press's own frame"); }
                }
                Release(kb.qKey, queueEventOnly: true); yield return null;
                Release(mouse.leftButton, queueEventOnly: true); Release(kb.spaceKey, queueEventOnly: true);
                // no press waits: only the last stitch's cells settle, and nothing stitches after the presses stop
                atRelease = st.Stitches;
                for (tail = 0f; tail < 4f && (st.IshiaInk.Active || st.KaiInk.Active); tail += Time.deltaTime) yield return null;
                for (float k = 0f; k < 0.3f; k += Time.deltaTime) yield return null;
            }
            finally { Application.logMessageReceived -= Hook; }
            Assert.That(st.Stitches, Is.EqualTo(atRelease), "nothing fired after the presses stopped");
            Assert.That(tail, Is.LessThanOrEqualTo(0.6f), $"the last stitch settles at once ({tail:0.00} s)");
            int made = st.Stitches - s0;
            Assert.That(made, Is.GreaterThanOrEqualTo(40), $"every press stitched at once ({made} stitches, refused at walls {st.Refused - r0})");
            Assert.That(st.Coalesced, Is.GreaterThan(d0), "two devices pressing in one frame are one press");
            Assert.That(st.IshiaInk.Begun, Is.GreaterThanOrEqualTo(made), "every stitch left its husk and seam");
            Assert.That(longest, Is.LessThanOrEqualTo(st.Stride + 1e-3f), "no stitch longer than Stride");
            Assert.That(bad, Is.Empty, "no warning or error in the flood: " + string.Join(" | ", bad));
            Assert.That(st.IshiaInk.Active || st.KaiInk.Active, Is.False, "no stitch still drawing");
            Assert.That(isr.forceRenderingOff || ksr.forceRenderingOff, Is.False, "both drawings whole");
            Assert.That(st.IshiaInk.Stretch == Vector2.one && st.KaiInk.Stretch == Vector2.one, Is.True, "both drawings at rest");
            Assert.That(isr.sharedMaterial == iMat && ksr.sharedMaterial == kMat && isr.color == iCol && ksr.color == kCol, Is.True, "their paint exactly as before");
            foreach (var sc in Object.FindObjectsByType<ScarfRibbon>())
            {
                var mr = sc.GetComponent<MeshRenderer>();
                if (mr != null) Assert.That(mr.forceRenderingOff, Is.False, $"{sc.name} shown");
            }
            foreach (var gs in new[] { ishia.GetComponentInChildren<GroundShadow>(true), kai.GetComponentInChildren<GroundShadow>(true) })
                if (gs != null) Assert.That(gs.Fade, Is.EqualTo(1f), "the shadow under the feet whole");
            Assert.That(Mathf.Abs(ishia.Position.x - kai.Position.x), Is.GreaterThanOrEqualTo(0.8f), "Kai beside her, not in her");
            float xw = ishia.Position.x;
            Press(kb.dKey, queueEventOnly: true);
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            Release(kb.dKey, queueEventOnly: true);
            Assert.That(Mathf.Abs(ishia.Position.x - xw), Is.GreaterThan(0.4f), "and she walks as ever");
            yield return Frames(20);
            yield return Tap(kb.spaceKey);
            bool rose = false;
            for (float k = 0f; k < 0.5f && !rose; k += Time.deltaTime) { yield return null; rose = ishia.Model.Velocity.Y > 0.5f; }
            Assert.That(rose, Is.True, "and jumps");
        }

        /// <summary>A stitch from the air: near the top of a jump she is set down on the stone under the landing, her fall
        /// cancelled, drawn whole again on the ground, never left in a jump drawing.</summary>
        [UnityTest]
        public IEnumerator AStitchFromTheAirLandsThemOnStone()
        {
            yield return Street(24f);
            yield return MenuThenWander();
            var (ishia, kai) = Kids();
            var st = StitchStep.Instance;
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            Press(kb.spaceKey, queueEventOnly: true);
            for (float k = 0f; k < 1f && ishia.Model.Phase == MovePhase.Grounded; k += Time.deltaTime) yield return null;
            for (float k = 0f; k < 0.18f; k += Time.deltaTime) yield return null;
            Release(kb.spaceKey, queueEventOnly: true); yield return null;
            float above = ishia.Position.y - Ground(ishia.Position.x, ishia);
            Assert.That(above, Is.GreaterThan(0.25f), "in the air");
            int s0 = st.Stitches;
            yield return Tap(kb.qKey);
            Assert.That(st.Stitches, Is.EqualTo(s0 + 1), "a stitch from the air");
            Assert.That(ishia.Position.y - Ground(ishia.Position.x, ishia), Is.InRange(-0.02f, 0.06f), "set down on the stone");
            Assert.That(ishia.Model.Velocity.Y, Is.LessThanOrEqualTo(0.01f), "the jump's rise is not carried on");
            for (float k = 0f; k < 0.8f; k += Time.deltaTime) yield return null;
            Assert.That(ishia.Model.Phase, Is.EqualTo(MovePhase.Grounded), "standing");
            var drv = ishia.GetComponent<CharacterAnimationDriver>();
            Assert.That(drv.Sprite.forceRenderingOff, Is.False, "whole");
            Assert.That(drv.Sprite.color.a, Is.EqualTo(1f), "her own alpha back exactly");
            Assert.That(drv.Mode, Does.Not.Contain("jump").And.Not.Contain("fall").And.Not.Contain("air"), $"not left in a jump drawing ({drv.Mode})");
            Assert.That(ishia.Embedded(ishia.Position) || kai.Embedded(kai.Position), Is.False);
        }

        /// <summary>A stitch while they rest (R) or call to the street (C): the press is not refused; the rest unwinds to
        /// side-on as a walk would unwind it, the beckon ends, and the stitch goes the moment they are free; nothing of
        /// either is left holding them (no held stick, no forced drawing, the gestures unwound).</summary>
        [UnityTest]
        public IEnumerator AStitchDuringARestOrABeckonEndsItAndGoes()
        {
            yield return Street(26f);
            yield return MenuThenWander();
            var (ishia, kai) = Kids();
            var st = StitchStep.Instance;
            Assert.That(StreetExpression.Instance, Is.Not.Null, "the street's R and C are on");
            var idrv = ishia.GetComponent<CharacterAnimationDriver>();
            for (float k = 0f; k < 0.8f; k += Time.deltaTime) yield return null;
            yield return Tap(kb.rKey);
            for (float k = 0f; k < 1.5f && !StreetExpression.Resting; k += Time.deltaTime) yield return null;
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            Assert.That(StreetExpression.Resting, Is.True, "resting, gazing over the quarter");
            int s0 = st.Stitches;
            yield return Tap(kb.qKey);
            for (float k = 0f; k < 1.2f && st.Stitches == s0; k += Time.deltaTime) yield return null;
            Assert.That(st.Stitches, Is.EqualTo(s0 + 1), $"the press during the rest became a stitch (refused {st.Refused})");
            Assert.That(StreetExpression.Resting, Is.False, "the rest is over");
            Assert.That(ishia.HoldMove, Is.False, "nothing holds her stick");
            Assert.That(idrv.ForceClip, Is.Null, "no drawing forced on her");
            for (float k = 0f; k < 2.8f; k += Time.deltaTime) yield return null;   // the beckon's cooldown and the stitch settle
            yield return Tap(kb.cKey);
            for (float k = 0f; k < 0.3f; k += Time.deltaTime) yield return null;
            Assert.That(StreetExpression.Busy, Is.True, "calling to the street");
            int s1 = st.Stitches;
            yield return Tap(kb.qKey);
            for (float k = 0f; k < 0.8f && st.Stitches == s1; k += Time.deltaTime) yield return null;
            Assert.That(st.Stitches, Is.EqualTo(s1 + 1), "the press during the beckon became a stitch");
            Assert.That(StreetExpression.Busy, Is.False, "the beckon is over");
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            Assert.That(idrv.Gesturing, Is.False, "her gesture unwound");
            Assert.That(kai.GetComponent<CharacterAnimationDriver>().Gesturing, Is.False, "his too");
        }

        /// <summary>(3 Dec 2026, owner: the stitch in every state, "talking" included) Standing still, Ishia turns back and
        /// talks with her hands while Kai listens (SiblingDirector's "talk" beat). A press then stitches on its own frame and
        /// ends the beat on that frame: both drawings back on the standing pose, nothing holding her stick, and Kai's part,
        /// not yet begun when the press came, never begins (he would nod at no one). Twice: before his part, and mid-beat.</summary>
        [UnityTest]
        public IEnumerator TalkingBetweenThemEndsOnTheStitchFrame()
        {
            yield return Street(26f);
            yield return MenuThenWander();
            var (ishia, kai) = Kids();
            var st = StitchStep.Instance;
            var sd = SiblingDirector.Instance;
            Assert.That(sd, Is.Not.Null, "the siblings' beats are on in the street");
            var idrv = ishia.GetComponent<CharacterAnimationDriver>();
            var kdrv = kai.GetComponent<CharacterAnimationDriver>();
            for (int round = 0; round < 2; round++)
            {
                bool began = false;
                for (float k = 0f; k < 6f && !began; k += Time.deltaTime)
                {
                    if (sd.CurrentBeat == null && !idrv.Gesturing && !kdrv.Gesturing) began = sd.Play("talk");
                    yield return null;
                }
                Assert.That(began, Is.True, $"round {round}: Kai stood a step behind her and the talk began");
                for (float k = 0f; k < 0.5f && !idrv.Gesturing; k += Time.deltaTime) yield return null;
                Assert.That(idrv.Gesturing, Is.True, $"round {round}: she is talking with her hands");
                if (round == 1)
                {
                    for (float k = 0f; k < 1f && !kdrv.Gesturing; k += Time.deltaTime) yield return null;
                    Assert.That(kdrv.Gesturing, Is.True, "round 1: he is listening");
                }
                else Assert.That(kdrv.Gesturing, Is.False, "round 0: his part has not begun yet");
                int s0 = st.Stitches, r0 = st.Refused;
                Press(kb.qKey, queueEventOnly: true); yield return null;
                Assert.That(st.Stitches + st.Refused, Is.EqualTo(s0 + r0 + 1), $"round {round}: the press acted on its own frame");
                Assert.That(st.Stitches, Is.EqualTo(s0 + 1), $"round {round}: and stitched (refused {st.Refused - r0})");
                Assert.That(sd.CurrentBeat, Is.Null, $"round {round}: the beat ended on the press frame");
                Assert.That(idrv.Gesturing, Is.False, $"round {round}: her hands are down on the press frame");
                Assert.That(kdrv.Gesturing, Is.False, $"round {round}: his part ended (or never began) on the press frame");
                Assert.That(ishia.HoldMove, Is.False, $"round {round}: nothing holds her stick");
                Release(kb.qKey, queueEventOnly: true); yield return null;
                for (float k = 0f; k < 0.6f; k += Time.deltaTime)
                {
                    Assert.That(kdrv.Gesturing && sd.CurrentBeat == null, Is.False, $"round {round}: Kai never starts listening to no one ({k:0.00} s)");
                    yield return null;
                }
                for (float k = 0f; k < 1.2f; k += Time.deltaTime) yield return null;      // the stitch settles, Kai comes alongside
            }
        }

        /// <summary>(3 Dec 2026) The painted recesses: every listed crop bound to its plate, the shaders given the street's
        /// lens with the tier's steps at full strength, and only the recesses move: rendered with the relief on and off in the
        /// same frame, every pixel that differs lies inside a crop's own rectangle on its plate, and the Door's does differ.</summary>
        [UnityTest]
        public IEnumerator OnlyTheRecessesMoveAndTheWallsStayPut()
        {
            yield return Street(10.6f);
            var fd = FacadeDepth.Instance;
            Assert.That(fd, Is.Not.Null, "the recesses are on in the street");
            Assert.That(fd.PlatesListed, Is.GreaterThanOrEqualTo(4)); Assert.That(fd.PlatesBound, Is.EqualTo(fd.PlatesListed), "every crop found its plate");
            Assert.That(fd.Pockets, Is.GreaterThanOrEqualTo(4));
            for (float k = 0f; k < 1.5f && fd.Strength < 1f; k += Time.deltaTime) yield return null;
            Assert.That(fd.Strength, Is.EqualTo(1f));
            var tier = PerformanceGovernor.StoodDown ? QualityTier.PainterlyHigh : PerformanceGovernor.ActiveTier;
            var eye = Shader.GetGlobalVector(FacadeDepth.EyeId);
            Assert.That(eye.y, Is.EqualTo(FacadeDepth.StepsFor(tier)), "the tier's march steps");
            Assert.That(eye.x, Is.EqualTo(FacadeDepth.DepthRatio / Mathf.Max(0.5f, 1f - CameraBreath.Dolly)).Within(1e-4f), "the street's lens");
            yield return new WaitForEndOfFrame();
            var cam = Camera.main;
            const int W = 960, H = 540;
            var rt = new RenderTexture(W, H, 24);
            Texture2D Grab(Vector4 e)
            {
                Shader.SetGlobalVector(FacadeDepth.EyeId, e);
                var keep = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = keep;
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply();
                RenderTexture.active = prev; return t;
            }
            var on = Grab(fd.Eye); var off = Grab(Vector4.zero);
            Shader.SetGlobalVector(FacadeDepth.EyeId, fd.Eye);
            var rects = new List<Rect>(); Rect door = default;
            foreach (var b in fd.Bindings)
            {
                var bb = b.Renderer.bounds;
                Vector3 lo = cam.WorldToViewportPoint(new Vector3(bb.min.x + b.Rect.x * bb.size.x, bb.min.y + b.Rect.y * bb.size.y, 0f));
                Vector3 hi = cam.WorldToViewportPoint(new Vector3(bb.min.x + b.Rect.z * bb.size.x, bb.min.y + b.Rect.w * bb.size.y, 0f));
                var r = Rect.MinMaxRect(lo.x * W - 3, lo.y * H - 3, hi.x * W + 3, hi.y * H + 3);
                rects.Add(r);
                if (b.Plate == "L4") door = r;
            }
            var a = on.GetPixels32(); var c = off.GetPixels32();
            int outside = 0, inDoor = 0; string firstOut = "";
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = a[y * W + x]; var q = c[y * W + x];
                    if (Mathf.Abs(p.r - q.r) <= 2 && Mathf.Abs(p.g - q.g) <= 2 && Mathf.Abs(p.b - q.b) <= 2) continue;
                    bool inside = false;
                    foreach (var r in rects) if (r.Contains(new Vector2(x + 0.5f, y + 0.5f))) { inside = true; break; }
                    if (!inside) { if (outside == 0) firstOut = $"({x},{y})"; outside++; }
                    if (door.Contains(new Vector2(x + 0.5f, y + 0.5f))) inDoor++;
                }
            Object.Destroy(on); Object.Destroy(off); rt.Release(); Object.Destroy(rt);
            Assert.That(outside, Is.EqualTo(0), $"a wall moved: {outside} px outside every crop, first at {firstOut}");
            Assert.That(inDoor, Is.GreaterThan(40), "the Door stands back in its pillar");
        }

        [UnityTest]
        public IEnumerator RebindingStitchKeyMovesStitchAndUpdatesGlyphs()
        {
            yield return Street(10f);
            var ishia = Session.Lead();
            Assert.That(ishia, Is.Not.Null);
            yield return Frames(6);

            int govBefore = PerformanceGovernor.SettingsApplies;
            var stitchRow = GameControls.FindRow("stitch");
            var interactRow = GameControls.FindRow("interact");
            Assert.That(GameControls.TryBind(stitchRow, "<Keyboard>/f", out _, out _), Is.True);
            Assert.That(GameControls.TryBind(interactRow, "<Keyboard>/j", out _, out _), Is.True);
            string customJson = GameControls.SaveOverrides();
            SettingsService.Preview(s => s.Bindings = customJson);

            Assert.That(SettingsService.LastApplied, Is.EqualTo(Ochrebound.Core.Settings.SettingsDomain.Controls),
                "rebinding keys must only fire SettingsDomain.Controls");
            Assert.That(PerformanceGovernor.SettingsApplies, Is.EqualTo(govBefore),
                "rebinding keys must never re-resolve PerformanceGovernor");

            // World inspection cue glyphs update live to "J"
            var insp = Object.FindAnyObjectByType<StreetInspections>();
            if (insp != null && insp.Sites.Count > 0 && insp.Sites[0].Cue != null)
                Assert.That(insp.Sites[0].Cue.text, Is.EqualTo("J"), "inspection world glyph updates to rebound Interact key");

            // Old Q key no longer triggers stitch
            float x0 = ishia.Position.x;
            yield return Tap(kb.qKey);
            yield return Frames(4);
            Assert.That(Mathf.Abs(ishia.Position.x - x0), Is.LessThan(0.15f), "old Q key must not trigger stitch after rebinding to F");

            // New F key triggers stitch on its own frame
            float x1 = ishia.Position.x;
            yield return Tap(kb.fKey);
            yield return Frames(4);
            Assert.That(Mathf.Abs(ishia.Position.x - x1), Is.GreaterThan(1.2f), "rebound F key must trigger stitch immediately");

            // Revert restores Q and world glyph E
            SettingsService.Revert();
            Assert.That(GameControls.KeyShort("stitch"), Is.EqualTo("Q"));
            Assert.That(GameControls.KeyShort("interact"), Is.EqualTo("E"));
            if (insp != null && insp.Sites.Count > 0 && insp.Sites[0].Cue != null)
                Assert.That(insp.Sites[0].Cue.text, Is.EqualTo("E"), "reverting restores inspection world glyph back to E");
        }

        /// <summary>Night of the Basin (5 Dec 2026, owner: "a completely alive ... nocturnal world"): H into Night eases the
        /// whole street there (no jump); the workers go home behind their empty stalls; every giant turns to its own night
        /// loop at the end of what it was doing and nobody laughs under the curfew; W at the laundry arch opens the room's
        /// NIGHT films and S brings them out; quick Q still stitches on the press's frame; H on to the afternoon brings the
        /// day back whole, every night weight at exactly 0.</summary>
        [UnityTest]
        public IEnumerator NightFallsOnTheWholeStreetAndTheDayComesBackWhole()
        {
            yield return Street(16.8f);
            yield return MenuThenWander();
            var night = NightOfTheBasin.Instance; var sl = SceneLighting.Instance;
            Assert.That(night, Is.Not.Null, "the night is built into the street");
            Assert.That(sl.NightWeight, Is.EqualTo(0f), "by day the night weighs nothing");
            Assert.That(night.Retire.Length, Is.EqualTo(10), "ten workers can go home");
            foreach (var fa in night.Retire) Assert.That(fa.NightHide, Is.EqualTo(0f), $"{fa.name} at work by day");
            SettingsService.Preview(s => s.SunHour = GameSettings.SunOvercast);
            yield return Frames(60);
            yield return Tap(kb.hKey);
            Assert.That(SettingsService.Current.SunHour, Is.EqualTo(GameSettings.SunNight), "H after Silver Overcast is Night");
            float prev = sl.NightWeight, biggest = 0f;
            for (int i = 0; i < 300 && sl.NightWeight < 0.999f; i++) { yield return null; biggest = Mathf.Max(biggest, sl.NightWeight - prev); prev = sl.NightWeight; }
            Assert.That(sl.NightWeight, Is.GreaterThanOrEqualTo(0.999f), "night has fallen");
            Assert.That(biggest, Is.LessThan(0.2f), "eased: no frame jumps the night more than a fifth");
            Assert.That(GiantDirector.Curfew, Is.True);
            Assert.That(Shader.GetGlobalFloat("_OchreNight"), Is.GreaterThan(0.99f), "every lit shader sees the night");
            int retired = 0;
            for (int i = 0; i < night.Retire.Length; i++)
            {
                Assert.That(night.RetireNight[i], Is.Not.Null, $"{night.Retire[i].name} has an empty night stall under full curfew");
                Assert.That(night.Retire[i].NightHide, Is.GreaterThan(0.99f), $"{night.Retire[i].name} has gone home");
                Assert.That(night.RetireNight[i].enabled && night.RetireNight[i].color.a > 0.99f, Is.True, $"{night.Retire[i].name}'s empty stall is drawn");
                retired++;
            }
            Assert.That(retired, Is.EqualTo(10), "all ten daytime street workers retire indoors under curfew");
            // the street's lit windows (10 Dec 2026): every window on its painted opening, lit in its own shape
            Assert.That(night.AddedWindows, Is.EqualTo(6), "the six windows the bake left dark are lit");
            Assert.That(night.ShapedWindows, Is.EqualTo(19), "all nineteen windows lit through their painted openings (NightPane), not as rectangles");
            // the quarter's night, house by house (10 Dec 2026, TownNight): a household behind every lit window, every lamp lit
            // as the night falls (the potters still in their shop), and the town's own night running on from nine
            Assert.That(night.HouseholdCount, Is.EqualTo(19), "a household behind every lit window but the banked oven");
            Assert.That(night.TownClock, Is.Not.Empty, "the town's night keeps an hour");
            Assert.That(night.HouseholdsLit, Is.GreaterThanOrEqualTo(17), $"the lamps are lit as the night falls ({night.TownClock})");
            // the giants: each turns to its night loop where its day loop ends, and nobody laughs under the curfew
            var giants = Object.FindObjectsByType<GiantActor>(FindObjectsSortMode.None);
            Assert.That(giants.Length, Is.EqualTo(4), "the King, the Queen, Orom-Bael and Ashkar-Dun");
            int laughsAtNight = 0;
            System.Action<GiantActor, Transform> onLaugh = (g, t) => { if (GiantDirector.Curfew) laughsAtNight++; };
            GiantDirector.LaughBegan += onLaugh;
            for (float k = 0f; k < 45f && !System.Array.TrueForAll(giants, g => g.IsNight(g.Current)); k += Time.deltaTime) yield return null;
            foreach (var g in giants) Assert.That(g.IsNight(g.Current), Is.True, $"{g.DisplayName} keeps its night loop ({g.Loops[g.Current].Key})");
            // round 2: tonight's moon in the sky, the lanterns carrying further, the night's small lives in the street
            if (night.MoonLit > 0.03f) Assert.That(night.Moon.enabled && night.Moon.color.a > 0.9f, Is.True, "tonight's moon is in the sky");
            // the lamplighter lights the lamps in view one by one (8 Dec 2026): wait for his round to end
            for (float k = 0f; k < 8f && night.LampRoundRunning; k += Time.deltaTime) yield return null;
            Assert.That(night.LampRoundRunning, Is.False, "the lamplighter's round ends within a few seconds");
            int nightfall = Ochrebound.Core.World.TownNight.Evening(Ochrebound.Core.World.TownNight.Nightfall);
            for (float k = 0f; k < 3f && Ochrebound.Core.World.TownNight.Evening(night.TownMinute) <= nightfall; k += Time.deltaTime) yield return null;
            Assert.That(Ochrebound.Core.World.TownNight.Evening(night.TownMinute), Is.GreaterThan(nightfall),
                        $"the town's night runs on while they stand in it ({night.TownClock})");
            var flames = System.Array.FindAll(Object.FindObjectsByType<LightFlicker>(FindObjectsSortMode.None), f => f.name == "Lantern flame");
            Assert.That(flames.Length, Is.GreaterThanOrEqualTo(4), "the street's lanterns");
            foreach (var lf in flames) Assert.That(lf.NightGain, Is.GreaterThan(1.5f), $"{lf.transform.parent.name} carries further at night");
            Assert.That(NightCreatures.Instance, Is.Not.Null, "the night's cats and wardens");
            Assert.That(SurveyLantern.Instance, Is.Not.Null, "the Giant Survey Lantern");
            Assert.That(NightCreatures.Instance.Flies.Length, Is.GreaterThanOrEqualTo(8), "fireflies in the greenery");
            // Comma sleeps by the warm kiln at night: the press's stack is hers by day only
            Assert.That(night.CommaNight != null && night.CommaNight.enabled && night.CommaNight.color.a > 0.99f, Is.True, "Comma asleep on the Door of the Kiln's step");
            foreach (var c in night.CommaDay) Assert.That(c.enabled, Is.False, "the press's stack without her at night");
            Assert.That(CommaCat.Current, Is.SameAs(night.CommaNight.GetComponent<CommaCat>()), "the street's Comma now is the one by the kiln");
            Assert.That(Shader.GetGlobalVector("_OchreNightAirY").z, Is.EqualTo(1f), "the night air is the night sky's own colour");
            // the daylight sky painted inside the trees and the ironwork is taken out at night (round 6): each plate reads
            // its night paint (WorldLit swaps it in by the night's weight; _OchreNight 0 by day, checked below)
            Assert.That(night.PlateSkies.Length, Is.EqualTo(5), "the fig (two plates), the stair tree (two plates and its crown), the bracket and the vines");
            var skyBlock = new MaterialPropertyBlock();
            foreach (var ps in night.PlateSkies)
            {
                ps.Plate.GetPropertyBlock(skyBlock);
                Assert.That(skyBlock.GetTexture("_NightTex"), Is.SameAs(ps.Atlas), $"{ps.Plate.name} reads its night paint");
                var c0 = skyBlock.GetVector("_NightCut0");
                Assert.That(c0.z > c0.x && c0.w > c0.y, Is.True, $"{ps.Plate.name} has its first box");
            }
            if (StreetInspections.Instance != null)
                foreach (var site in StreetInspections.Instance.Sites)
                    Assert.That(string.IsNullOrEmpty(site.NightNote), Is.False, $"{site.Title} has its own night note");
            // home at night: W under the arch, the room's own night films, S out again
            var home = HomeArch.Instance; var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(home.CentreX, Ground(home.CentreX, ishia)));
            kai.Teleport(new Vector2(home.CentreX - 1.2f, Ground(home.CentreX - 1.2f, kai)));
            yield return Frames(40);
            yield return Tap(kb.wKey);
            for (int i = 0; i < 900 && home.State != HomeArch.Stage.Inside; i++) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Inside), "W took them home at night too");
            var film = HomeFilm.Instance;
            Assert.That(film.NightVisit, Is.True, "a visit begun at night plays the room at night");
            for (float k = 0f; k < 12f && film.Visible < 0.999f; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(film.Visible, Is.GreaterThanOrEqualTo(0.999f), "the night room is up over the street");
            Assert.That(film.CurrentRest, Is.GreaterThanOrEqualTo(0), "one of the night's room films plays");
            for (int i = 0; i < 300 && !home.GlyphS.enabled; i++) yield return null;
            yield return Tap(kb.sKey);
            for (float k = 0f; k < 25f && home.State != HomeArch.Stage.Street; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(home.State, Is.EqualTo(HomeArch.Stage.Street), "S brought them back to the night street");
            Assert.That(film.Visible, Is.EqualTo(0f));
            yield return Frames(30);
            // quick Q at night: every press a stitch, on its own frame
            var st = StitchStep.Instance; (ishia, kai) = Kids();
            Press(kb.dKey, queueEventOnly: true);
            for (float k = 0f; k < 0.4f; k += Time.deltaTime) yield return null;
            int s0 = st.Stitches;
            for (int i = 0; i < 3; i++) { yield return Tap(kb.qKey); yield return null; }
            for (float k = 0f; k < 1.6f; k += Time.deltaTime) yield return null;
            Release(kb.dKey, queueEventOnly: true);
            Assert.That(st.Stitches, Is.EqualTo(s0 + 3), "three quick presses, three stitches, at night");
            Assert.That(st.LastLatencyFrames, Is.EqualTo(0), "on the frame of the press");
            Assert.That(ishia.Embedded(ishia.Position) || kai.Embedded(kai.Position), Is.False);
            // H on: the afternoon, the day back whole
            yield return Tap(kb.hKey);
            Assert.That(SettingsService.Current.SunHour, Is.EqualTo(GameSettings.SunAfternoon), "H after Night is the afternoon again");
            for (int i = 0; i < 400 && sl.NightWeight > 0f; i++) yield return null;
            Assert.That(sl.NightWeight, Is.EqualTo(0f), "the night is gone, exactly");
            yield return Frames(3);      // the street's night (NightOfTheBasin) reads the light's weight in its own LateUpdate
            Assert.That(Shader.GetGlobalFloat("_OchreNight"), Is.EqualTo(0f), "the day's shaders are the day's exactly");
            Assert.That(GiantDirector.Curfew, Is.False);
            foreach (var fa in night.Retire)
            {
                Assert.That(fa.NightHide, Is.EqualTo(0f), $"{fa.name} back at work");
                var still = fa.transform.Find("Still");
                if (still != null) Assert.That(still.GetComponent<SpriteRenderer>().color.a, Is.GreaterThan(0.99f), $"{fa.name}'s drawing whole");
            }
            foreach (var n in night.RetireNight) if (n != null) Assert.That(n.enabled, Is.False, "the empty stalls are put away");
            foreach (var lf in flames) Assert.That(lf.NightGain, Is.EqualTo(1f), "the lanterns burn the day's light exactly");
            foreach (var e in NightCreatures.Instance.CatEyes) Assert.That(e.enabled, Is.False, "no eyes in the dark by day");
            foreach (var w in NightCreatures.Instance.Wardens) Assert.That(w.enabled, Is.False, "the night watch has left the aqueduct");
            Assert.That(SurveyLantern.Instance.LightOn || SurveyLantern.Instance.Shaft.enabled, Is.False, "no survey lantern by day");
            Assert.That(Shader.GetGlobalVector("_OchreMoonWorld").z, Is.EqualTo(0f), "no moon hides a star by day");
            Assert.That(Shader.GetGlobalVector("_OchreNightAirY").z, Is.EqualTo(0f), "by day the far air is the hour's own haze");
            foreach (var f in NightCreatures.Instance.Flies) Assert.That(f.enabled, Is.False, "no fireflies in the day");
            Assert.That(night.CommaNight.enabled, Is.False, "by day Comma is not by the kiln");
            foreach (var c in night.CommaDay) Assert.That(c.enabled && c.color.a > 0.99f, Is.True, "by day she sleeps on the press's stack again");
            Assert.That(CommaCat.Current, Is.SameAs(CommaCat.Day), "the street's Comma by day is the press's");
            for (float k = 0f; k < 2.5f; k += Time.unscaledDeltaTime) yield return null;
            if (Ochrebound.Game.Audio.WorldSoundscape.Instance != null)
                Assert.That(Ochrebound.Game.Audio.WorldSoundscape.Instance.NightBedVolume, Is.LessThan(0.002f), "the night's air has gone with it");
            GiantDirector.LaughBegan -= onLaugh;
            Assert.That(laughsAtNight, Is.EqualTo(0), "nobody began to laugh under the curfew");
        }

        /// <summary>8 Dec 2026: the hour as it is outside (the player's own clock picks it; H hands it back), the town noticing
        /// the light turn (the kiln swifts go up at dusk), and the night answering the children looking up (one shooting
        /// star a beat after they rest, at most one in 40 s).</summary>
        [UnityTest]
        public IEnumerator TheClockTheDuskSwiftsAndAWishUnderTheNight()
        {
            yield return Street(30f);
            yield return MenuThenWander();
            SettingsService.Preview(s => { s.SunHour = GameSettings.SunOvercast; s.HourFromClock = true; });
            for (int i = 0; i < 180 && SettingsService.Current.SunHour == GameSettings.SunOvercast; i++) yield return null;
            Assert.That(SettingsService.Current.SunHour, Is.EqualTo(StreetExpression.OutsideHour()), "As Outside: the light is the hour on the clock and the date");
            yield return Tap(kb.hKey);
            Assert.That(SettingsService.Current.HourFromClock, Is.False, "pressing H hands the light back to the player");

            SettingsService.Preview(s => s.SunHour = GameSettings.SunMorning);
            yield return Frames(240);                                              // the morning reaction has come and gone
            var swifts = Object.FindAnyObjectByType<KilnSwifts>();
            Assert.That(swifts, Is.Not.Null, "the kiln swifts live over Old Kiln Square");
            for (float k = 0f; k < 8f && swifts.AnyLive; k += Time.deltaTime) yield return null;
            yield return Tap(kb.hKey);
            Assert.That(SettingsService.Current.SunHour, Is.EqualTo(GameSettings.SunDusk), "H after Early Morning is Amber Dusk");
            bool flew = false;
            int dusks = StreetExpression.DuskFlights;
            for (float k = 0f; k < 14f && !flew; k += Time.deltaTime) { flew = StreetExpression.DuskFlights > dusks && swifts.AnyLive; yield return null; }
            Assert.That(flew, Is.True, "at dusk the swifts go up to feed in the evening air (after any sortie already out lands)");
            Assert.That(FieldLedger.HasWitnessed("swifts"), Is.True, "the Field Ledger notes the swifts at dusk, seen from Old Kiln Square");

            var night = NightOfTheBasin.Instance; var sl = SceneLighting.Instance;
            SettingsService.Preview(s => s.SunHour = GameSettings.SunNight);
            for (int i = 0; i < 300 && sl.NightWeight < 0.999f; i++) yield return null;
            yield return Frames(30);
            int wishes = night.Wishes;
            yield return Tap(kb.rKey);
            for (float k = 0f; k < 4f && night.Wishes == wishes; k += Time.deltaTime) yield return null;
            Assert.That(night.Wishes, Is.EqualTo(wishes + 1), "resting under the night sky is answered with one shooting star");
            bool crossed = false;
            for (float k = 0f; k < 4f && !crossed; k += Time.deltaTime) { crossed = night.StreakActive; yield return null; }
            Assert.That(crossed, Is.True, "and the star actually crosses the sky");
            yield return Tap(kb.rKey); yield return Frames(90);                       // unwind, then rest again at once
            yield return Tap(kb.rKey); yield return Frames(240);
            Assert.That(night.Wishes, Is.EqualTo(wishes + 1), "no second wish within 40 s");
            Assert.That(FieldLedger.HasWitnessed("wish"), Is.True, "the Field Ledger notes the wish");

            // the notes leaf with every note written: eight in four rows, each description inside its own three lines
            foreach (var n in FieldLedger.Notes) n.Seen = true;
            yield return Tap(kb.lKey); yield return Frames(30);
            Assert.That(MenuRoot.LedgerOpen, Is.True, "L opens the Field Ledger");
            Field<FieldLedger>(MenuRoot.Instance, "ledger").SetTab(1);
            yield return Frames(20);
            int written = 0;
            foreach (var t in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None))
            {
                if (t.name != "Text" || t.transform.parent == null || !t.transform.parent.name.StartsWith("Note ")) continue;
                t.ForceMeshUpdate(); written++;
                Assert.That(t.textInfo.lineCount, Is.InRange(1, 3), $"{t.transform.parent.name} fits its row ({t.textInfo.lineCount} lines)");
            }
            Assert.That(written, Is.EqualTo(FieldLedger.Notes.Count), "every written note is on the leaf");
            Assert.That(FieldLedger.Notes.Count, Is.EqualTo(8), "eight notes: four rows of two");
            yield return Tap(kb.escapeKey); yield return Frames(30);
        }

        /// <summary>(9 Dec 2026) Smooth pages: each is its true line with one phrase wrong and no print; E reads it, and only once
        /// the true line has been read at its own place does E on its open slip check it: struck in rubric, the true words
        /// beside, the print pressed onto the slip and onto the sheet lying on the paving, where it stays.</summary>
        [UnityTest]
        public IEnumerator ASmoothPageIsCheckedOnlyAgainstItsTrueWords()
        {
            yield return Street(9.55f);
            yield return MenuThenWander();
            var insp = StreetInspections.Instance;
            Assert.That(insp, Is.Not.Null, "StreetInspections boots on the live street");
            Assert.That(StreetInspections.SmoothTotal, Is.EqualTo(3), "three smooth pages in the street");
            foreach (var site in insp.Sites)
            {
                if (!site.Smooth) continue;
                var src = insp.Sites.Find(x => x.Id == site.Source);
                Assert.That(src, Is.Not.Null, $"{site.Id} copies a real place's line");
                Assert.That(site.Note, Is.Not.EqualTo(src.Note), $"{site.Id} is a copy with something wrong");
                Assert.That(site.Note.Replace(site.Wrong, site.Right), Is.EqualTo(src.Note), $"{site.Id} differs from its true line by exactly its one phrase");
                var sheet = GameObject.Find($"Smooth page ({site.Id})");
                Assert.That(sheet, Is.Not.Null, $"{site.Id} lies in the street");
                Assert.That(sheet.transform.position.y, Is.EqualTo(Ground(site.X, Kids().ishia)).Within(0.02f), $"{site.Id} lies on the paving, not in or above it");
            }
            var page = insp.Sites.Find(x => x.Id == "copy_lintel");
            yield return Frames(30);
            yield return Tap(kb.eKey); yield return Frames(15);
            Assert.That(StreetInspections.Showing, Is.EqualTo("copy_lintel"), "E reads the smooth page");
            Assert.That(insp.CanCheck(page), Is.False, "the lintel's true words have not been read yet");
            yield return Tap(kb.eKey); yield return Frames(15);
            Assert.That(page.Checked, Is.False, "with nothing true to check it against, E only closes the slip");
            Assert.That(StreetInspections.Showing, Is.Null, "the slip closed");

            var (ishia, kai) = Kids();
            ishia.Teleport(new Vector2(13.70f, Ground(13.70f, ishia))); kai.Teleport(new Vector2(12.6f, Ground(12.6f, kai)));
            yield return Frames(60);
            yield return Tap(kb.eKey); yield return Frames(15);
            Assert.That(StreetInspections.Showing, Is.EqualTo("door"), "E reads the lintel at the Door of the Kiln");
            Assert.That(insp.CanCheck(page), Is.True, "the true words are read");

            ishia.Teleport(new Vector2(9.55f, Ground(9.55f, ishia))); kai.Teleport(new Vector2(8.4f, Ground(8.4f, kai)));
            yield return Frames(60);
            yield return Tap(kb.eKey); yield return Frames(15);
            Assert.That(StreetInspections.Showing, Is.EqualTo("copy_lintel"), "back at the smooth page");
            yield return Tap(kb.eKey); yield return Frames(45);
            Assert.That(page.Checked, Is.True, "E on the open slip checks it");
            Assert.That(StreetInspections.SmoothChecked, Is.EqualTo(1), "one of three checked");
            Assert.That(StreetInspections.Showing, Is.EqualTo("copy_lintel"), "the slip stays open, struck and corrected");
            var body = System.Array.Find(Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None), t => t.name == "Body" && t.transform.parent != null && t.transform.parent.name == "Slip");
            Assert.That(body, Is.Not.Null, "the slip's body");
            StringAssert.Contains("<s>from the world</s> for the world", body.text, "the wrong words struck, the true ones beside them");
            var print = GameObject.Find("Smooth page (copy_lintel)").transform.Find("paper/print").GetComponent<SpriteRenderer>();
            Assert.That(print.color.a, Is.GreaterThan(0.85f), "Ishia's print is pressed onto the sheet in the street");
            Assert.That(insp.Check(page), Is.False, "a page is checked once");
            // where they come from: a sheet let go above the view falls, gliding side to side on the wind
            int drifted = StreetInspections.PagesDrifted;
            insp.DropPage();
            var from = StreetInspections.FallingAt;
            float minX = from.x, maxX = from.x;
            for (float k = 0f; k < 2.4f; k += Time.deltaTime) { var at = StreetInspections.FallingAt; minX = Mathf.Min(minX, at.x); maxX = Mathf.Max(maxX, at.x); yield return null; }
            Assert.That(StreetInspections.PagesDrifted, Is.EqualTo(drifted + 1), "one more sheet let go");
            Assert.That(StreetInspections.PageFalling, Is.True, "still falling after 2.4 s");
            Assert.That(StreetInspections.FallingAt.y, Is.LessThan(from.y - 0.8f), "it falls");
            Assert.That(maxX - minX, Is.GreaterThan(0.3f), "it glides side to side as it falls, never straight down");

            // the page with no original: it comes only once every copy is checked, and it can never be checked
            Assert.That(StreetInspections.OrphanHere, Is.False, "no page without an original before all three are checked");
            foreach (var pair in new[] { ("oven", "copy_oven"), ("mirek", "copy_atlas") })
            {
                insp.Inspect(insp.Sites.Find(x => x.Id == pair.Item1));
                Assert.That(insp.Check(insp.Sites.Find(x => x.Id == pair.Item2)), Is.True, $"{pair.Item2} checks against {pair.Item1}");
            }
            Assert.That(StreetInspections.SmoothChecked, Is.EqualTo(3), "all three checked");
            Assert.That(StreetInspections.OrphanHere, Is.True, "then one more page comes down");
            var orphan = insp.Sites.Find(x => x.Orphan);
            Assert.That(orphan, Is.Not.Null, "the page with no original is a reading spot");
            Assert.That(string.IsNullOrEmpty(orphan.NightNote), Is.False, "it has its own night note, like every reading spot");
            StringAssert.Contains("<s>", orphan.Note, "its crossed-out line survived the copying");
            Assert.That(insp.CanCheck(orphan), Is.False, "there is no original anywhere to check it against");
            Assert.That(insp.Check(orphan), Is.False, "so it is never checked");
            yield return Frames(10);
            Assert.That(GameObject.Find("Smooth page (copy_noor)"), Is.Not.Null, "it lies in the street by the Walled-Up Arch");
            var aside = System.Array.Find(Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsSortMode.None), t => t.name == "Kai" && t.transform.parent != null && t.transform.parent.name == "Slip");
            insp.Inspect(orphan); yield return Frames(5);
            StringAssert.StartsWith("Ishia:", aside.text, "the first reading: she wants it to be real");
            insp.Inspect(orphan); yield return Frames(5);
            StringAssert.StartsWith("Kai:", aside.text, "the next: he says it is a copy");
            Assert.That(StreetInspections.OrphanRead, Is.True, "it has been read");
            yield return Tap(kb.escapeKey); yield return Frames(30);
        }

        /// <summary>(9 Dec 2026) Night fog: nothing by day; at night layered sheets of mist (four on Balanced and up, one on Eco)
        /// and halos on the hanging lanterns; under Reduced Motion the mist holds still.</summary>
        [UnityTest]
        public IEnumerator OnlyACompletedStitchPartsThePavingMist()
        {
            yield return Street(22f);
            yield return MenuThenWander();
            SettingsService.Preview(s => { s.SunHour = GameSettings.SunNight; s.HourFromClock = false; s.ReducedMotion = false; });
            for (int i = 0; i < 240 && NightFog.Density < 0.99f; i++) yield return null;
            Assert.That(NightFog.Density, Is.GreaterThan(0.99f));
            var st = StitchStep.Instance;
            var row = (Texture2D)Shader.GetGlobalTexture("_OchreWindTex");
            var world = Shader.GetGlobalVector("_OchreWindWorld");
            float Hollow(float x)
            {
                int pixel = Mathf.RoundToInt((x - world.x) * world.y * (row.width - 1));
                return row.GetPixel(pixel, 0).b;
            }
            yield return new WaitForSeconds(2.3f);
            Assert.Zero(Shader.GetGlobalVector("_OchreWindWorld").w, "idle mist skips wake samples");
            float start = st.Ishia.Position.x;
            Assert.IsFalse(st.Take(0));
            yield return Frames(4);
            Assert.That(Hollow(start), Is.LessThan(0.01f), "refused stitch");
            Assert.IsTrue(st.Take(1));
            float end = st.Ishia.Position.x;
            yield return new WaitForSeconds(0.09f);
            Assert.AreEqual(0.5f / row.width, Shader.GetGlobalVector("_OchreWindWorld").w);
            Assert.That(Hollow(start), Is.GreaterThan(0.20f), "departing print");
            Assert.That(Hollow(end), Is.GreaterThan(0.30f), "arriving print");
            yield return new WaitForSeconds(2.3f);
            Assert.That(Hollow(start), Is.LessThan(0.01f), "old print settles");
            Assert.Zero(Shader.GetGlobalVector("_OchreWindWorld").w, "settled mist skips wake samples");
            SettingsService.Preview(s => s.ReducedMotion = true);
            yield return Frames(3);
            Assert.IsTrue(st.Take(-1));
            yield return new WaitForSeconds(0.10f);
            Assert.That(Hollow(st.Ishia.Position.x), Is.LessThan(0.01f), "reduced motion");
            yield return Tap(kb.escapeKey);
        }

        [UnityTest]
        public IEnumerator NightFogLiesLowAtNightAndClearsByDay()
        {
            yield return Street(30f);
            yield return MenuThenWander();
            Assert.That(NightFog.Instance, Is.Not.Null, "the night fog lives in the street");
            SettingsService.Preview(s => { s.SunHour = GameSettings.SunAfternoon; s.HourFromClock = false; s.Quality = 2; });
            yield return Frames(120);
            Assert.That(NightFog.Density, Is.LessThan(0.01f), "no fog by day");
            Assert.That(NightFog.LiveSheets, Is.EqualTo(0), "no mist sheet drawn by day");
            SettingsService.Preview(s => s.SunHour = GameSettings.SunNight);
            for (int i = 0; i < 400 && NightFog.Density < 0.99f; i++) yield return null;
            Assert.That(NightFog.Density, Is.GreaterThan(0.99f), "the fog comes with the night");
            Assert.That(NightFog.LiveSheets, Is.EqualTo(4), "Balanced: the street's two sheets, the roof haze and the valley mist");
            Assert.That(NightFog.Halos, Is.GreaterThan(0), "the hanging lanterns bleed into the mist");
            SettingsService.Preview(s => s.Quality = 0);
            yield return Frames(5);
            Assert.That(NightFog.LiveSheets, Is.EqualTo(1), "Eco keeps one sheet of mist");
            SettingsService.Preview(s => { s.Quality = 2; s.ReducedMotion = true; });
            yield return Frames(5);
            var tile = GameObject.Find("Night fog (low mist A)").transform.GetChild(0);
            float x0 = tile.localPosition.x;
            yield return Frames(90);
            Assert.That(tile.localPosition.x, Is.EqualTo(x0), "under Reduced Motion the mist holds still");
            SettingsService.Preview(s => s.ReducedMotion = false);
            yield return Frames(90);
            Assert.That(tile.localPosition.x, Is.Not.EqualTo(x0), "otherwise it drifts");
            yield return Tap(kb.escapeKey); yield return Frames(30);
        }
    }
}
