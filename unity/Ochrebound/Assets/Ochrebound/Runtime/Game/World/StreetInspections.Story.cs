using Ochrebound.Core.Story;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Story;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Chapter 1 in the street (10 Dec 2026; docs/STORY.md "The Desk wakes", and "Three threads, three clocks").
    ///
    /// The prologue is the smooth pages (StreetInspections.SmoothPages.cs): three copies checked, and the page in Noor's
    /// hand read by the Walled-Up Arch. The moment that page is read, far back along the street there is one indignant
    /// yowl from the press, and Comma is gone from her stack: beside the press a hatch in the paving stands propped open,
    /// lamplight coming up out of it. E there, then E again, goes down to the Listening Desk (ListeningDesk.cs). Comma is
    /// down there on the warm roll until the chapter is done, and then she is back on the top sheet as if she had never
    /// left it.
    ///
    /// After the chapter, the Last Hour: four folded pages of the Unfinished Atlas lie low in the quarter (the well's lip,
    /// the smithy door at night only, the dye-makers' first tread by day only, a loose cobble facing the Eastern Scar).
    /// Whichever is found first holds the last thing the parents wrote, and every one after is earlier (LastHour). E reads
    /// how it lies, E again unfolds it (FolioReader.cs); it is kept in the Field Ledger's third leaf.
    ///
    /// Every beat is recorded through StoryService, so the street comes back as the story left it: on a new load the
    /// checked pages keep their prints, the page in Noor's hand lies by the arch, the hatch stands open and Comma is away
    /// exactly while she should be. Allocation-free per frame.
    /// </summary>
    public sealed partial class StreetInspections
    {
        const string HatchId = "hatch";
        const float HatchOffset = 1.35f;
        /// <summary>QA: where the hatch is (NaN before the street knows), and whether it is open in the street now.</summary>
        public static float HatchX => Instance != null && Instance.hatch != null ? Instance.hatch.X : float.NaN;
        public static bool HatchShown => Instance != null && Instance.hatch != null && !Instance.hatch.Hidden;
        /// <summary>QA: the site of the folio at a Last Hour place (null if there is none).</summary>
        public Site FolioSite(string placeId) { for (int i = 0; i < Sites.Count; i++) if (Sites[i].Folio == placeId) return Sites[i]; return null; }
        public Site HatchSite => hatch;

        Site hatch, news;
        Transform hatchRoot;
        SpriteRenderer hatchDoor, hatchGlow, hatchShaft;
        bool hatchPlaced, newsPending, returnPending, deskWasOpen, chapterDoneAtLoad;
        float newsAt = -1f, openDeskAt = -1f;
        string newsKind;
        Sprite hatchSprite, scrapSprite;
        readonly SpriteRenderer[] scraps = new SpriteRenderer[4];
        readonly bool[] scrapPlaced = new bool[4];

        const string HatchFirst = "Beside the press, a hatch in the paving stands propped open. Eleven steps go down into a warm draught that smells of paper-dust.";
        const string HatchWaiting = "The hatch beside the press, still propped open. Down there, the Desk is waiting to be answered.";
        const string HatchAfter = "The hatch to the cellar under the press. Down there, the Desk is still listening.";
        const string PressAway = "The top sheet is still warm, and Comma is not on it. Beside the press, the hatch stands open.";
        const string FolioKai = "Dad folded everything in four. Even shopping lists.";

        void BuildStory()
        {
            AddSite(HatchId, "THE HATCH", HatchFirst, HatchOffset + 4.46f, 0.8f, new Vector2(HatchOffset + 4.46f, 4.2f),
                kaiDay: "Comma went down there. Of course she did.", kaiNight: "There’s a lamp lit down there. Somebody lit it.");
            hatch = Sites[Sites.Count - 1];
            hatch.Hidden = true;
            for (int i = 0; i < LastHour.Places.Length; i++)
            {
                var p = LastHour.Places[i];
                AddSite("folio_" + p.Id, "A FOLDED PAGE", p.Lies, p.X, 0.85f, new Vector2(p.X, 0f), kaiDay: FolioKai, kaiNight: FolioKai);
                var s = Sites[Sites.Count - 1];
                s.Folio = p.Id; s.Hidden = true;
            }
            // the news slips are no place in the street: they are shown when something happens somewhere else
            news = new Site { Id = "news", Title = "THE PRESSHOUSE", X = float.NaN };
        }

        /// <summary>Bring the street back to where the story stands (on every load).</summary>
        void RestoreStory()
        {
            var st = StoryService.Story;
            SyncToStory();
            chapterDoneAtLoad = st.Has(StoryBeats.ChapterDone);
            CommaCat.Presence = CommaAway(st) ? 0f : 1f;
            // the hatch: its X follows the press's Comma (aligned in Start, just before this)
            if (Sites.Count > 0)
            {
                hatch.X = Sites[0].X + HatchOffset;
                hatch.CuePos = new Vector2(hatch.X, hatch.CuePos.y);
            }
            MakeStorySprites();
            PlaceHatch();
            for (int i = 0; i < scraps.Length; i++) PlaceScrap(i);
            StoryService.Recorded += OnStoryBeat;
            if (st.Ledger.Count > 0) Debug.Log($"[Ochrebound] story: the street picks up at {st.Ledger[st.Ledger.Count - 1].Id}");
        }

        void ForgetStory() { StoryService.Recorded -= OnStoryBeat; }

        /// <summary>The smooth pages as the story has them: checked and printed once the story says so (a new load, or the
        /// title's STORY walking the prologue for the player), the page in Noor's hand by the arch, already read. Idempotent.</summary>
        void SyncToStory()
        {
            var st = StoryService.Story;
            if (st.Has(StoryBeats.SmoothAll) && smoothTotal > 0)
            {
                for (int i = 0; i < Sites.Count; i++)
                {
                    var s = Sites[i];
                    if (!s.Smooth || s.Orphan || s.Checked) continue;
                    s.Checked = true; s.CheckedAt = -100f;           // the print is already pressed in
                }
                smoothChecked = smoothTotal;
                AddOrphan(drop: false);
            }
            if (st.Has(StoryBeats.OrphanRead) && orphan != null && orphan.Inspected == 0) orphan.Inspected = 1;
        }

        static bool CommaAway(StoryLedger st) => st.Has(StoryBeats.HatchOpen) && !st.Has(StoryBeats.ChapterDone);

        void OnStoryBeat(string beat)
        {
            SyncToStory();
            // the yowl is heard only when the player finds the page themselves (the title's STORY goes straight down)
            if (beat == StoryBeats.HatchOpen && !StoryService.OpenDeskOnArrival) { newsPending = true; newsKind = "yowl"; newsAt = LiveClock.Time + 1.2f; }
        }

        /// <summary>The story's E: down the hatch from its open slip, or a folded page unfolded from its open slip.</summary>
        bool StoryPress(Site s)
        {
            if (s == hatch && !s.Hidden)
            {
                slipOn = false;
                ListeningDesk.Descend();
                return true;
            }
            if (s.Folio != null && !s.Hidden)
            {
                slipOn = false;
                ReadFolio(s);
                return true;
            }
            return false;
        }

        /// <summary>Unfold a folded page (E on its open slip, or called directly in tests): its words are the next in the hour
        /// read backwards, whichever place it lay at.</summary>
        public bool ReadFolio(Site s)
        {
            if (s == null || s.Folio == null) return false;
            if (!StoryService.Record(StoryBeats.FolioPrefix + s.Folio)) return false;
            var st = StoryService.Story;
            int found = st.FoliosFound().Count;
            s.Hidden = true;                                 // picked up: it goes into the ledger, not back on the stone
            FolioReader.Show(st.FolioAt(s.Folio), found, LastHour.Places.Length, found == LastHour.Places.Length);
            return true;
        }

        void DressStory(Site s, ref string aside, ref string speaker, ref bool kaiNear)
        {
            string k = GameControls.KeyShort("interact");
            if (string.IsNullOrEmpty(k)) k = "E";
            var st = StoryService.Story;
            if (s == hatch)
            {
                slipBody.text = st.Has(StoryBeats.ChapterDone) ? HatchAfter : st.Has(StoryBeats.DeskFound) ? HatchWaiting : HatchFirst;
                if (st.Has(StoryBeats.ChapterDone)) { aside = "It said to write whenever we need to."; speaker = "Kai: "; }
                else if (st.Has(StoryBeats.DeskFound)) { aside = "We left it in the middle of a sentence."; speaker = "Ishia: "; kaiNear = true; }
                slipHint.text = $"{k}  ·  GO DOWN";
                if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
            }
            else if (s.Folio != null)
            {
                slipHint.text = $"{k}  ·  READ IT";
                if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
            }
            else if (s.Id == "press" && CommaCat.Presence < 0.5f)
            {
                slipBody.text = PressAway;
                aside = "She never leaves the press."; speaker = "Kai: ";
            }
            else if (s == news)
            {
                kaiNear = true;
                if (newsKind == "yowl")
                {
                    slipBody.text = "Back along the street, from the press: one indignant yowl, then nothing.";
                    aside = "Somebody moved her page."; speaker = "Kai: ";
                }
                else
                {
                    slipBody.text = "Comma is back on the top sheet as if she had never left it.";
                    aside = "Dad folded everything in four. Look low."; speaker = "Ishia: ";
                }
            }
        }

        void TickStory(float dt)
        {
            var st = StoryService.Story;
            // the watcher: the prologue's beats as the smooth pages record them
            if (smoothTotal > 0 && smoothChecked == smoothTotal && !st.Has(StoryBeats.SmoothAll)) StoryService.Record(StoryBeats.SmoothAll);
            if (OrphanRead && !st.Has(StoryBeats.OrphanRead))
            {
                StoryService.Record(StoryBeats.OrphanRead);
                StoryService.Record(StoryBeats.HatchOpen);           // and far back along the street, Comma is gone
            }

            bool hatchOpen = st.Has(StoryBeats.HatchOpen);
            hatch.Hidden = !hatchOpen || !hatchPlaced;
            bool away = CommaAway(st);
            CommaCat.Presence = Mathf.MoveTowards(CommaCat.Presence, away ? 0f : 1f, dt / 0.6f);

            // the Desk shut behind them after the chapter: Comma is home, and the hunt for the hour starts
            bool deskOpen = ListeningDesk.IsOpen;
            if (deskWasOpen && !deskOpen && st.Has(StoryBeats.ChapterDone) && !chapterDoneAtLoad && !returnPending)
            {
                returnPending = true; chapterDoneAtLoad = true;
                newsPending = true; newsKind = "home"; newsAt = LiveClock.Time + 1.0f;
            }
            deskWasOpen = deskOpen;
            if (newsPending && LiveClock.Time >= newsAt && !slipOn && !MenuRoot.Blocking && !PlayerInput2D.Locked)
            {
                newsPending = false;
                Inspect(news);
            }

            // the title's STORY: once the children are in the street (and the menu's gold is lifting), down they go
            if (StoryService.OpenDeskOnArrival && ishia != null && !MenuRoot.Blocking)
            {
                if (openDeskAt < 0f) openDeskAt = Time.unscaledTime + 1.5f;
                else if (Time.unscaledTime >= openDeskAt)
                {
                    StoryService.OpenDeskOnArrival = false; openDeskAt = -1f;
                    ListeningDesk.Descend();
                }
            }

            // the hatch's lamplight breathes; the folded pages show only after the chapter, at their hour, until picked up
            if (!hatchPlaced && hatchOpen && ishia != null && Mathf.Abs(ishia.RenderPosition.x - hatch.X) < 16f) PlaceHatch();
            if (hatchRoot != null)
            {
                bool on = hatchOpen && hatchPlaced;
                if (hatchRoot.gameObject.activeSelf != on) hatchRoot.gameObject.SetActive(on);
                if (on)
                {
                    float t = LiveClock.Time;
                    bool calm = SettingsService.Current.ReducedMotion;
                    float breath = calm ? 1f : 0.86f + 0.1f * Mathf.Sin(t * 1.9f) + 0.04f * Mathf.Sin(t * 5.3f + 0.7f);
                    float night = SceneLighting.Night;
                    hatchGlow.color = new Color(1f, 0.80f, 0.50f, (0.38f + 0.32f * night) * breath);
                    hatchShaft.color = new Color(1f, 0.86f, 0.60f, (0.12f + 0.20f * night) * breath);
                    hatchDoor.color = Color.Lerp(Color.white, new Color(0.62f, 0.62f, 0.74f), night * 0.8f);
                }
            }
            bool done = st.Has(StoryBeats.ChapterDone);
            bool isNight = SceneLighting.Night > 0.5f;
            int fi = 0;
            for (int i = 0; i < Sites.Count; i++)
            {
                var s = Sites[i];
                if (s.Folio == null) continue;
                var place = LastHour.PlaceById(s.Folio);
                bool show = done && place != null && LastHour.Shows(place, isNight) && !st.Has(StoryBeats.FolioPrefix + s.Folio);
                s.Hidden = !show || fi >= scraps.Length || !scrapPlaced[fi];
                if (fi < scraps.Length)
                {
                    if (show && !scrapPlaced[fi] && ishia != null && Mathf.Abs(ishia.RenderPosition.x - s.X) < 14f) PlaceScrap(fi);
                    var sr = scraps[fi];
                    if (sr != null)
                    {
                        bool on = show && scrapPlaced[fi];
                        if (sr.enabled != on) sr.enabled = on;
                        if (on) sr.color = Color.Lerp(new Color(0.98f, 0.95f, 0.88f), new Color(0.80f, 0.82f, 0.92f), SceneLighting.Night);
                    }
                }
                fi++;
            }
        }

        // ---- the hatch and the folded pages on the stone ----

        void PlaceHatch()
        {
            if (hatchRoot == null || ishia == null) return;
            float y = PavingAt(hatch.X);
            if (float.IsNegativeInfinity(y)) return;
            hatchRoot.position = new Vector3(hatch.X, y, 0f);
            hatch.CuePos = new Vector2(hatch.X, y + 0.95f);
            if (hatch.Cue != null) hatch.Cue.transform.position = new Vector3(hatch.X, y + 0.95f, 0f);
            if (hatch.CueHalo != null) hatch.CueHalo.transform.position = new Vector3(hatch.X, y + 0.95f, 0f);
            hatchPlaced = true;
        }

        void PlaceScrap(int i)
        {
            if (i >= scraps.Length || scraps[i] == null || ishia == null) return;
            var p = LastHour.Places[i];
            var s = FolioSite(p.Id);
            if (s == null) return;
            float y = PavingAt(s.X);
            if (float.IsNegativeInfinity(y)) return;
            scraps[i].transform.position = new Vector3(s.X, y + 0.015f, 0f);
            s.CuePos = new Vector2(s.X, y + 0.7f);
            if (s.Cue != null) s.Cue.transform.position = new Vector3(s.X, y + 0.7f, 0f);
            if (s.CueHalo != null) s.CueHalo.transform.position = new Vector3(s.X, y + 0.7f, 0f);
            scrapPlaced[i] = true;
        }

        void MakeStorySprites()
        {
            if (hatchSprite != null) return;
            // the hatch's door: oak boards on two iron straps, propped open and leaning back from the hole
            const int W = 52, H = 64;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Cellar hatch", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[W * H];
            Color oak = new Color32(0x6B, 0x47, 0x2B, 0xFF), oakDark = new Color32(0x3F, 0x29, 0x18, 0xFF), iron = new Color32(0x2B, 0x26, 0x24, 0xFF);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int board = x / 13;
                    bool seam = x % 13 == 0;
                    uint hs = (uint)(x * 7919 + y * 104729 + board * 31) ^ 0x9E3779B9u; hs = (hs ^ (hs >> 16)) * 0x7feb352du;
                    float grain = 0.08f * Mathf.Sin(y * 0.55f + board * 2.1f + x * 0.15f) + 0.05f * (((hs >> 8) & 255) / 255f - 0.5f);
                    Color c = Color.Lerp(oak, oakDark, 0.35f + grain + (board % 2) * 0.08f);
                    if (seam) c = oakDark;
                    if ((y >= 10 && y < 14) || (y >= H - 16 && y < H - 12)) c = Color.Lerp(iron, oakDark, 0.2f);
                    if (x == 0 || x == W - 1 || y == 0 || y == H - 1) c.a = 0.7f;
                    px[y * W + x] = c;
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            hatchSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0f), W / 0.78f);
            hatchSprite.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(tex); ownedAssets.Add(hatchSprite);

            var root = new GameObject("Cellar hatch").transform; root.SetParent(transform, false);
            hatchRoot = root;
            var glowSp = SoftGlowSprite(64);
            hatchGlow = Renderer(root, "lamplight", glowSp, -21, new Color(1f, 0.8f, 0.5f, 0.4f));
            hatchGlow.transform.localScale = new Vector3(0.95f, 0.36f, 1f);
            hatchGlow.transform.localPosition = new Vector3(0.12f, 0.02f, 0f);
            hatchShaft = Renderer(root, "light coming up", glowSp, -22, new Color(1f, 0.86f, 0.6f, 0.15f));
            hatchShaft.transform.localScale = new Vector3(0.42f, 1.35f, 1f);
            hatchShaft.transform.localPosition = new Vector3(0.16f, 0.55f, 0f);
            hatchDoor = Renderer(root, "door", hatchSprite, -19, Color.white);
            hatchDoor.transform.localPosition = new Vector3(-0.2f, 0f, 0f);
            hatchDoor.transform.localRotation = Quaternion.Euler(0f, 0f, 21f);
            root.gameObject.SetActive(false);

            // a folded page: rag paper in four, the fold a shade darker, a line of ink showing through
            const int SW = 30, SH = 20;
            var st = new Texture2D(SW, SH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Folded page", hideFlags = HideFlags.HideAndDontSave };
            var sp = new Color32[SW * SH];
            Color rag = new Color32(0xF1, 0xE4, 0xC8, 0xFF), crease = new Color32(0xCC, 0xB4, 0x8A, 0xFF), inkC = new Color32(0x6A, 0x55, 0x48, 0xFF);
            for (int y = 0; y < SH; y++)
                for (int x = 0; x < SW; x++)
                {
                    Color c = rag;
                    if (x == SW / 2) c = crease;
                    if ((y == 6 || y == 11) && x > 3 && x < SW - 4 && x % 5 != 0) c = Color.Lerp(rag, inkC, 0.35f);
                    c *= 1f - 0.12f * (1f - y / (float)SH);
                    c.a = (x == 0 || y == 0 || x == SW - 1 || y == SH - 1) ? 0.55f : 1f;
                    sp[y * SW + x] = c;
                }
            st.SetPixels32(sp); st.Apply(false, true);
            scrapSprite = Sprite.Create(st, new Rect(0, 0, SW, SH), new Vector2(0.5f, 0f), SW / 0.24f);
            scrapSprite.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(st); ownedAssets.Add(scrapSprite);
            for (int i = 0; i < scraps.Length; i++)
            {
                var go = new GameObject($"Folded page ({LastHour.Places[i].Id})"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = scrapSprite; sr.sortingOrder = -19; sr.enabled = false;
                go.transform.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? -4f : 6f);
                scraps[i] = sr;
            }
        }
    }
}
