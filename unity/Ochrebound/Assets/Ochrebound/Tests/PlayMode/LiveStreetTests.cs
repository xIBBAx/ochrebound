using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Game;
using Ochrebound.Game.Menu;
using Ochrebound.Game.World;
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
        Keyboard kb; string savedSettings; bool hadSettings;

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>();
            GameControls.Ensure();
            Time.captureDeltaTime = 1f / 60f;
            hadSettings = PlayerPrefs.HasKey("ochre.settings"); savedSettings = PlayerPrefs.GetString("ochre.settings", "");
        }

        public override void TearDown()
        {
            if (MenuRoot.Instance != null) Object.DestroyImmediate(MenuRoot.Instance.gameObject);
            Time.captureDeltaTime = 0f; Time.timeScale = 1f; AudioListener.pause = false;
            if (hadSettings) PlayerPrefs.SetString("ochre.settings", savedSettings); else PlayerPrefs.DeleteKey("ochre.settings");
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
            for (int i = 0; i < 600 && MenuRoot.Blocking; i++) yield return null;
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
    }
}
