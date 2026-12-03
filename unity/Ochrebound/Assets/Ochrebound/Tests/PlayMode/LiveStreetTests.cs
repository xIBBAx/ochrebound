using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Performance;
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

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>();
            GameControls.Fresh();          // a map built on this test's keyboard, carrying nothing from the test before it
            Time.captureDeltaTime = 1f / 60f;
            hadSettings = PlayerPrefs.HasKey("ochre.settings"); savedSettings = PlayerPrefs.GetString("ochre.settings", "");
            // the settings live in their own file (28 Nov 2026): a test that presses Save must leave the player's file as it was
            hadSettingsFile = System.IO.File.Exists(SettingsService.FilePath);
            settingsFile = hadSettingsFile ? System.IO.File.ReadAllText(SettingsService.FilePath) : null;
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
            base.TearDown();
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Tap(UnityEngine.InputSystem.Controls.ButtonControl key)
        {
            Press(key, queueEventOnly: true); yield return null; yield return null;
            Release(key, queueEventOnly: true); yield return null;
        }

        /// <summary>The street, the children standing where asked, the camera settled on them.</summary>
        static IEnumerator Street(float ishiaX)
        {
            // the street by its path (it is not in the editor's build profile list; the build script names its scenes)
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(StreetPath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            SceneManager.LoadScene(MenuRoot.StreetScene);
#endif
            yield return null; yield return null;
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
            yield return Street(38.6f);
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
            Assert.That(SeismicEmpowerment.Tremor, Is.EqualTo(Vector2.zero), "and settles");
            Assert.That(leftPerch, Is.GreaterThan(0), $"the pigeons lift before the town feels it ({perchedBefore} flocks perched before)");
            Assert.That(motesAfter, Is.GreaterThan(0), "dust and mortar sift off the eaves in view");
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

        /// <summary>(29 Nov 2026, owner: "they cannot go to the absolute left") the street's west end is the painting's own
        /// edge, past the print shop's front.</summary>
        /// <summary>(2 Dec 2026, owner: "a teleportation speed power ... on multiple clicks the fast teleportation should happen
        /// again and again ... as if the pixels of their body are deteriorating and then coming back") Noor's thimbles: Shift
        /// takes both children a stitch along the street the way the stick points, Kai keeping his place beside her; the
        /// drawings come apart into cells and back (the sprite hidden meanwhile, whole again after); quick presses chain;
        /// the west end's wall stops a stitch at the painting's edge; nothing happens in the pause.</summary>
        [UnityTest]
        public IEnumerator ShiftStitchesThemAlongInCellsAndQuickPressesChain()
        {
            yield return Street(22f);
            yield return MenuThenWander();
            var (ishia, kai) = Kids();
            var st = StitchStep.Instance;
            Assert.That(st, Is.Not.Null, "the thimbles are on in the street");
            for (float k = 0f; k < 0.5f; k += Time.deltaTime) yield return null;      // a press that closed a menu is not a stitch
            Press(kb.dKey, queueEventOnly: true);
            for (float k = 0f; k < 0.4f; k += Time.deltaTime) yield return null;
            float x0 = ishia.Position.x, k0 = kai.Position.x; int s0 = st.Stitches;
            yield return Tap(kb.leftShiftKey);
            Assert.That(st.Stitches, Is.EqualTo(s0 + 1), "one press, one stitch");
            Assert.That(ishia.Position.x - x0, Is.InRange(2.9f, 3.3f), "a stitch is three strides (and the few frames' walk)");
            Assert.That(kai.Position.x - k0, Is.InRange(2.6f, 3.6f), "Kai comes along");
            Assert.That(Mathf.Abs(ishia.Position.x - kai.Position.x), Is.GreaterThanOrEqualTo(0.84f), "and never lands in her");
            Assert.That(ishia.Contacts.Grounded || ishia.Model.Velocity.Y <= 0f, Is.True, "set down on the stone");
            var sr = ishia.GetComponent<CharacterAnimationDriver>().Sprite;
            Assert.That(sr.forceRenderingOff, Is.True, "her drawing is in cells now");
            yield return null;
            Assert.That(st.IshiaPixels.CellCount, Is.GreaterThan(80), "cut into cells");
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            Assert.That(sr.forceRenderingOff, Is.False, "whole again");
            Assert.That(st.IshiaPixels.Active, Is.False);
            // quick presses: three taps two frames apart all go, one after the other
            float x1 = ishia.Position.x; int s1 = st.Stitches;
            for (int i = 0; i < 3; i++) { yield return Tap(kb.leftShiftKey); yield return null; }
            for (float k = 0f; k < 1.6f; k += Time.deltaTime) yield return null;
            Assert.That(st.Stitches, Is.EqualTo(s1 + 3), "every quick press is a stitch, in turn");
            Assert.That(ishia.Position.x - x1, Is.GreaterThan(8.5f), "nine metres on (and the walk)");
            Release(kb.dKey, queueEventOnly: true);
            Assert.That(ishia.Embedded(ishia.Position), Is.False); Assert.That(kai.Embedded(kai.Position), Is.False);
            for (float k = 0f; k < 0.8f; k += Time.deltaTime) yield return null;
            // the west end: the painting's edge stops the stitch
            kai.Teleport(new Vector2(4.4f, Ground(4.4f, kai))); ishia.Teleport(new Vector2(3.0f, Ground(3.0f, ishia)));
            for (float k = 0f; k < 0.6f; k += Time.deltaTime) yield return null;
            // (a frame between: the fixture queues a whole keyboard state per press, so two presses queued in one frame
            // keep only the second)
            Press(kb.aKey, queueEventOnly: true); yield return null; yield return null;
            yield return Tap(kb.leftShiftKey);
            Release(kb.aKey, queueEventOnly: true);
            for (float k = 0f; k < 0.8f; k += Time.deltaTime) yield return null;
            Assert.That(ishia.Position.x, Is.InRange(0.55f, 2.3f), $"west, as far as the edge lets her (stitches {st.Stitches}, last {st.LastTravel}, {st.LastWhy})");
            Assert.That(ishia.Embedded(ishia.Position), Is.False, "never into the wall");
            Assert.That(kai.Position.x - ishia.Position.x, Is.GreaterThanOrEqualTo(0.84f), "Kai on his side of her");
            // the pause: nothing
            yield return Tap(kb.escapeKey);
            for (float k = 0f; k < 0.5f; k += Time.unscaledDeltaTime) yield return null;
            int s2 = st.Stitches; float x2 = ishia.Position.x;
            yield return Tap(kb.leftShiftKey);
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
            Press(kb.dKey, queueEventOnly: true);
            float walked = 0f;
            for (; walked < 4f && !Said(); walked += Time.deltaTime) yield return null;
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
            var plumes = Object.FindObjectsByType<ChimneySmoke>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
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
            yield return Street(9f);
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
            yield return Street(9f);
            yield return MenuThenWander();
            foreach (var oldName in new[] { "Kiln chimney smoke (left)", "Kiln chimney smoke (right)" })
                foreach (var tr in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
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
            yield return Frames(30);
            yield return Tap(kb.sKey);
            for (float k = 0f; k < 20f && path.State != DepthClimbPath.Stage.Street; k += Time.unscaledDeltaTime) yield return null;
            Assert.That(path.State, Is.EqualTo(DepthClimbPath.Stage.Street), "back on the street");
            Assert.That(home.Occluder.enabled, Is.False, "HomeArch occluder stays off after returning from the parapet");
            foreach (var fl in Object.FindObjectsByType<PigeonFlock>(FindObjectsSortMode.None))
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

    }
}
