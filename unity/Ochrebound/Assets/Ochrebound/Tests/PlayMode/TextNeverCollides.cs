#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using Ochrebound.Core.Story;
using Ochrebound.Core.Soundtrack;
using Ochrebound.Game;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Story;
using Ochrebound.Game.Soundtrack;
using Ochrebound.Game.World;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using SettingsService = Ochrebound.Game.SettingsService;
using Object = UnityEngine.Object;

namespace Ochrebound.Tests
{
    // The Game view owns the render target in Play Mode. Screen.SetResolution is a no-op here.
    // Borrow a fixed-size preset for one pass and restore both the selection and the list.
    sealed class TextViewport : IDisposable
    {
        static readonly Assembly Editor = typeof(EditorWindow).Assembly;
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        readonly EditorWindow view;
        readonly PropertyInfo index;
        readonly int previous, builtin;
        readonly object group;
        int custom = -1;

        public TextViewport()
        {
            var sizes = Editor.GetType("UnityEditor.GameViewSizes");
            var instance = typeof(ScriptableSingleton<>).MakeGenericType(sizes).GetProperty("instance").GetValue(null);
            group = sizes.GetMethod("GetGroup", Flags).Invoke(instance, new object[] { GameViewSizeGroupType.Standalone });
            builtin = (int)Call("GetBuiltinCount");
            view = EditorWindow.GetWindow(Editor.GetType("UnityEditor.GameView"));
            index = view.GetType().GetProperty("selectedSizeIndex", Flags);
            previous = (int)index.GetValue(view);
        }

        object Call(string method, params object[] args) => group.GetType().GetMethod(method, Flags).Invoke(group, args);

        public IEnumerator Set(int width, int height)
        {
            Dispose();
            var type = Editor.GetType("UnityEditor.GameViewSizeType");
            var size = Activator.CreateInstance(Editor.GetType("UnityEditor.GameViewSize"), Flags, null,
                new object[] { Enum.Parse(type, "FixedResolution"), width, height, "Text audit" }, null);
            custom = (int)Call("GetCustomCount");
            Call("AddCustomSize", size);
            index.SetValue(view, builtin + custom);
            view.Repaint();
            for (int i = 0; i < 30 && (Screen.width != width || Screen.height != height); i++) yield return null;
            Assert.AreEqual((width, height), (Screen.width, Screen.height), "Game view render size");
            yield return null;
        }

        public void Dispose()
        {
            if (custom < 0) return;
            index.SetValue(view, previous);
            Call("RemoveCustomSize", builtin + custom);
            custom = -1;
        }
    }

