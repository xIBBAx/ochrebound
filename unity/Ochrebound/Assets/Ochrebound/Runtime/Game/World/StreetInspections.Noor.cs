using Ochrebound.Core.Story;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Story;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Chapter 5 in the street (10 Dec 2026; docs/STORY.md "The smooth page", the end of the First Pillar's path).
    ///
    /// Once Saba's slate is up, a page comes under the Presshouse door in the night. Orrin will not read it: a while after
    /// the slate goes up he calls the children in (unless they are already at the press), and there it is, a sheet whiter
    /// than any paper in the quarter, hanging over the front of the stack Comma sleeps on (she always sleeps on the most
    /// important page in the room). E on the press's slip takes it (ch5.asked); the hatch beside the press says what is
    /// waiting; the Desk traces it line by line.
    ///
    /// When the Desk closes on the traced page the street hears one shutter of the Octagonal Spire, shut since the fire,
    /// bang open in the wind and stay open: the Second Pillar, tuned by the whole First Pillar path. Orrin pins the traced
    /// page on the wall beside his press, where he pins what matters, its margin in rubric and its last line crossed out.
    ///
    /// Both sheets are drawn in code and placed by the painting's own drawings (the "Still" of Comma's book and of the
    /// press's book), so they sit on the stack and on the wall wherever the builder put those. The sheet on the stack
    /// goes with the day's Comma (at night her stack is in the dark and the page is under the cold platen). Nothing here
    /// allocates per frame.
    /// </summary>
    public sealed partial class StreetInspections
    {
        /// <summary>Orrin calls the children in this long after Saba's slate goes up (s), unless they are at the press.</summary>
        const float OrrinCallsAfter = 28f;
        /// <summary>The smooth sheet on Comma's stack, in her book's pixels (340 x 192, from the top left): over the stack's
        /// front edge, left of her paws, under where her tail slips.</summary>
        static readonly Vector2 SheetAtPx = new Vector2(86f, 79f);
        const float CommaBookW = 340f, CommaBookH = 192f;
        /// <summary>The traced page on the press's wall, in the press book's pixels (732 x 412, from the top left): on the
        /// dark boards right of the notice Orrin already keeps pinned there, above his shoulder.</summary>
        static readonly Vector2 PinAtPx = new Vector2(248f, 52f);
        const float PressBookW = 732f, PressBookH = 412f;

        SpriteRenderer smoothSheet, tracedSheet, commaStill;
        Sprite smoothSheetSprite, tracedSheetSprite;
        bool noorPlaced, spireHeard;
        float orrinCallAt = -1f;

        /// <summary>QA: whether the smooth sheet shows on Comma's stack, and the traced page on the press's wall.</summary>
        public static bool SmoothSheetShown => Instance != null && Instance.smoothSheet != null && Instance.smoothSheet.enabled;
        public static bool TracedPagePinned => Instance != null && Instance.tracedSheet != null && Instance.tracedSheet.enabled;

        const string NoorAsks = "Comma is asleep on a sheet that is not Orrin’s: whiter than any paper in the quarter, smooth, no print, every line in Noor’s hand. Orrin won’t touch it. “It came under the door in the night. Take it down to that thing of yours.”";
        const string NoorAsksNight = "Under the cold platen, a sheet whiter than any in the quarter, in Noor’s hand, and a note in Orrin’s weighted on it: Came under the door in the night. Not mine to read. O.";
        const string NoorWaiting = "Orrin is printing and not looking at the hatch. Comma has gone back to her own sheet, the warm one.";
        const string NoorPinned = "Pinned on the wall beside the press, where Orrin pins what matters: the smooth page, every line with its source beside it in rubric. Under the crossed-out line he has added, in his square hand: Not ours.";
        const string NoorPinnedNight = "The traced page on the wall by the press catches the lantern. Under the crossed-out line, in Orrin’s square hand: Not ours.";

        static bool NoorAsking(StoryLedger st) => st.Has(StoryBeats.Ch4Built) && !st.Has(StoryBeats.Ch5Asked);

        /// <summary>Take the smooth page off Comma's stack (E on the press's open slip, or called directly in tests).</summary>
        public bool TakeTheSmoothPage() => NoorAsking(StoryService.Story) && StoryService.Record(StoryBeats.Ch5Asked);

        /// <summary>Saba's slate is up: in a while Orrin finds the page (only when it happens in play, never on a load).</summary>
        void OrrinFindsThePage() { orrinCallAt = LiveClock.Time + OrrinCallsAfter; }

        bool NoorPress(Site s)
        {
            if (s.Id != "press" || !NoorAsking(StoryService.Story)) return false;
            StoryService.Record(StoryBeats.Ch5Asked);
            Inspect(s);                                      // the slip turns over: the page is in Ishia's coat
            return true;
        }

        /// <summary>The hatch's slip while the smooth page waits on the press or at the Desk. False otherwise.</summary>
        bool DressNoorHatch(StoryLedger st, DeskLesson waiting, ref string aside, ref string speaker, ref bool kaiNear)
        {
            if (waiting == DeskLessons.Five)
            {
                slipBody.text = st.Has(waiting.Begun)
                    ? "The hatch beside the press. The smooth page is down there, half traced, the margin half in each of their hands."
                    : "The hatch beside the press. The smooth page is in Ishia’s coat. Kai won’t carry it.";
                aside = "If it’s hers, the Desk will say so. If it isn’t, it will say that too."; speaker = "Kai: ";
                return true;
            }
            if (NoorAsking(st))
            {
                slipBody.text = "The hatch beside the press. On the press itself, under Comma, there is a sheet that wasn’t there yesterday.";
                aside = "She only ever sleeps on the newest page."; speaker = "Ishia: "; kaiNear = true;
                return true;
            }
            return false;
        }

        /// <summary>The press's slip, as Chapter 5 stands. False when it has nothing to say there.</summary>
        bool DressNoor(Site s, string k, StoryLedger st, bool night, ref string aside, ref string speaker, ref bool kaiNear)
        {
            if (s.Id != "press") return false;
            if (NoorAsking(st))
            {
                slipBody.text = night ? NoorAsksNight : NoorAsks;
                aside = "That’s Mum’s hand."; speaker = "Ishia: "; kaiNear = true;
                slipHint.text = $"{k}  ·  TAKE THE PAGE";
                if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
            }
            else if (st.Has(StoryBeats.Ch5Asked) && !st.Has(StoryBeats.Ch5Done))
            {
                slipBody.text = night ? s.NightNote : NoorWaiting;
                aside = "Nothing in this town is that smooth. Not even Orrin’s best paper."; speaker = "Kai: ";
            }
            else if (st.Has(StoryBeats.Ch5Done))
            {
                slipBody.text = night ? NoorPinnedNight : NoorPinned;
                aside = "Not ours. He means not the town’s. He didn’t say not hers."; speaker = "Kai: ";
            }
            else return false;
            return true;
        }

        /// <summary>The news slips Chapter 5 adds (false for any other kind).</summary>
        bool DressNoorNews(ref string aside, ref string speaker)
        {
            if (newsKind == "noor")
            {
                slipTitle.text = "THE PRESSHOUSE";
                slipBody.text = "From the press, Orrin, not loudly: “Ishia. Kai. Come and see what the cat is asleep on.”";
                aside = "He never calls us in. Never."; speaker = "Kai: ";
            }
            else if (newsKind == "spire")
            {
                slipTitle.text = "THE OCTAGONAL SPIRE";
                slipBody.text = "High over the rooftops, one shutter of the Octagonal Spire, shut since the fire, bangs open in the wind and stays open.";
                aside = "Mum’s second Pillar. Something in there just woke up."; speaker = "Kai: ";
            }
            else return false;
            return true;
        }

        /// <summary>The Desk has just closed: after the smooth page, the Spire's shutter is heard once.</summary>
        void NoorDeskClosed(StoryLedger st)
        {
            if (spireHeard || !st.Has(StoryBeats.Ch5Done) || newsPending) return;
            spireHeard = true;
            newsPending = true; newsKind = "spire"; newsAt = LiveClock.Time + 1.0f;
        }

        void TickNoor(StoryLedger st)
        {
            // Orrin calls once, a while after the slate goes up, unless the children are already at the press to see it
            if (orrinCallAt >= 0f && LiveClock.Time >= orrinCallAt && !newsPending && !slipOn && !MenuRoot.Blocking && !PlayerInput2D.Locked)
            {
                orrinCallAt = -1f;
                bool there = ishia != null && Sites.Count > 0 && Mathf.Abs(ishia.RenderPosition.x - Sites[0].X) < 6f;
                if (NoorAsking(st) && !there) { newsPending = true; newsKind = "noor"; newsAt = LiveClock.Time + 0.2f; }
            }
            if (smoothSheet == null) return;
            if (!noorPlaced && ishia != null && Sites.Count > 0 && Mathf.Abs(ishia.RenderPosition.x - Sites[0].X) < 16f) PlaceNoor();

            // the sheet on the stack goes with the day's Comma and her stack (her still drawing fades out for the night)
            float stack = commaStill != null && commaStill.enabled ? commaStill.color.a : 0f;
            bool asking = NoorAsking(st) && noorPlaced && stack > 0.01f;
            bool pinned = st.Has(StoryBeats.Ch5Done) && noorPlaced;
            if (smoothSheet.enabled != asking) smoothSheet.enabled = asking;
            if (tracedSheet.enabled != pinned) tracedSheet.enabled = pinned;
            if (!asking && !pinned) return;
            var tint = Color.Lerp(Color.white, new Color(0.80f, 0.82f, 0.92f), SceneLighting.Night);
            if (asking) { var c = tint; c.a = stack; smoothSheet.color = c; }
            if (pinned) tracedSheet.color = tint;
        }

        /// <summary>Lay the smooth sheet over the stack's front edge and pin the traced page to the press's wall, by the
        /// painting's own drawings (their stills are full-rect sprites: their bounds are the book's box).</summary>
        void PlaceNoor()
        {
            if (smoothSheet == null || ishia == null) return;
            var cat = CommaCat.Day;
            var catStill = cat != null ? cat.transform.Find("Still") : null;
            commaStill = catStill != null ? catStill.GetComponent<SpriteRenderer>() : null;
            var pressBook = GameObject.Find("Plate press (flipbook)");
            var pressStill = pressBook != null ? pressBook.transform.Find("Still") : null;
            var pressSr = pressStill != null ? pressStill.GetComponent<SpriteRenderer>() : null;
            if (commaStill == null || pressSr == null)
            {
                Debug.LogWarning("[Ochrebound] street: the press's painted books are missing; the smooth page is told, not shown");
                noorPlaced = true;
                return;
            }
            var cb = commaStill.bounds;
            float perPx = cb.size.x / CommaBookW;
            smoothSheet.transform.position = new Vector3(cb.min.x + SheetAtPx.x * perPx, cb.max.y - SheetAtPx.y * cb.size.y / CommaBookH, 0f);
            float want = smoothSheetSprite.rect.width * perPx;   // one of the sheet's pixels is one of her book's
            smoothSheet.transform.localScale = Vector3.one * (want / smoothSheetSprite.bounds.size.x);
            // above her still drawing, under her moving drawings (her tail may slip over it)
            smoothSheet.sortingLayerID = commaStill.sortingLayerID;
            smoothSheet.sortingOrder = commaStill.sortingOrder;
            smoothSheet.transform.position += new Vector3(0f, 0f, commaStill.transform.position.z - 0.01f);

            var pb = pressSr.bounds;
            float pPx = pb.size.x / PressBookW;
            tracedSheet.transform.position = new Vector3(pb.min.x + PinAtPx.x * pPx, pb.max.y - PinAtPx.y * pb.size.y / PressBookH, 0f);
            float pinW = tracedSheetSprite.rect.width * pPx * 1.15f;
            tracedSheet.transform.localScale = Vector3.one * (pinW / tracedSheetSprite.bounds.size.x);
            tracedSheet.sortingLayerID = pressSr.sortingLayerID;
            tracedSheet.sortingOrder = pressSr.sortingOrder + 1;
            noorPlaced = true;
        }

        void MakeNoorSprites()
        {
            if (smoothSheetSprite != null) return;
            Color smooth = new Color32(0xF8, 0xF7, 0xF2, 0xFF), noorInk = new Color32(0x3E, 0x3C, 0x4A, 0xFF);
            Color rubric = new Color32(0x9A, 0x3B, 0x22, 0xFF), pinHead = new Color32(0xB8, 0x6A, 0x2A, 0xFF);

            // the smooth sheet, hanging over the stack's front edge: even, cold white with no grain at all (that is the
            // tell), two rows of her loops showing, every loop the same loop; one corner curls off the stack
            const int SW = 34, SH = 15;
            var sp = new Color32[SW * SH];
            for (int y = 0; y < SH; y++)
                for (int x = 0; x < SW; x++)
                {
                    int top = SH - 1 - y;
                    float droop = x * 0.06f;                                  // the sheet hangs a little lower to the right
                    bool on = top >= droop - 0.5f && top <= SH - 1 - (x < 5 ? (5 - x) * 0.9f : 0f);
                    if (!on) { sp[y * SW + x] = new Color(0f, 0f, 0f, 0f); continue; }
                    Color c = smooth;
                    if (top <= 2 + droop) c = Color.Lerp(smooth, Color.white, 0.6f);          // the top edge catches the light
                    for (int r0 = 6; r0 <= 10; r0 += 4)
                    {
                        if (x <= 3 || x >= SW - 4 - (r0 - 6) * 2) continue;
                        int k = (x - 3) % 4;
                        if (top == r0 && k != 2) c = Color.Lerp(smooth, noorInk, k == 3 ? 0.30f : 0.46f);
                        if (top == r0 - 1 && k == 0 && ((x - 3) / 4) % 2 == 0) c = Color.Lerp(smooth, noorInk, 0.36f);   // a g's loop
                    }
                    if (top > SH - 3 && x < 7) c = Color.Lerp(c, new Color32(0xD8, 0xD6, 0xCE, 0xFF), 0.7f);  // the curl's shadow
                    sp[y * SW + x] = c;
                }
            InkEdges(sp, SW, SH, 0.22f);
            var st = NewTex(SW, SH, "The smooth page");
            st.SetPixels32(sp); st.Apply(false, true);
            smoothSheetSprite = Sprite.Create(st, new Rect(0, 0, SW, SH), new Vector2(0f, 1f), 100f);
            Own(st, smoothSheetSprite);

            // the traced page on the wall: the same white, five rows of her loops, each with a short rubric note in the
            // margin beside it, the last row struck through, Orrin's two square words under it in his darker ink, and a pin
            const int PW = 30, PH = 40;
            var pp = new Color32[PW * PH];
            Color orrinInk = new Color32(0x26, 0x22, 0x20, 0xFF);
            for (int y = 0; y < PH; y++)
                for (int x = 0; x < PW; x++)
                {
                    int top = PH - 1 - y;
                    Color c = smooth;
                    c = Color.Lerp(c, new Color32(0xE6, 0xE4, 0xDC, 0xFF), 0.12f * (top / (float)PH));   // a faint fall of shade
                    int row = (top - 6) / 5, inRow = (top - 6) % 5;
                    if (top >= 6 && row < 5 && x >= 3 && x <= 19 - (row % 2) * 3)
                    {
                        int k = (x - 3) % 4;                                                         // her loops, all alike
                        if (inRow == 1 && k != 2) c = Color.Lerp(smooth, noorInk, k == 3 ? 0.38f : 0.6f);
                        if (inRow == 0 && k == 0 && ((x - 3) / 4) % 2 == 0) c = Color.Lerp(smooth, noorInk, 0.45f);
                    }
                    if (top >= 6 && row < 5 && (inRow == 1 || inRow == 2) && x >= 22 && x <= 22 + 2 + (row * 3) % 4)
                        c = Color.Lerp(smooth, rubric, 0.85f);                                     // the notes in the margin
                    if (row == 4 && inRow == 1 && x >= 2 && x <= 20) c = Color.Lerp(smooth, orrinInk, 0.8f);   // crossed out
                    if (top == 33 && ((x >= 4 && x <= 8) || (x >= 10 && x <= 14)) && x % 3 != 2) c = Color.Lerp(smooth, orrinInk, 0.75f);  // Not ours.
                    if (top == 32 && (x == 4 || x == 8 || x == 10 || x == 14)) c = Color.Lerp(smooth, orrinInk, 0.6f);
                    if (top <= 2 && x >= PW / 2 - 1 && x <= PW / 2 + 1) c = pinHead;
                    c.a = x == 0 || x == PW - 1 || y == 0 || y == PH - 1 ? 0.75f : 1f;
                    pp[y * PW + x] = c;
                }
            InkEdges(pp, PW, PH, 0.25f);
            var pt = NewTex(PW, PH, "The traced page");
            pt.SetPixels32(pp); pt.Apply(false, true);
            tracedSheetSprite = Sprite.Create(pt, new Rect(0, 0, PW, PH), new Vector2(0.5f, 1f), 100f);
            Own(pt, tracedSheetSprite);

            var root = new GameObject("The smooth page").transform; root.SetParent(transform, false);
            smoothSheet = NewRenderer(root, "On Comma’s stack", smoothSheetSprite, -19);
            tracedSheet = NewRenderer(root, "On the press’s wall", tracedSheetSprite, -19);
            tracedSheet.transform.localRotation = Quaternion.Euler(0f, 0f, 2.5f);
        }
    }
}
