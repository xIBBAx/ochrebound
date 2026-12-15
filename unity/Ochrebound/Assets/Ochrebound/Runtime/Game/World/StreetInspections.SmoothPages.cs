using Ochrebound.Game.Menu;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Smooth pages (9 Dec 2026; docs/STORY.md, "The thumbprint" and rule 3, "A copy is not an understanding").
    ///
    /// Three sheets of Copyhouse paper have drifted down into the street. Each is a perfect copy of a line the quarter
    /// already holds (the lintel's oath, the baker's rule, the Unfinished Atlas) with one phrase wrong, and none carries a
    /// thumbprint. They are colder and cleaner than anything else in the painted street, which is the whole point: too clean
    /// to be real. Reading one (E) shows the copy in upright, evenly spaced letters with no print on the slip. Once the true
    /// line has been read at its own place, E again checks the page: the wrong phrase is struck in rubric, the true words
    /// written beside it in the siblings' hand, and Ishia's ochre print pressed onto the slip and onto the sheet in the street,
    /// where it stays. Before that, she can only say she needs the true words to check it against.
    ///
    /// The copies are made from the true lines here (Wrong replaces Right exactly once), so a copy can never drift away from
    /// its original when the original is rewritten. No new character motion, no sound, allocation-free per frame.
    /// </summary>
    public sealed partial class StreetInspections
    {
        /// <summary>QA and the Door's line: how many smooth pages have been checked, of how many.</summary>
        public static int SmoothChecked => Instance != null ? Instance.smoothChecked : 0;
        public static int SmoothTotal => Instance != null ? Instance.smoothTotal : 0;
        int smoothChecked, smoothTotal;

        const string DoorAfterPages = "Three smooth pages, three prints. Mum would have said the words by now.";
        // the page with no original (9 Dec 2026; docs/STORY.md Chapter 5 in miniature): Noor's hand, dated after the fire, and
        // a crossed-out line, which the Copyhouse never copies. Nothing is explained; the two of them do not agree.
        const string OrphanId = "copy_noor";
        const float OrphanX = 56.45f;
        const string OrphanNote = "Noor\u2019s hand, every loop of it, dated the spring after the fire: The thread holds. Keep writing. <s>We were wrong about the machine.</s>";
        const string OrphanIshia = "It\u2019s her hand. Every loop.";
        const string OrphanKai = "Copies don\u2019t keep crossings-out. This one did.";
        const string ArchAfterOrphan = "Of every door in the quarter, it came down at the one nobody can open.";
        /// <summary>QA: the page with no original is in the street, and has been read.</summary>
        public static bool OrphanHere => Instance != null && Instance.orphan != null;
        public static bool OrphanRead => Instance != null && Instance.orphan != null && Instance.orphan.Inspected > 0;
        Site orphan;
        const string RubricHex = "#9A3B22";
        const float SheetWidth = 0.27f, PrintPress = 0.34f;

        Sprite sheetSprite, sheetPrintSprite, sheetShadowSprite;

        // where they come from: now and then one more sheet drifts down out of the sky behind the street's roofs
        SpriteRenderer falling;
        Vector2 fallPos;
        float fallAt = -1f, fallPhase, fallNext = -1f;
        /// <summary>QA: how many sheets have drifted down over the street, and whether one is falling now.</summary>
        public static int PagesDrifted => Instance != null ? Instance.pagesDrifted : 0;
        public static bool PageFalling => Instance != null && Instance.falling != null && Instance.falling.enabled;
        public static Vector2 FallingAt => Instance != null ? Instance.fallPos : Vector2.zero;
        int pagesDrifted;
        const float FallOrder = -45f, FallOmega = 2f * Mathf.PI / 1.9f, FallSway = 0.42f, FallMaxAge = 26f;
        readonly System.Collections.Generic.List<Sheet> sheets = new System.Collections.Generic.List<Sheet>(3);

        sealed class Sheet
        {
            public Site Site;
            public Transform Root;
            public SpriteRenderer Paper, Print, Shadow;
            public float Lean, Seed;
            public bool Placed;
        }

        void BuildSmoothPages()
        {
            // each copy sits a few strides before or after its original, so the walk itself sets up the comparison
            AddSmooth("copy_lintel", 9.55f, "door", wrong: "from the world", right: "for the world",
                unread: "Too clean to be real. The true words are cut in stone somewhere close.",
                kaiBefore: "Every letter the same height. Nobody’s hand is that steady.",
                kaiAfter: "One word. That’s all a copy ever needs to get wrong.");
            AddSmooth("copy_oven", 24.55f, "oven", wrong: "after it comes out", right: "before it goes in",
                unread: "Too clean to be real. Whoever wrote the true one smells of bread.",
                kaiBefore: "It says the right things in the wrong order.",
                kaiAfter: "A print after baking is just a dent.");
            AddSmooth("copy_atlas", 53.35f, "mirek", wrong: "Neither carries a thumbprint.", right: "Both carry an ochre thumbprint.",
                unread: "Too clean to be real. The true notes are kept at the bookstall.",
                kaiBefore: "They copied Mum and Dad and left them out.",
                kaiAfter: "There. Now it’s theirs again.");
        }

        void AddSmooth(string id, float x, string source, string wrong, string right, string unread, string kaiBefore, string kaiAfter)
        {
            Site src = null;
            for (int i = 0; i < Sites.Count; i++) if (Sites[i].Id == source) src = Sites[i];
            if (src == null || src.Note.IndexOf(right, System.StringComparison.Ordinal) < 0
                || src.Note.IndexOf(right, System.StringComparison.Ordinal) != src.Note.LastIndexOf(right, System.StringComparison.Ordinal))
            {
                Debug.LogWarning($"[Ochrebound] smooth page {id}: \"{right}\" is not once in {source}'s line; the page is left out");
                return;
            }
            int before = Sites.Count;
            // the glyph's height is set when the sheet is laid on the stone (PlaceSheets)
            // after dark the copy reads the same (a copy never changes with the light), but the sheet is the palest thing
            // in the street, and the slip says so first
            string copy = src.Note.Replace(right, wrong);
            AddSite(id, "A SMOOTH PAGE", copy, x, 0.95f, new Vector2(x, 0f), night: "Paler than the moonlight on the stone. " + copy);
            if (Sites.Count == before) return;
            var s = Sites[Sites.Count - 1];
            s.Smooth = true; s.Source = source; s.Wrong = wrong; s.Right = right; s.Unread = unread;
            s.KaiNote = kaiBefore; s.KaiChecked = kaiAfter;
            smoothTotal++;
        }

        /// <summary>Once every copy is checked, one more sheet comes down out of the sky and settles by the Walled-Up Arch: a page
        /// with no original anywhere in the quarter, so it can never be checked.</summary>
        void AddOrphan(bool drop = true)
        {
            if (orphan != null) return;
            int before = Sites.Count;
            AddSite(OrphanId, "A SMOOTH PAGE", OrphanNote, OrphanX, 0.95f, new Vector2(OrphanX, 0f), night: "Paler than the moonlight on the stone. " + OrphanNote);
            if (Sites.Count == before) return;
            orphan = Sites[Sites.Count - 1];
            orphan.Smooth = true; orphan.Orphan = true; orphan.Unread = OrphanIshia; orphan.KaiNote = OrphanKai;
            PlaceSheets();
            if (drop) DropPage();                           // and the sky lets one more go, as if it were still falling
            Debug.Log("[Ochrebound] smooth pages: a page with no original has come down by the Walled-Up Arch");
        }

        /// <summary>The true line, read at its own place: only then can a copy of it be checked.</summary>
        public bool CanCheck(Site s)
        {
            if (s == null || !s.Smooth || s.Orphan || s.Source == null) return false;
            for (int i = 0; i < Sites.Count; i++) if (Sites[i].Id == s.Source) return Sites[i].Inspected > 0;
            return false;
        }

        /// <summary>Check a smooth page whose true line has been read (E on its open slip, or called directly in tests).</summary>
        public bool Check(Site s)
        {
            if (s == null || !s.Smooth || s.Checked || !CanCheck(s)) return false;
            s.Checked = true;
            s.CheckedAt = LiveClock.Time;
            smoothChecked++;
            Debug.Log($"[Ochrebound] smooth page {s.Id} checked against {s.Source} ({smoothChecked} of {smoothTotal})");
            if (smoothChecked == smoothTotal)
            {
                PlaceLedger.RememberWalked("oath");   // the title's creed carries the print from now on
                AddOrphan();
            }
            Inspect(s);                                     // the slip again, struck, corrected and printed
            return true;
        }

        /// <summary>The slip as this site wants it: a true place in the siblings' italic hand with its print, or a smooth page
        /// in cold upright letters with none until it is checked.</summary>
        void DressSlip(Site s, ref string aside, ref string speaker, ref bool kaiNear)
        {
            string k = GameControls.KeyShort("interact");
            if (string.IsNullOrEmpty(k)) k = "E";
            if (!s.Smooth)
            {
                if (slipItalic != null) slipBody.font = slipItalic;
                slipBody.characterSpacing = 0f;
                slipBody.fontStyle = TMPro.FontStyles.Normal;
                if (slipSeal != null) { slipSeal.color = Ink.A(Color.white, 0.62f); slipSeal.rectTransform.localScale = Vector3.one; }
                slipHint.text = $"{k}  ·  CLOSE";
                return;
            }
            if (slipUpright != null) slipBody.font = slipUpright;
            if (s.Orphan)
            {
                // nothing to check it against: she wants it to be real, he says it is a copy (each reading, the other one)
                slipBody.characterSpacing = 6f;
                bool hers = s.Inspected % 2 == 1;
                aside = hers ? s.Unread : s.KaiNote; speaker = hers ? "Ishia: " : "Kai: "; kaiNear = true;
                if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
                slipHint.text = $"{k}  \u00B7  CLOSE";
                return;
            }
            if (s.Checked)
            {
                // checked, the page is theirs: their italic hand, the wrong words struck in rubric and the true ones beside
                if (slipItalic != null) slipBody.font = slipItalic;
                slipBody.characterSpacing = 0f;
                slipBody.text = SourceNote(s).Replace(s.Right, $"<color={RubricHex}><s>{s.Wrong}</s> {s.Right}</color>");
                aside = s.KaiChecked; speaker = "Kai: ";
                slipHint.text = $"CHECKED  ·  {smoothChecked} OF {smoothTotal}";
                // the print is pressed in by TickSheets (its scale and opacity follow CheckedAt)
            }
            else
            {
                slipBody.characterSpacing = 6f;              // the copy's letters: even, upright, a little too regular
                bool can = CanCheck(s);
                if (can) { aside = s.KaiNote; speaker = "Kai: "; }
                else { aside = s.Unread; speaker = "Ishia: "; kaiNear = true; }
                if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
                slipHint.text = can ? $"{k}  ·  CHECK IT" : $"{k}  ·  CLOSE";
            }
        }

        string SourceNote(Site s)
        {
            for (int i = 0; i < Sites.Count; i++) if (Sites[i].Id == s.Source) return Sites[i].Note;
            return s.Note;
        }

        // ---- the sheets in the street ----

        void PlaceSheets()
        {
            if (sheetSprite == null) MakeSheetSprites();
            for (int i = 0; i < Sites.Count; i++)
            {
                var s = Sites[i];
                if (!s.Smooth || FindSheet(s) != null) continue;
                var root = new GameObject($"Smooth page ({s.Id})").transform; root.SetParent(transform, false);
                var sh = new Sheet { Site = s, Root = root, Seed = (s.X * 7.31f) % 6.283f, Lean = (i % 2 == 0 ? -1f : 1f) * (11f + (s.X % 3f)) };
                sh.Shadow = Renderer(root, "shadow", sheetShadowSprite, -20, new Color(0.10f, 0.07f, 0.05f, 0.26f));
                sh.Shadow.transform.localScale = new Vector3(0.62f, 0.10f, 1f);
                var paperT = new GameObject("paper").transform; paperT.SetParent(root, false);
                sh.Paper = paperT.gameObject.AddComponent<SpriteRenderer>();
                sh.Paper.sprite = sheetSprite; sh.Paper.sortingOrder = -19; sh.Paper.color = Color.white;
                sh.Print = Renderer(paperT, "print", sheetPrintSprite, -18, new Color(1f, 1f, 1f, 0f));
                sh.Print.transform.localPosition = new Vector3(0.04f, 0.11f, 0f);
                sh.Print.transform.localRotation = Quaternion.Euler(0f, 0f, 9f);
                sheets.Add(sh);
            }
            for (int i = 0; i < sheets.Count; i++) Lay(sheets[i]);
            if (falling == null && smoothTotal > 0)
            {
                var fGo = new GameObject("Smooth page (drifting)"); fGo.transform.SetParent(transform, false);
                falling = fGo.AddComponent<SpriteRenderer>(); falling.sprite = sheetSprite; falling.sortingOrder = (int)FallOrder; falling.enabled = false;
                fallNext = LiveClock.Time + Random.Range(35f, 70f);     // the first a while after arriving, never at once
            }
        }

        /// <summary>Let one sheet go above the view now (the drift's own timer does this every minute or two; tests call it).</summary>
        public void DropPage()
        {
            var cam = Camera.main;
            if (falling == null || cam == null || !cam.orthographic) return;
            float top = cam.transform.position.y + cam.orthographicSize;
            float wind = WindService.At(new Vector2(cam.transform.position.x, top)).x;
            // released upwind of the middle, so the breeze carries it across the view as it falls
            fallPos = new Vector2(cam.transform.position.x - Mathf.Sign(wind == 0f ? 1f : wind) * Random.Range(0.5f, 3.5f), top + 0.45f);
            fallAt = LiveClock.Time; fallPhase = Random.Range(0f, 6.283f);
            falling.enabled = true; falling.color = Color.white;
            pagesDrifted++;
        }

        /// <summary>Paper falls the way paper does: it glides side to side, steepest and quickest through the middle of each
        /// swing, turning edge-on and pitching up at each end before it slips back the other way, and the wind carries it.</summary>
        bool pageInTitle;

        void TickFalling(float t, bool reduced, float calm, float dt)
        {
            if (falling == null) return;
            if (TitleWindow.PageAge >= 0f && !reduced)
            {
                var eye = Camera.main;
                if (eye != null)
                {
                    pageInTitle = true;
                    SmoothPageDrift.InTitle(falling, eye, TitleWindow.PageAge);
                    return;
                }
            }
            if (pageInTitle)
            {
                pageInTitle = false;
                falling.enabled = false;
                falling.transform.localScale = Vector3.one;
                falling.transform.localRotation = Quaternion.identity;
            }
            bool quiet = reduced || MenuRoot.Blocking || (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet);
            if (!falling.enabled)
            {
                if (fallNext > 0f && t >= fallNext && !quiet) { DropPage(); }
                if (fallNext > 0f && t >= fallNext) fallNext = t + Random.Range(70f, 140f);
                return;
            }
            float age = t - fallAt;
            var cam = Camera.main;
            float bottom = cam != null ? cam.transform.position.y - cam.orthographicSize : -10f;
            if (reduced || age > FallMaxAge || fallPos.y < bottom - 0.5f) { falling.enabled = false; return; }
            float phi = FallOmega * age + fallPhase;
            float c = Mathf.Cos(phi);
            float wind = WindService.At(fallPos).x * 0.32f * calm;
            fallPos.x += (FallSway * FallOmega * c + wind) * dt;
            fallPos.y -= (0.34f + 0.52f * c * c) * dt;
            falling.transform.position = new Vector3(fallPos.x, fallPos.y, 0f);
            falling.transform.localRotation = Quaternion.Euler(0f, 0f, -26f * c + 9f * Mathf.Sin(2f * phi));
            falling.transform.localScale = new Vector3(0.62f + 0.38f * Mathf.Abs(c), 1f, 1f);   // edge-on at each turn
            var tint = Color.Lerp(Color.white, new Color(0.80f, 0.84f, 0.94f), SceneLighting.Night);
            tint.a = Mathf.Clamp01(age / 0.8f);
            falling.color = tint;
        }

        Sheet FindSheet(Site s)
        {
            for (int i = 0; i < sheets.Count; i++) if (sheets[i].Site == s) return sheets[i];
            return null;
        }

        /// <summary>The street's paving under x: the lowest stone top on the children's own solids (the walkway, stair, landing
        /// and road boxes have nothing beneath them; anything higher, a ledge or a terrace, is not where paper settles).</summary>
        float PavingAt(float x)
        {
            int mask = ishia != null ? ishia.WorldMask.value : 1 << 8;        // the world layer (ProjectSetup.WorldLayer)
            var hits = Physics2D.RaycastAll(new Vector2(x, 18f), Vector2.down, 36f, mask);
            float y = float.PositiveInfinity;
            for (int i = 0; i < hits.Length; i++)
                if (!hits[i].collider.isTrigger && hits[i].distance > 0f && hits[i].point.y < y) y = hits[i].point.y;
            return float.IsPositiveInfinity(y) ? float.NegativeInfinity : y;
        }

        /// <summary>Set a sheet down on the paving under its x, leaning where it caught.</summary>
        void Lay(Sheet sh)
        {
            if (sh.Placed) return;
            float y = PavingAt(sh.Site.X);
            if (float.IsNegativeInfinity(y))
            {
                sh.Root.gameObject.SetActive(false);
                return;                                     // tried again once the children are near (TickSheets)
            }
            sh.Root.gameObject.SetActive(true);
            sh.Root.position = new Vector3(sh.Site.X, y, 0f);
            sh.Paper.transform.localRotation = Quaternion.Euler(0f, 0f, sh.Lean);
            sh.Site.CuePos = new Vector2(sh.Site.X, y + 0.78f);
            if (sh.Site.Cue != null) sh.Site.Cue.transform.position = new Vector3(sh.Site.X, y + 0.78f, 0f);
            if (sh.Site.CueHalo != null) sh.Site.CueHalo.transform.position = new Vector3(sh.Site.X, y + 0.78f, 0f);
            sh.Placed = true;
        }

        void TickSheets(float dt, float udt)
        {
            if (sheets.Count == 0) return;
            bool reduced = SettingsService.Current.ReducedMotion;
            float calm = GlobalWindField.Instance != null ? GlobalWindField.Instance.EffectiveCalm : 1f;
            float t = LiveClock.Time;
            // by moonlight the paper is still the palest thing in the street, but moonlit, never a white card glaring at night
            var paperTint = Color.Lerp(Color.white, new Color(0.80f, 0.84f, 0.94f), SceneLighting.Night);
            for (int i = 0; i < sheets.Count; i++)
            {
                var sh = sheets[i];
                // copy_lintel lies in the hero frame. Reveal the entire object,
                // including its contact shadow, only in the last 350 ms.
                float exposure = sh.Site.Id == "copy_lintel" ? TitleWindow.Paper : 1f;
                paperTint.a = exposure;
                sh.Paper.color = paperTint;
                if (sh.Shadow.color.a != 0.26f * exposure)
                    sh.Shadow.color = new Color(0.10f, 0.07f, 0.05f, 0.26f * exposure);
                if (!sh.Placed)
                {
                    if (ishia != null && Mathf.Abs(ishia.RenderPosition.x - sh.Site.X) < 14f) Lay(sh);
                    if (!sh.Placed) continue;
                }
                // the wind lifts the free corner a little: never enough to carry it off, the stone holds its foot
                if (!reduced)
                {
                    var p = sh.Root.position;
                    float w = Mathf.Clamp(Mathf.Abs(WindService.At(new Vector2(p.x, p.y + 0.3f)).x) / 1.6f, 0.25f, 1.6f) * calm;
                    float a = sh.Lean + w * (2.4f * Mathf.Sin(t * 2.31f + sh.Seed) + 1.1f * Mathf.Sin(t * 5.7f + sh.Seed * 2f));
                    sh.Paper.transform.localRotation = Quaternion.Euler(0f, 0f, a);
                }
                // the print presses in: a little large, then down onto the paper, and it stays
                if (sh.Site.Checked)
                {
                    float u = Mathf.Clamp01((t - sh.Site.CheckedAt) / PrintPress);
                    float e = 1f - (1f - u) * (1f - u);
                    sh.Print.color = new Color(1f, 1f, 1f, 0.92f * e * exposure);
                    float sc = Mathf.Lerp(1.38f, 1f, e);
                    sh.Print.transform.localScale = new Vector3(sc, sc, 1f);
                }
            }
            TickFalling(t, reduced, calm, dt);
            // the same press on the open slip
            if (slipOn && shownSite != null && shownSite.Smooth && shownSite.Checked && slipSeal != null)
            {
                float u = Mathf.Clamp01((t - shownSite.CheckedAt) / PrintPress);
                float e = 1f - (1f - u) * (1f - u);
                slipSeal.color = Ink.A(Color.white, 0.62f * e);
                float sc = Mathf.Lerp(1.45f, 1f, e);
                slipSeal.rectTransform.localScale = new Vector3(sc, sc, 1f);
            }
        }

        SpriteRenderer Renderer(Transform parent, string name, Sprite sp, int order, Color c)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order; sr.color = c;
            return sr;
        }

        /// <summary>A Copyhouse sheet: cold white paper, ruled with perfectly even lines of type, one corner curled by the
        /// fall; and the ochre print and soft ground shadow that go with it.</summary>
        void MakeSheetSprites()
        {
            const int W = 72, H = 96, Curl = 17;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Smooth page", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[W * H];
            var paper = new Color(0.936f, 0.942f, 0.947f);              // colder and whiter than any parchment in the street
            var type = new Color(0.50f, 0.51f, 0.53f);
            uint seed = 2166136261u;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    seed = (seed ^ (uint)(x * 73856093 ^ y * 19349663)) * 16777619u;
                    float grain = ((seed >> 8) & 255) / 255f - 0.5f;          // the paper's fibre, faint
                    // the curl: the top right corner folds back along the diagonal
                    float fold = (x + y) - (W + H - Curl);
                    if (fold > 0f && x > W - Curl - 1 && y > H - Curl - 1)
                    {
                        if (fold > Curl * 0.5f) { px[y * W + x] = new Color32(0, 0, 0, 0); continue; }
                        float back = Mathf.Lerp(0.84f, 0.91f, fold / (Curl * 0.5f)) + grain * 0.01f;
                        px[y * W + x] = new Color(back, back * 1.003f, back * 1.008f, 1f);
                        continue;
                    }
                    Color c = paper;
                    // the copy's type: rows of words all the same length with the same gaps, light at this distance; the
                    // regularity, not the darkness, is what gives it away (a hand never sets a line like this)
                    int row = H - 11 - y;
                    if (x >= 8 && x < W - 8 && row >= 0 && y >= 13 && row % 7 == 0)
                    {
                        int line = row / 7;
                        int end = (line % 4 == 3) ? W - 26 : W - 8;
                        bool word = ((x - 8) % 9) < 7;
                        if (x < end && word) c = Color.Lerp(paper, type, 0.36f);
                    }
                    float shade = 0.028f * Mathf.Clamp01(1f + fold / 26f) + 0.018f * (1f - y / (float)H) - grain * 0.014f;
                    c = new Color(c.r - shade, c.g - shade, c.b - shade * 0.85f, 1f);
                    if (x == 0 || y == 0 || x == W - 1 || y == H - 1) c.a = 0.6f;
                    px[y * W + x] = c;
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            sheetSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), W / SheetWidth);
            sheetSprite.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(tex); ownedAssets.Add(sheetSprite);

            var print = Ink.Thumbprint();
            sheetPrintSprite = Sprite.Create(print, new Rect(0, 0, print.width, print.height), new Vector2(0.5f, 0.5f), print.width / 0.10f);
            sheetPrintSprite.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(sheetPrintSprite);

            sheetShadowSprite = SoftGlowSprite(32);
        }
    }
}
