#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using Ochrebound.Game;
using Ochrebound.Game.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The stitch (Q) watched frame by frame while the children walk, jump and stand (4 Dec 2026, owner: "whether I am
    /// moving forward and hitting Q rapidly, moderately or even slowly, weird glitches still appear on Ishia's body").
    /// What was caught on the live GPU and in the editor: copies of her drawing bound the sheet page of the drawing the walk
    /// showed NOW (walk and jump drawings sit on two pages: page-1 uvs on page 0, a squashed patchwork of other drawings),
    /// her live drawing taken out of rendering came back drawing a stale page for up to 7 frames, her scarf hung alone
    /// where she would land. Then the owner's order: no more cells (StitchInk: a husk, a seam, an arrival; the drawing is
    /// never hidden). Every frame from the first press to 45 frames after the last, for both children: the drawing is
    /// drawn, at its own alpha, never taken out of rendering, and on the press frame it is already where the body landed;
    /// every husk drawn binds the page of the drawing it was made of; the arrival's scale keeps the drawing's area and
    /// stays within its keys; the scarf is never hidden; no two impact frames come one after the other. Afterwards all of
    /// it is gone and both are at rest; spaced presses got one impact frame each. With OCHRE_PROBE_DIR set, every frame is
    /// also written as the Game view drew it.
    /// </summary>
    public class StitchFrameTests : InputTestFixture
    {
        const string StreetPath = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";
        Keyboard kb;

        public override void Setup()
        {
            base.Setup();
            kb = InputSystem.AddDevice<Keyboard>();
            GameControls.Fresh();
            Time.captureDeltaTime = 1f / 60f;
        }

        public override void TearDown() { Time.captureDeltaTime = 0f; Time.timeScale = 1f; base.TearDown(); }

        sealed class Kid
        {
            public string Name; public PlatformerController Body; public SpriteRenderer Sr; public StitchInk Ink; public MeshRenderer Scarf; public float Alpha;
        }

        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Street(float x, List<Kid> kids)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(StreetPath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null; yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(Ochrebound.Game.Menu.MenuRoot.StreetScene), "the live street");
            PlatformerController ishia = null, kai = null;
            foreach (var pc in Object.FindObjectsByType<PlatformerController>()) { if (pc.GetComponent<Companion>() == null) ishia = pc; else kai = pc; }
            Assert.That(ishia != null && kai != null, Is.True, "both children in the street");
            Place(ishia, x); Place(kai, x - 1.3f);
            yield return Frames(150);
            var st = StitchStep.Instance;
            Assert.That(st, Is.Not.Null, "the thimbles are on");
            foreach (var (b, p, n) in new[] { (ishia, st.IshiaInk, "Ishia"), (kai, st.KaiInk, "Kai") })
            {
                MeshRenderer scarf = null;
                foreach (var s in Object.FindObjectsByType<ScarfRibbon>()) if (s.Body == b) scarf = s.GetComponent<MeshRenderer>();
                var sr = b.GetComponent<CharacterAnimationDriver>().Sprite;
                kids.Add(new Kid { Name = n, Body = b, Sr = sr, Ink = p, Scarf = scarf, Alpha = sr.color.a });
            }
        }

        static void Place(PlatformerController b, float x)
        {
            var hit = Physics2D.Raycast(new Vector2(x, 9f), Vector2.down, 20f, b.WorldMask);
            Assert.That(hit.collider, Is.Not.Null, $"ground under x {x}");
            b.Teleport(new Vector2(x, hit.point.y));
        }

        /// <summary>One frame's checks (and, with OCHRE_PROBE_DIR, the frame as drawn). Returns the frame's log line.</summary>
        static string Check(List<Kid> kids, string label, int f, bool stitchedNow, string dir)
        {
            var line = new StringBuilder($"{label} f{f}{(stitchedNow ? " STITCH" : "")}");
            foreach (var k in kids)
            {
                Assert.That(k.Sr.forceRenderingOff, Is.False, $"{label} f{f}: {k.Name}'s drawing is never taken out of rendering");
                Assert.That(k.Sr.color.a, Is.EqualTo(k.Alpha), $"{label} f{f}: {k.Name}'s drawing is never hidden");
                if (stitchedNow && k.Ink.Begun > 0)
                {
                    Assert.That(Mathf.Abs(k.Sr.transform.position.x - k.Body.RenderPosition.x), Is.LessThan(0.3f),
                        $"{label} f{f}: on the press frame {k.Name}'s drawing is already where the body landed");
                    if (k.Ink.Lead && k.Ink.SeamsShown > 0)
                        Assert.That(!Ochrebound.Game.Rendering.CinemaPrint.Active || k.Ink.WarpOpen, Is.True, $"{label} f{f}: the print parts the air along the seam");
                }
                int copies = 0;
                foreach (var (bound, built) in k.Ink.DrawnCopies())
                {
                    copies++;
                    Assert.That(built, Is.Not.Null, $"{label} f{f}: {k.Name}'s husk knows the drawing it was made of");
                    Assert.That(bound, Is.SameAs(built), $"{label} f{f}: {k.Name}'s husk samples {(bound != null ? bound.name : "nothing")}, its drawing is on {built.name}");
                }
                var s = k.Ink.Stretch;
                Assert.That(Mathf.Abs(s.x * s.y - 1f), Is.LessThan(1e-3f), $"{label} f{f}: {k.Name}'s arrival keeps the drawing's area ({s})");
                Assert.That(s.x >= 0.8f && s.x <= 1.25f && s.y >= 0.8f && s.y <= 1.25f, Is.True, $"{label} f{f}: {k.Name}'s arrival within its keys ({s})");
                if (k.Scarf != null)
                {
                    Assert.That(k.Scarf.forceRenderingOff, Is.False, $"{label} f{f}: {k.Name}'s scarf is never hidden");
                    // the scarf is drawn on the drawn neck, on every frame: its root at the knot of the drawing shown now, under
                    // the same arrival stretch about the same feet (4 Dec 2026, live: unstretched, it stood 0.17 m above her
                    // collar on the press frame; rooted at the physics step's knot, 0.10-0.17 m off it one walking frame in three)
                    var drv = k.Body.GetComponent<CharacterAnimationDriver>();
                    var mesh = k.Scarf.GetComponent<MeshFilter>().sharedMesh;
                    if (drv != null && mesh != null && mesh.vertexCount >= 2)
                    {
                        var v = mesh.vertices;
                        Vector2 root = ((Vector2)(v[0] + v[1]) * 0.5f) + (Vector2)k.Scarf.transform.position;
                        Vector2 pivot = drv.Sprite.transform.position;
                        Vector2 knot = pivot + Vector2.Scale(drv.ScarfAnchorWorld() - pivot, drv.StitchStretch);
                        Assert.That(Vector2.Distance(root, knot), Is.LessThan(0.005f), $"{label} f{f}: {k.Name}'s scarf on the drawn neck (root {root}, knot {knot}, stretch {drv.StitchStretch})");
                    }
                }
                line.Append($" | {k.Name} {k.Sr.sprite.name}@{k.Sr.sprite.texture.name} husks {copies} seams {k.Ink.SeamsShown} pop {k.Ink.PopShown} s {s.x:0.000},{s.y:0.000}");
            }
            if (!string.IsNullOrEmpty(dir))
            {
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                System.IO.File.WriteAllBytes($"{dir}/{label}_{f:000}.png", shot.EncodeToPNG());
                Object.Destroy(shot);
            }
            return line.ToString();
        }

        /// <summary>Holds `walk` (or nothing), presses Q on each frame in `presses` (frames from the start), jumps on `jumpAt`,
        /// and checks every frame from the first press to 45 frames after the last.</summary>
        IEnumerator Run(string label, float x, UnityEngine.InputSystem.Controls.ButtonControl walk, int[] presses, int jumpAt = -1)
        {
            var kids = new List<Kid>();
            yield return Street(x, kids);
            string dir = System.Environment.GetEnvironmentVariable("OCHRE_PROBE_DIR");
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            var st = StitchStep.Instance;
            if (walk != null) { Press(walk, queueEventOnly: true); yield return Frames(70); }
            int s0 = st.Stitches, last = presses[presses.Length - 1], pops0 = kids[0].Ink.PopFrames;
            var pages = new HashSet<string>();
            var log = new StringBuilder();
            bool popLast = false; int seen = st.Stitches;
            for (int f = 0; f <= last + 45; f++)
            {
                bool press = System.Array.IndexOf(presses, f) >= 0;
                if (press) Press(kb.qKey, queueEventOnly: true);
                else if (System.Array.IndexOf(presses, f - 1) >= 0) Release(kb.qKey, queueEventOnly: true);
                if (f == jumpAt) Press(kb.spaceKey, queueEventOnly: true);
                if (f == jumpAt + 20) Release(kb.spaceKey, queueEventOnly: true);
                yield return new WaitForEndOfFrame();
                bool stitchedNow = st.Stitches != seen; seen = st.Stitches;
                if (f >= presses[0])
                {
                    log.AppendLine(Check(kids, label, f, stitchedNow, dir));
                    Assert.That(kids[0].Ink.PopShown && popLast, Is.False, $"{label} f{f}: never two impact frames in a row");
                }
                popLast = kids[0].Ink.PopShown;
                pages.Add(kids[0].Sr.sprite.texture.name);
            }
            if (walk != null) Release(walk, queueEventOnly: true);
            Release(kb.qKey, queueEventOnly: true);
            yield return Frames(40);
            if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllText($"{dir}/{label}.txt", log.ToString());
            int made = st.Stitches - s0;
            Assert.That(made, Is.GreaterThanOrEqualTo(presses.Length - 1), $"{label}: the presses stitched ({made} of {presses.Length}, refused {st.Refused})");
            foreach (var k in kids)
            {
                Assert.That(k.Ink.Active, Is.False, $"{label}: {k.Name}'s stitch is over");
                Assert.That(k.Ink.HusksShown + k.Ink.SeamsShown, Is.EqualTo(0), $"{label}: nothing of {k.Name}'s stitch is left drawn");
                Assert.That(k.Ink.PopShown, Is.False, $"{label}: no impact frame left");
                Assert.That(k.Ink.Stretch, Is.EqualTo(Vector2.one), $"{label}: {k.Name}'s drawing at rest");
                Assert.That(k.Sr.color.a, Is.EqualTo(k.Alpha), $"{label}: {k.Name}'s own alpha");
            }
            bool spaced = true; for (int i = 1; i < presses.Length; i++) spaced &= presses[i] - presses[i - 1] >= StitchInk.PopEvery + 2;
            if (spaced) Assert.That(kids[0].Ink.PopFrames - pops0, Is.EqualTo(made), $"{label}: each stitch had its one impact frame");
            else Assert.That(kids[0].Ink.PopFrames - pops0, Is.InRange(1, made), $"{label}: impact frames, never more than stitches");
            if (walk != null || jumpAt >= 0) Assert.That(pages.Count, Is.EqualTo(2), $"{label}: her drawings crossed both sheet pages (the case that broke)");
        }

        [UnityTest] public IEnumerator WalkingSlowPressesStayOnTheirOwnPages() => Run("walk_slow", 24f, kb.dKey, new[] { 0, 55, 110 });
        [UnityTest] public IEnumerator WalkingModeratePressesStayOnTheirOwnPages() => Run("walk_moderate", 40f, kb.aKey, new[] { 0, 27, 54, 81 });
        [UnityTest] public IEnumerator WalkingRapidPressesStayOnTheirOwnPages() => Run("walk_rapid", 22f, kb.dKey, new[] { 0, 5, 10, 15, 20, 25, 30, 35 });
        [UnityTest] public IEnumerator AJumpingPressStaysOnItsOwnPage() => Run("jump", 24f, kb.dKey, new[] { 14 }, jumpAt: 0);
        [UnityTest] public IEnumerator AStandingPressStaysOnItsOwnPage() => Run("idle", 24f, null, new[] { 0, 60 });
    }
}
#endif