    public class TextNeverCollides
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        static T Field<T>(object obj, string name) => (T)obj.GetType().GetField(name, Private).GetValue(obj);
        static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Private).SetValue(obj, value);
        static void Invoke(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Private).Invoke(obj, args);
        static readonly (int w, int h)[] Sizes = { (1280,720), (1920,1080), (1440,1080), (2560,1080), (2560,1440) };
        static string Logs => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs"));
        TextViewport viewport;
        readonly List<string> failures = new List<string>();
        readonly HashSet<string> saved = new HashSet<string>();
        int samples;
        bool reduced;
        StreamWriter report;

        [SetUp]
        public void Start()
        {
            reduced = SettingsService.Current.ReducedMotion;
            viewport = new TextViewport();
            failures.Clear();
            saved.Clear();
            samples = 0;
            StoryService.Sandboxed();
        }

        [TearDown]
        public void Restore()
        {
            report?.Dispose();
            viewport?.Dispose();
            if (ListeningDesk.Instance != null) Object.DestroyImmediate(ListeningDesk.Instance.gameObject);
            if (FolioReader.Instance != null) Object.DestroyImmediate(FolioReader.Instance.gameObject);
            if (MenuRoot.Instance != null) Object.DestroyImmediate(MenuRoot.Instance.gameObject);
            SettingsService.Preview(s => s.ReducedMotion = reduced);
            StoryService.Sandboxed();
            foreach (var n in FieldLedger.Notes) n.Seen = false;
            foreach (var p in PlaceLedger.Places) p.Seen = false;
        }

        [Serializable] class Block
        {
            public string name, text, font;
            public float size, alpha, em;
            public Color color;
            public List<Rect> ink = new List<Rect>();
            public Rect paper;
        }

        [Serializable] class Frame
        {
            public string state;
            public int width = Screen.width, height = Screen.height;
            public List<Block> blocks = new List<Block>();
        }

        static Rect Paper(TMP_Text label, Camera cam)
        {
            if (cam != null && label.transform.Find("Key slip") is Transform backing &&
                backing.TryGetComponent<SpriteRenderer>(out var stock))
            {
                var bounds = stock.bounds;
                var lo = cam.WorldToScreenPoint(bounds.min);
                var hi = cam.WorldToScreenPoint(bounds.max);
                return Rect.MinMaxRect(Mathf.Max(0, lo.x), Mathf.Max(0, lo.y),
                    Mathf.Min(Screen.width, hi.x), Mathf.Min(Screen.height, hi.y));
            }
            for (var p = label.transform.parent; p; p = p.parent)
            {
                if (!(p is RectTransform rt)) continue;
                switch (p.name)
                {
                    case "Vellum": case "Plate": case "Ledger": case "Folio": case "Place":
                    case "Slip": case "Page": case "Reading": case "Column": case "Writing":
                        var corners = new Vector3[4];
                        rt.GetWorldCorners(corners);
                        var a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
                        var b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
                        return Rect.MinMaxRect(Mathf.Max(0, a.x), Mathf.Max(0, a.y), Mathf.Min(Screen.width, b.x), Mathf.Min(Screen.height, b.y));
                }
            }
            return new Rect(0, 0, Screen.width, Screen.height);
        }

        static bool Visible(TMP_Text t, out float alpha)
        {
            alpha = t.color.a;
            if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text)) return false;
            foreach (var c in t.GetComponentsInParent<Canvas>()) if (!c.enabled) return false;
            foreach (var g in t.GetComponentsInParent<CanvasGroup>())
            {
                if (!g.enabled) continue;
                alpha *= g.alpha;
                if (g.ignoreParentGroups) break;
            }
            return alpha > .02f;
        }

        void Measure(string state, string picture = null, bool allowBlank = false)
        {
            Canvas.ForceUpdateCanvases();
            var frame = new Frame { state = state };
            var sizes = new HashSet<float>();
            void Fail(string reason) => failures.Add($"{state} {Screen.width}x{Screen.height} {reason}");
            foreach (var t in Object.FindObjectsByType<TMP_Text>())
            {
                if (!Visible(t, out float alpha)) continue;
                t.ForceMeshUpdate();
                var cam = t is TextMeshProUGUI ? null : Camera.main ?? Object.FindAnyObjectByType<Camera>();
                var b = new Block { name = t.transform.parent?.name + "/" + t.name, text = t.GetParsedText(),
                    font = t.font.name, size = t.fontSize, alpha = alpha, paper = Paper(t, cam) };
                b.color = t.color;
                // Ink must clear the engraved rule, even on the last line of a full Ledger.
                if (t.name == "Text" && t.transform.parent is RectTransform cell &&
                    cell.name.StartsWith("Note ", StringComparison.Ordinal))
                {
                    var rule = cell.Find("Bottom rule") as RectTransform;
                    Assert.That(rule, Is.Not.Null, b.name);
                    Vector3 top = rule.TransformPoint(new Vector3(0, rule.rect.yMax + 2f));
                    b.paper.yMin = Mathf.Max(b.paper.yMin, RectTransformUtility.WorldToScreenPoint(cam, top).y);
                }
                Vector2 Pixel(Vector3 v) => RectTransformUtility.WorldToScreenPoint(cam, t.transform.TransformPoint(v));
                b.em = (Pixel(Vector3.up * (t.fontSize * (cam == null ? 1f : .1f))) - Pixel(Vector3.zero)).magnitude;
                for (int i = 0; i < t.textInfo.characterCount; ++i)
                {
                    var ch = t.textInfo.characterInfo[i];
                    if (!ch.isVisible || ch.color.a == 0 || i >= t.maxVisibleCharacters) continue;
                    // Use the printed glyph, excluding the transparent SDF padding on each side of the quad.
                    var m = ch.textElement.glyph.metrics;
                    float x = ch.origin + m.horizontalBearingX * ch.scale;
                    float y = ch.baseLine + m.horizontalBearingY * ch.scale;
                    var a = Pixel(new Vector3(x, y - m.height * ch.scale));
                    var z = Pixel(new Vector3(x + m.width * ch.scale, y));
                    var glyph = Rect.MinMaxRect(a.x, a.y, z.x, z.y);
                    if (glyph.width <= 0 || glyph.height <= 0) continue;
                    if (!b.paper.Contains(a) || !b.paper.Contains(z))
                    {
                        Fail($"{b.name} {glyph} outside {b.paper}");
                        break;
                    }
                    sizes.Add(ch.pointSize);
                    b.ink.Add(glyph);
                }
                if (b.ink.Count == 0) continue;
                foreach (var other in frame.blocks)
                {
                    bool hit = false;
                    foreach (var letter in other.ink)
                    {
                        foreach (var glyph in b.ink)
                            if (letter.Overlaps(glyph)) { Fail($"{other.name} {letter} overlaps {b.name} {glyph}"); hit = true; break; }
                        if (hit) break;
                    }
                }
                frame.blocks.Add(b);
            }
            if (!allowBlank && frame.blocks.Count == 0) Fail("no visible glyphs");
            if (sizes.Count > 4) Fail("sizes " + string.Join(", ", sizes));
            report.WriteLine(JsonUtility.ToJson(frame));
            samples++;
            if (picture != null && (Screen.width == 1280 || Screen.width == 1920) && File.Exists(Path.Combine(Logs,"capture-type")))
            {
                string dir = Path.Combine(Logs, "text-frames", $"{Screen.width}x{Screen.height}");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, picture + ".jpg");
                if (!saved.Add(file)) return;
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(file, shot.EncodeToJPG(95));
                Object.Destroy(shot);
            }
        }

        void Finish(string name)
        {
            report.Flush();
            string result = $"{samples} measurements, {failures.Count} failures";
            File.WriteAllLines(Path.Combine(Logs, name + "-checks.txt"), System.Linq.Enumerable.Concat(new[] {result}, failures));
            Assert.That(failures.Count, Is.Zero, result + "\n" + string.Join("\n", failures.GetRange(0, Math.Min(12, failures.Count))));
        }

        [UnityTest]
        public IEnumerator Desk()
        {
            report = new StreamWriter(Path.Combine(Logs, "desk-glyphs.jsonl"));
            foreach (var size in Sizes)
            {
                yield return viewport.Set(size.w, size.h);
                foreach (bool calm in new[] {false, true})
                {
                    SettingsService.Preview(s => s.ReducedMotion = calm);
                    int chapter = 0;
                    foreach (var lesson in DeskLessons.All)
                    {
                        chapter++;
                        StoryService.Sandboxed(lesson.Asked ?? StoryBeats.HatchOpen);
                        yield return Visit(lesson, $"desk-{chapter}", calm);
                        StoryService.Sandboxed(lesson.Closed);
                        yield return Visit(lesson, $"return-{chapter}", calm);
                    }
                }
            }
            Finish("desk");
        }

        IEnumerator Visit(DeskLesson lesson, string key, bool calm)
        {
            var desk = ListeningDesk.Descend();
            var s = ListeningDesk.Session;
            Assert.AreSame(lesson, s.Lesson);
            Set(desk, "alpha", 1f);
            Field<CanvasGroup>(desk, "group").alpha = 1f;
            int pass = 0;
            for (int step = 0; step < 160; step++)
            {
                // Settle the real tween clock between assertions. The input/timing suite exercises it at 60 Hz.
                Invoke(desk, "TickLines", 1f);
                Invoke(desk, "FinishLine");
                foreach (var line in Field<IList>(desk,"pool"))
                    line.GetType().GetField("ShownAt").SetValue(line, Time.unscaledTime - 2f);
                Invoke(desk, "TickLines", 1f);
                Invoke(desk, "TickStamp", 1f);
                Invoke(desk, "TickRoom", 1f);
                string id = key + "-" + s.Now;
                if (s.Now == DeskSession.Phase.Answer) id += "-" + s.LastVerdict;
                if (s.Now == DeskSession.Phase.Review && pass > 0) id += "-retry";
                if (!calm && (Screen.width == 1920 || Screen.width == 1280) && File.Exists(Path.Combine(Logs,"capture-type")))
                    yield return new WaitForEndOfFrame();
                Measure(id + "-" + s.LineIndex + "-" + calm, id);
                if (s.Now == DeskSession.Phase.End) { desk.Close(); yield break; }
                if (s.Now == DeskSession.Phase.Seal)
                {
                    Assert.IsTrue(desk.PressSeal());
                    Set(desk, "stampAt", Time.unscaledTime - 2f);
                    continue;
                }
                if (s.Now != DeskSession.Phase.Review) { desk.Confirm(); continue; }
                if (pass == 0) Assert.IsFalse(desk.Send());
                if (s.Trace != null)
                {
                    for (int i = 0; i < s.Trace.Count; ++i)
                    {
                        for (int j = 0; j < s.Trace.Page.Sources.Length; j++)
                        {
                            desk.Do(i, 2);
                            Measure(id + $"-compare-{i}-{j}-{calm}");
                        }
                        var line = s.Trace.Page.Lines[i];
                        string other = Array.Find(s.Trace.Page.Sources, p => p.Id != line.From).Id;
                        desk.TraceLine(i, pass == 0 && i == 0 ? other : line.From);
                    }
                }
                else
                {
                    for (int i = 0; i < s.Review.Count; ++i)
                    {
                        desk.Do(i, 0);
                        Measure(id + $"-ask-{i}-{calm}");
                        var change = s.Review.Proposal.Changes[i];
                        bool press = pass == 0 || (pass > 1 && change.Kind != Proposal.Kind.Smooth);
                        desk.Do(i, press ? 1 : 2);
                        Measure(id + $"-mark-{i}-{calm}");
                    }
                }
                Assert.IsTrue(desk.Send());
                Assert.Less(++pass, 5);
            }
            Assert.Fail(key + " did not finish");
        }
        static IEnumerator Still(string name, Action<string> sample, int frames = 3)
        {
            if (frames >= 6 && !name.StartsWith("inspect-"))
                yield return new WaitForSecondsRealtime(frames >= 8 ? .62f : .36f);
            int ticks = name.StartsWith("inspect-") ? frames : Mathf.Min(3, frames);
            for (int i = 0; i < ticks; ++i) yield return null;
            yield return new WaitForEndOfFrame();
            sample(name);
        }

        // These pages do not ship in the single-scene web player. Exercise them without
        // following any scene links, starting a film or writing a save.
        [UnityTest]
        public IEnumerator Bookplates()
        {
            report = new StreamWriter(Path.Combine(Logs, "extras-glyphs.jsonl"));
            EditorSceneManager.LoadSceneInPlayMode("Assets/Ochrebound/Scenes/CharacterSelect.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yield return null;
            var select = Object.FindAnyObjectByType<CharacterSelect>();
            Assert.IsNotNull(select);
            select.enabled = false;
            var atelier = select.Atelier;
            var catalog = Ochrebound.Core.Progress.Catalog.Milestone1();
            var progress = new Ochrebound.Core.Progress.Progression(catalog);
            void Sample(string name) => Measure(name, name);
            foreach (var size in Sizes)
            {
                yield return viewport.Set(size.w, size.h);
                Invoke(select, "PoseTitle", 0f);
                yield return Still("opening", Sample);
                Invoke(select, "PoseTitle", 1f);
                foreach (var person in select.Candidates)
                {
                    foreach (var c in select.Candidates) if (c.Line != null) c.Line.alpha = c == person ? 1 : 0;
                    yield return Still("choice-" + person.Id, Sample);
                    select.Prompt.alpha = 0;
                    atelier.Render(catalog, progress.State, person.Id);
                    atelier.gameObject.SetActive(true);
                    select.ShowCandidateLabels(person);
                    yield return Still("atelier-" + person.Id, Sample);
                    atelier.gameObject.SetActive(false);
                    select.ShowCandidateLabels(null);
                    Invoke(select, "PoseTitle", 1f);
                }
            }

            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                if (root.GetComponentInChildren<Camera>() == null) root.SetActive(false);
            var card = new GameObject("Threshold proof").AddComponent<ThresholdEnding>();
            card.enabled = false;
            Invoke(card, "EnsureCard");
            Invoke(card, "ShowCard", true);
            Field<UnityEngine.UI.Image>(card, "veil").color = Ink.Night;
            foreach (var size in Sizes)
            {
                yield return viewport.Set(size.w, size.h);
                for (int i = 0; i < ThresholdEnding.Options.Length; ++i)
                {
                    typeof(ThresholdEnding).GetProperty("Selected").SetValue(card, i);
                    Invoke(card, "Paint");
                    yield return Still("threshold-" + i, Sample);
                }
            }
            card.gameObject.SetActive(false);
            var film = new GameObject("Film proof").AddComponent<Ochrebound.Game.Cinema.FilmPlayer>();
            film.enabled = false;
            Invoke(film, "BuildCanvas");
            var hint = Field<TextMeshProUGUI>(film, "hint");
            hint.color = Ink.Vellum;
            foreach (var size in Sizes)
            {
                yield return viewport.Set(size.w, size.h);
                hint.text = "Hold to skip";
                yield return Still("film-hold", Sample);
                hint.text = "Press again to skip";
                yield return Still("film-press", Sample);
            }
            Object.Destroy(Field<RenderTexture>(film, "rt"));
            film.gameObject.SetActive(false);
            var home = new GameObject("Home proof").AddComponent<HomeFilm>();
            home.enabled = false;
            Invoke(home, "Build");
            Field<CanvasGroup>(home, "group").alpha = 1;
            Invoke(home, "SetKeyAlpha", 1f);
            foreach (var size in Sizes)
            {
                yield return viewport.Set(size.w, size.h);
                yield return Still("home-key", Sample);
            }
            home.gameObject.SetActive(false);   // like the card and the film: its key slip would sit over the next test's Desk
            Finish("extras");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator StreetKeys()
        {
            report = new StreamWriter(Path.Combine(Logs, "keys-glyphs.jsonl"));
            var device = InputGlyphs.Current;
            bool playStation = InputGlyphs.PlayStation;
            var settings = SettingsService.Current;
            int hour = settings.SunHour;
            bool clock = settings.HourFromClock;
            float dt = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = 1f / 24f;
                EditorSceneManager.LoadSceneInPlayMode("Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                yield return null;
                if (MenuRoot.Instance != null) MenuRoot.Instance.PageMode("wander");
                for (int i = 0; i < 40; i++) yield return null;
                var kids = Object.FindObjectsByType<PlatformerController>();
                var steps = DepthClimbPath.Instance;
                var arch = HomeArch.Instance;
                var place = PlaceLedger.Instance;
                var point = StreetInspections.Instance.Sites[0];
                Assert.AreEqual(2, kids.Length);
                InputGlyphs.Use(InputGlyphs.Scheme.Gamepad);
                Assert.AreEqual("X", point.Cue.text);
                Assert.AreEqual("D-pad up", steps.Glyph.text);
                Assert.AreEqual(steps.Glyph.text, arch.GlyphW.text);
                Assert.AreEqual("D-pad down", arch.GlyphS.text);
                InputGlyphs.Use(InputGlyphs.Scheme.Gamepad, true);
                Assert.AreEqual("Square", point.Cue.text);
                var key = point.Cue.GetComponentInChildren<SpriteRenderer>();
                Assert.AreEqual(SpriteDrawMode.Sliced, key.drawMode);
                Assert.AreSame(key.sprite, arch.GlyphW.GetComponentInChildren<SpriteRenderer>().sprite);
                float longWidth = key.size.x;
                InputGlyphs.Use(InputGlyphs.Scheme.Keyboard);
                Assert.AreEqual(GameControls.KeyShort("interact"), point.Cue.text);
                if (point.Cue.text.Length == 1) Assert.Greater(longWidth, key.size.x);
                foreach (var size in Sizes)
                {
                    yield return viewport.Set(size.w, size.h);
                    foreach (bool night in new[] { false, true })
                    {
                        SettingsService.Preview(s => { s.HourFromClock = false; s.SunHour = night ? 4 : 0; });
                        foreach (var cue in new[] { ("steps", steps.FootX, steps.Glyph), ("home", arch.CentreX, arch.GlyphW),
                                                    ("inspect", point.X, point.Cue) })
                        {
                            foreach (var kid in kids)
                            {
                                float x = cue.Item2 - (kid.GetComponent<Companion>() ? 1.2f : 0f);
                                var floor = Physics2D.Raycast(new Vector2(x, 9f), Vector2.down, 20f, kid.WorldMask);
                                Assert.IsNotNull(floor.collider);
                                kid.Teleport(new Vector2(x, floor.point.y));
                            }
                            for (int i = 0; i < 40; ++i) yield return null;
                            Field<Drift>(place, "drift").Snap(false);
                            yield return new WaitForEndOfFrame();
                            string name = "key-" + cue.Item1 + (night ? "-night" : "-day");
                            foreach (var kid in kids)
                            {
                                var animator = kid.GetComponent<CharacterAnimationDriver>();
                                if (animator == null || animator.Sprite == null) continue;
                                var body = animator.Sprite.bounds;
                                var ink = cue.Item3.GetComponent<MeshRenderer>().bounds;
                                Assert.IsFalse(Rect.MinMaxRect(body.min.x, body.min.y, body.max.x, body.max.y)
                                    .Overlaps(Rect.MinMaxRect(ink.min.x, ink.min.y, ink.max.x, ink.max.y)), name + " behind the character");
                            }
                            var slip = cue.Item3.GetComponentInChildren<SpriteRenderer>();
                            Assert.IsTrue(slip != null && slip.enabled && slip.color.a > .8f, name + " missing paper");
                            StringAssert.Contains("Unlit", slip.sharedMaterial.shader.name);
                            Measure(name, name);
                            Assert.IsTrue(cue.Item3.enabled && cue.Item3.color.a > .02f, $"{name} x {steps.Ishia.RenderPosition.x} target {cue.Item2} state {steps.State} blocked {PlayerInput2D.Blocked} menu {MenuRoot.Blocking} time {Time.timeScale} alpha {cue.Item3.color.a}");
                        }
                    }
                }
                Finish("keys");
            }
            finally
            {
                InputGlyphs.Use(device, playStation);
                SettingsService.Preview(s => { s.SunHour = hour; s.HourFromClock = clock; });
                Time.captureDeltaTime = dt;
            }
        }

        // Isolate wide displays so a slow GPU cannot consume five viewports' entire
        // timeout before checking the final page. Both sets still exercise every page.
        [UnityTest, Timeout(270000)]
        public IEnumerator Pages() => VisitPages(false, "pages", false);

        [UnityTest, Timeout(270000)]
        public IEnumerator PagesWide() => VisitPages(false, "pages-wide", true);

        [UnityTest, Timeout(270000)]
        public IEnumerator PagesReduced() => VisitPages(true, "calm", false);

        [UnityTest, Timeout(270000)]
        public IEnumerator PagesReducedWide() => VisitPages(true, "calm-wide", true);

        IEnumerator VisitPages(bool calm, string suite, bool wide)
        {
            report = new StreamWriter(Path.Combine(Logs, suite + "-glyphs.jsonl"));
            var settings = SettingsService.Current;
            int hour = settings.SunHour;
            bool clock = settings.HourFromClock;
            float dt = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .08f;
                EditorSceneManager.LoadSceneInPlayMode("Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity",
                    new LoadSceneParameters(LoadSceneMode.Single));
                yield return null;
                yield return null;
                if (!MenuRoot.Instance) typeof(MenuRoot).GetMethod("Boot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
                var menu = MenuRoot.Instance;
                var chronicle = menu.GetComponent<StoryChronicle>();
                var places = PlaceLedger.Instance;
                var inspect = StreetInspections.Instance;
                Assert.IsNotNull(places);
                Assert.IsNotNull(inspect);
                void Sample(string name) => Measure(name, calm ? null : name);
                var pages = typeof(MenuRoot).GetNestedType("Page", BindingFlags.NonPublic);
                object Page(string name) => Enum.Parse(pages, name);
                foreach (var size in Sizes)
                {
                    if ((size.w > 1920) != wide) continue;
                    yield return viewport.Set(size.w, size.h);
                    SettingsService.Preview(s => s.ReducedMotion = calm);
                    StoryService.Sandboxed();
                    foreach (var p in PlaceLedger.Places) p.Seen = false;
                    foreach (var n in FieldLedger.Notes) n.Seen = false;
                    if (places) Field<Drift>(places,"drift").Snap(false);
                    Set(inspect,"slipOn",false);
                    Invoke(menu, "ShowTitle", true);
                    yield return Still("title", Sample, 12);
                    var words = Field<WordList>(menu, "titleWords");
                    for (int i = 0; i < words.Items.Count; ++i)
                    {
                        words.Sel = i; words.Tick(1);
                        yield return Still("title-" + i, Sample, 1);
                    }
                    Invoke(menu, "OpenStory");
                    yield return Still("chapter", Sample, 8);
                    Invoke(menu, "CloseStory");
                    Invoke(menu, "OpenFolio", Page("Title"));
                    var sound = MenuRoot.Folio;
                    yield return Still("sound", Sample, 12);
                    for (int i = 0; i < SoundtrackCatalog.Shelf.Count; ++i)
                    {
                        sound.Choose(i);
                        yield return Still("sound-" + i, Sample, 4);
                        sound.Poster(true);
                        yield return Still("jacket-" + i, Sample, 8);
                        sound.Poster(false);
                        yield return Still("transport-" + i, Sample, 8);
                    }
                    Invoke(menu, "CloseFolio");
                    menu.PageMode("wander");
                    yield return new WaitForSecondsRealtime(.65f);
                    for (int i = 0; i < 12; i++) yield return null;
                    yield return (IEnumerator)menu.GetType().GetMethod("PauseIn", Private).Invoke(menu, new[] { Page("Pause") });
                    yield return Still("pause", Sample, 12);
                    words = Field<WordList>(menu,"pauseWords");
                    for (int i = 0; i < words.Items.Count; i++)
                    {
                        words.Sel = i; words.Tick(1);
                        yield return Still("pause-" + i, Sample, 1);
                    }
                    Invoke(menu, "OpenOptions", Page("Pause"));
                    var options = MenuRoot.OptionsPage;
                    yield return Still("options", Sample, 12);
                    for (int tab = 0; tab < 3; ++tab)
                    {
                        if (options.Tab != tab) options.Keys(0,0,false,false,1);
                        yield return Still("options-" + tab, Sample, 8);
                        for (int i = 0; i < options.RowCount + 2; i++)
                        {
                            options.Keys(1,0,false,false,0);
                            options.Tick(1,1);
                            Measure("options-" + tab + "-row-" + i);
                        }
                        if (tab == 2)
                        {
                            options.Show(true);
                            options.Keys(0,0,true,false,0);
                            yield return Still("rebind", Sample, 6);
                            options.CancelListen();
                        }
                    }
                    var was = settings.SunHour;
                    SettingsService.Preview(s => s.SunHour = (was + 1) % 5);
                    if (!SettingsService.Dirty) SettingsService.Preview(s => s.SunHour = (was + 2) % 5);
                    options.RequestClose();
                    Assert.IsTrue(options.Asking);
                    yield return Still("unsaved", Sample, 4);
                    options.RequestClose();
                    SettingsService.Preview(s => s.SunHour = was);
                    Invoke(menu, "CloseOptions");
                    yield return new WaitForSecondsRealtime(.65f);
                    Invoke(menu, "OpenLedger", Page("Pause"));
                    var ledger = MenuRoot.Ledger;
                    yield return Still("field", Sample, 12);
                    for (int n = 0; n <= DeskLessons.All.Length; n++)
                    {
                        if (n > 0) StoryService.JumpTo(DeskLessons.All[n - 1].Closed);
                        if (n == 1)
                        {
                            foreach (var place in PlaceLedger.Places) place.Seen = true;
                            foreach (var note in FieldLedger.Notes) note.Seen = true;
                            foreach (var place in LastHour.Places) StoryService.Record(StoryBeats.FolioPrefix + place.Id);
                        }
                        for (int tab = n > 1 ? 2 : 0; tab < (n == 0 ? 2 : 3); tab++)
                        {
                            ledger.SetTab(tab);
                            yield return Still("ledger-" + n + "-" + tab, Sample, 7);
                        }
                    }
                    Invoke(menu, "CloseLedger");
                    yield return new WaitForSecondsRealtime(.5f);
                    Invoke(menu, "Resume");
                    yield return new WaitForSecondsRealtime(.7f);
                    for (int i = 0; i < 10; i++) yield return null;
                    Field<Drift>(places, "drift").Snap(false);
                    StoryService.Sandboxed();
                    Set(inspect, "slipOn", false);
                    Field<CanvasGroup>(inspect, "slipGroup").alpha = 0;
                    chronicle.enabled = false;
                    chronicle.Opening(true, 0);
                    Field<CanvasGroup>(chronicle,"actGroup").alpha = 1;
                    yield return Still("chronicle", Sample);
                    Field<CanvasGroup>(chronicle,"actGroup").alpha = 0;
                    foreach (var beat in Field<StoryChronicle.Table>(chronicle,"table").beats)
                    {
                        Invoke(chronicle,"SetSlip",beat);
                        Field<CanvasGroup>(chronicle,"slipGroup").alpha = 1;
                        yield return Still("chronicle-" + beat.id, Sample, 2);
                    }
                    chronicle.Restart(false);
                    for (int i = 0; i < LastHour.Folios.Length; i++)
                    {
                        var folio = FolioReader.Show(LastHour.Folios[i], i+1, LastHour.Folios.Length, i+1 == LastHour.Folios.Length);
                        Set(folio,"writeAt",Time.unscaledTime-50);
                        yield return Still("reader-" + i, Sample, 7);
                        folio.Close();
                    }
                    yield return new WaitForSecondsRealtime(.45f);
                    foreach (bool night in new[] { false, true })
                    {
                        SettingsService.Preview(s => { s.HourFromClock = false; s.SunHour = night ? 4 : 0; });
                        for (int i = 0; i < 18; i++) yield return null;
                        var period = night ? "-night" : "-day";
                        foreach (var place in PlaceLedger.Places)
                        {
                            Invoke(places,"Show",place,Time.time);
                            Field<Drift>(places,"drift").Snap(true);
                            Set(places,"ruleK",1f);
                            yield return Still("place-" + place.Id + period, Sample, 2);
                        }
                        Field<Drift>(places,"drift").Snap(false);
                        foreach (var site in inspect.Sites)
                        {
                            if (site.Hidden || string.IsNullOrWhiteSpace(site.Title)) continue;
                            inspect.Inspect(site);
                            // Wait for the fade, then record the fully legible page for the visual proof.
                            var group = Field<CanvasGroup>(inspect, "slipGroup");
                            for (int f = 0; f < 50 && group.alpha < 1f; f++) yield return null;
                            Assert.AreEqual(1f, group.alpha, site.Id);
                            yield return Still("inspect-" + site.Id + period, Sample, 1);
                        }
                        Set(inspect, "slipOn", false);
                    }
                    ViewfinderMode.Open();
                    yield return Still("viewfinder", Sample, 9);
                    Set(ViewfinderMode.Instance, "marginStamp", true);
                    Invoke(ViewfinderMode.Instance, "RefreshFooter");
                    yield return Still("postcard", Sample, 6);
                    ViewfinderMode.Close();
                }
                Assert.That(samples, Is.GreaterThan(0), suite + " must measure visible text");
                Finish(suite);
            }
            finally
            {
                SettingsService.Preview(s => { s.SunHour = hour; s.HourFromClock = clock; });
                Time.captureDeltaTime = dt;
            }
        }
    }
}
#endif
