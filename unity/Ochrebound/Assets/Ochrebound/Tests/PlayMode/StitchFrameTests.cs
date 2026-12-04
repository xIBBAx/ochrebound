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
    /// Caught on the live GPU and in the editor: (1) a copy of her drawing (the leaving cells, the afterimage) bound the
    /// sheet page of the drawing the walk showed NOW, not the one it was cut from: walk and jump drawings sit on two pages,
    /// so page-1 uvs were drawn on page 0 (a squashed patchwork of other drawings); (2) her live drawing, taken out of
    /// rendering while the walk changed pages, came back drawing a stale page for up to 7 frames; (3) her scarf was set
    /// down where she lands on the press frame but shown there while her drawing still stood where it was.
    /// Every frame from the first press to 45 frames after the last, for both children: no drawing is ever taken out of
    /// rendering; every copy drawn binds the page its mesh was cut from; no scarf shows while its body is away; afterwards
    /// both are whole with their own alpha. With OCHRE_PROBE_DIR set, every frame is also written as the Game view drew it.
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
            public string Name; public PlatformerController Body; public SpriteRenderer Sr; public StitchPixels Pix; public MeshRenderer Scarf;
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
            foreach (var (b, p, n) in new[] { (ishia, st.IshiaPixels, "Ishia"), (kai, st.KaiPixels, "Kai") })
            {
                MeshRenderer scarf = null;
                foreach (var s in Object.FindObjectsByType<ScarfRibbon>()) if (s.Body == b) scarf = s.GetComponent<MeshRenderer>();
                kids.Add(new Kid { Name = n, Body = b, Sr = b.GetComponent<CharacterAnimationDriver>().Sprite, Pix = p, Scarf = scarf });
            }
        }

        static void Place(PlatformerController b, float x)
        {
            var hit = Physics2D.Raycast(new Vector2(x, 9f), Vector2.down, 20f, b.WorldMask);
            Assert.That(hit.collider, Is.Not.Null, $"ground under x {x}");
            b.Teleport(new Vector2(x, hit.point.y));
        }

        /// <summary>One frame's checks (and, with OCHRE_PROBE_DIR, the frame as drawn). Returns the frame's log line.</summary>
        static string Check(List<Kid> kids, string label, int f, string dir)
        {
            var line = new StringBuilder($"{label} f{f}");
            foreach (var k in kids)
            {
                Assert.That(k.Sr.forceRenderingOff, Is.False, $"{label} f{f}: {k.Name}'s drawing is never taken out of rendering (it came back on a stale sheet page)");
                int copies = 0;
                foreach (var (bound, built) in k.Pix.DrawnCopies())
                {
                    copies++;
                    Assert.That(built, Is.Not.Null, $"{label} f{f}: {k.Name}'s copy knows the drawing it was cut from");
                    Assert.That(bound, Is.SameAs(built), $"{label} f{f}: {k.Name}'s copy samples {(bound != null ? bound.name : "nothing")}, its uvs are on {built.name}");
                }
                // until the arriving cells stand whole where the body landed (InProgress 0.9), the drawing is away from the
                // scarf's place: the scarf must not show there on its own
                if (k.Scarf != null && k.Pix.LiveHidden && k.Pix.InProgress < 0.9f)
                    Assert.That(k.Scarf.forceRenderingOff, Is.True, $"{label} f{f}: {k.Name}'s scarf never shows where the body lands before the body does (arrival {k.Pix.InProgress:0.00})");
                line.Append($" | {k.Name} {k.Sr.sprite.name}@{k.Sr.sprite.texture.name} hidden {k.Pix.LiveHidden} a {k.Sr.color.a:0.00} copies {copies}");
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
            float alphaI = kids[0].Sr.color.a, alphaK = kids[1].Sr.color.a;
            if (walk != null) { Press(walk, queueEventOnly: true); yield return Frames(70); }
            int s0 = st.Stitches, last = presses[presses.Length - 1], pagesSeen = 0;
            var pages = new HashSet<string>();
            var log = new StringBuilder();
            for (int f = 0; f <= last + 45; f++)
            {
                bool press = System.Array.IndexOf(presses, f) >= 0;
                if (press) Press(kb.qKey, queueEventOnly: true);
                else if (System.Array.IndexOf(presses, f - 1) >= 0) Release(kb.qKey, queueEventOnly: true);
                if (f == jumpAt) Press(kb.spaceKey, queueEventOnly: true);
                if (f == jumpAt + 20) Release(kb.spaceKey, queueEventOnly: true);
                yield return new WaitForEndOfFrame();
                if (f >= presses[0]) log.AppendLine(Check(kids, label, f, dir));
                pages.Add(kids[0].Sr.sprite.texture.name);
            }
            pagesSeen = pages.Count;
            if (walk != null) Release(walk, queueEventOnly: true);
            Release(kb.qKey, queueEventOnly: true);
            yield return Frames(40);
            if (!string.IsNullOrEmpty(dir)) System.IO.File.WriteAllText($"{dir}/{label}.txt", log.ToString());
            Assert.That(st.Stitches - s0, Is.GreaterThanOrEqualTo(presses.Length - 1), $"{label}: the presses stitched ({st.Stitches - s0} of {presses.Length}, refused {st.Refused})");
            Assert.That(kids[0].Pix.LiveHidden || kids[1].Pix.LiveHidden, Is.False, $"{label}: both drawn whole afterwards");
            Assert.That(kids[0].Sr.color.a, Is.EqualTo(alphaI), $"{label}: Ishia's own alpha back exactly");
            Assert.That(kids[1].Sr.color.a, Is.EqualTo(alphaK), $"{label}: Kai's own alpha back exactly");
            if (walk != null || jumpAt >= 0) Assert.That(pagesSeen, Is.EqualTo(2), $"{label}: her drawings crossed both sheet pages (the case that broke)");
        }

        [UnityTest] public IEnumerator WalkingSlowPressesStayOnTheirOwnPages() => Run("walk_slow", 24f, kb.dKey, new[] { 0, 55, 110 });
        [UnityTest] public IEnumerator WalkingModeratePressesStayOnTheirOwnPages() => Run("walk_moderate", 40f, kb.aKey, new[] { 0, 27, 54, 81 });
        [UnityTest] public IEnumerator WalkingRapidPressesStayOnTheirOwnPages() => Run("walk_rapid", 22f, kb.dKey, new[] { 0, 5, 10, 15, 20, 25, 30, 35 });
        [UnityTest] public IEnumerator AJumpingPressStaysOnItsOwnPage() => Run("jump", 24f, kb.dKey, new[] { 14 }, jumpAt: 0);
        [UnityTest] public IEnumerator AStandingPressStaysOnItsOwnPage() => Run("idle", 24f, null, new[] { 0, 60 });
    }
}
#endif
