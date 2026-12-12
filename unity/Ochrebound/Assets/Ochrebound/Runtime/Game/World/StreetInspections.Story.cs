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
    ///
    /// Chapters 2 and 3 (10 Dec 2026; docs/STORY.md "Things that hold weight"): the town asks next. After Chapter 1,
    /// Hesper's square capitals are chalked on the Shared Bridge's parapet (KAI. CHECK MY SUM. H.) with her page under a
    /// stone; E on the slip, then E again, and the page is in Kai's coat (ch2.asked) and the hatch takes it down. When
    /// the Desk closes on it, Hesper reads the answer to her porters and sends for timber; a while later, once the
    /// children are out of earshot, the braces are in (ch2.built, the progress catalog's bridge.handrails_braced) and the
    /// bridge says so. Then Orrin, at the press, by day in his own words and by night on a note pinned to the cold
    /// platen, wants his index copied and checked (ch3.asked); the new index is pegged beside the press the same way
    /// (ch3.built). The Atlas reads differently once the children have done a bridge sum themselves, and after the third
    /// seal the Walled-Up Arch hums its three beats twice. Chapter 4, Saba's watering at the dye vats, is in
    /// StreetInspections.Saba.cs and hooks in here the same way.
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

        // Chapters 2 and 3: who asks, and the town finishing the work in its own time
        const string BridgeId = "bridge";
        const float BridgeX = 9.05f;
        /// <summary>The town's work after a chapter (the braces, the new index) is done this long after the Desk closes on
        /// it, once the children are BuildAway m from it, and never later than BuildAtMost (s).</summary>
        const float BuildAfter = 75f, BuildAway = 12f, BuildAtMost = 210f;
        Site bridge;
        string building;
        float buildFrom = -1f, buildX;
        SpriteRenderer hesperPage, hesperStone;
        Sprite stoneSprite;
        bool hesperPlaced;
        /// <summary>QA: the beat the town is working towards (ch2.built, ch3.built), or null when nobody is.</summary>
        public static string Building => Instance != null ? Instance.building : null;
        public Site BridgeSite => bridge;

        const string BridgeTicks = "Forty planks, and a chalk tick on every one where Hesper tapped it and listened. A few have two.";
        const string BridgeTicksNight = "The chalk ticks show pale under the lanterns. Somebody has tapped the planks again since dusk.";
        const string BridgeAsks = "Chalked on the parapet in Hesper’s square capitals: KAI. CHECK MY SUM. H. Under a stone beside it, her page of figures for tomorrow’s dye cart.";
        const string BridgeWaiting = "The chalk on the parapet still asks. Hesper’s page is folded in Kai’s coat, waiting for the Desk.";
        const string BridgeSawing = "Hesper’s crew is sawing braces on the deck. At the far end the dye cart waits, half unloaded: two vats a crossing.";
        const string BridgeSawingNight = "Lanterns on the deck, and the crew still sawing. The dye cart stands at the far end, half unloaded.";
        const string BridgeDone = "Fresh braces under the handrail, the sawdust still pale between the planks. Hesper has chalked a tick on every one.";
        const string BridgeDoneNight = "The new braces show pale even by lantern light. Each one has its chalk tick.";

        const string OrrinAsks = "Orrin doesn’t look up from the platen. “Hesper says your desk can count. Can it file?” He slides his index across. “Copy it. It doesn’t leave the press. If you must use that thing, bring me back something I can check.”";
        const string OrrinAsksNight = "Pinned to the cold platen, in Orrin’s hand: Hesper says your desk can count. Can it file? Copy the index. It stays here. Bring me back something I can check.";
        const string OrrinWaiting = "Orrin is printing. He doesn’t look at the hatch. His index is copied out in Ishia’s hand, line by line.";
        const string OrrinSetting = "Orrin is setting the new index in type, one letter at a time, holding each line up against the children’s page.";
        const string OrrinPegged = "A fresh index is pegged beside the press: four notices, numbered one to four, and Hesper’s name spelled the way she spells it.";
        const string OrrinPeggedNight = "By lantern light the new index beside the press is the only straight thing on the board. One to four.";

        const string AtlasAfterBridge = "Bridge-load notes in two hands. You can follow them now: sand sacks, span by span, in the careful hand; the hurried hand adds them up, gets one wrong, and crosses it out.";
        const string ArchAnswered = "Behind the mortar the hum has changed: three beats, a rest, and three beats again, as if something down there had answered.";

        const string HatchFirst = "Beside the press, a hatch in the paving stands propped open. Eleven steps go down into a warm draught that smells of paper-dust.";
        // after dark (11 Dec 2026): every reading spot has its own night line, and the hatch had none
        const string HatchFirstNight = "Beside the press, the hatch stands propped open. Lamplight comes up the eleven steps with a warm draught of paper-dust.";
        const string HatchWaiting = "The hatch beside the press, still propped open. Down there, the Desk is waiting to be answered.";
        const string HatchAfter = "The hatch to the cellar under the press. Down there, the Desk is still listening.";
        const string PressAway = "The top sheet is still warm, and Comma is not on it. Beside the press, the hatch stands open.";
        const string FolioKai = "Dad folded everything in four. Even shopping lists.";

        void BuildStory()
        {
            AddSite(HatchId, "THE HATCH", HatchFirst, HatchOffset + 4.46f, 0.8f, new Vector2(HatchOffset + 4.46f, 4.2f), HatchFirstNight,
                kaiDay: "Comma went down there. Of course she did.", kaiNight: "There’s a lamp lit down there. Somebody lit it.");
            hatch = Sites[Sites.Count - 1];
            hatch.Hidden = true;
            for (int i = 0; i < LastHour.Places.Length; i++)
            {
                var p = LastHour.Places[i];
                AddSite("folio_" + p.Id, "A FOLDED PAGE", p.Lies, p.X, 0.85f, new Vector2(p.X, 0f), p.LiesNight ?? p.Lies, kaiDay: FolioKai, kaiNight: FolioKai);
                var s = Sites[Sites.Count - 1];
                s.Folio = p.Id; s.Hidden = true;
            }
            // the Shared Bridge's walkway, east of where the children start: Hesper's planks, and later her chalk and her page
            AddSite(BridgeId, "THE SHARED BRIDGE", BridgeTicks, BridgeX, 0.9f, new Vector2(BridgeX, 4.1f), BridgeTicksNight,
                kaiDay: "One tick per plank. She’s tested every one.", kaiNight: "She tests them twice when it’s cold. Wood shrinks.");
            bridge = Sites[Sites.Count - 1];
            BuildSaba();
            // the news slips are no place in the street: they are shown when something happens somewhere else
            news = new Site { Id = "news", Title = "THE PRESSHOUSE", X = float.NaN };
        }

        /// <summary>Bring the street back to where the story stands (on every load).</summary>
        void RestoreStory()
        {
            var st = StoryService.Story;
            storyGeneration = StoryService.Generation;
            SyncToStory();
            chapterDoneAtLoad = st.Has(StoryBeats.ChapterDone);
            CommaCat.Presence = CommaAway(st) ? 0f : 1f;
            // the hatch: its X follows the press's Comma (aligned in Start, just before this)
            if (Sites.Count > 0)
            {
                hatch.X = Sites[0].X + HatchOffset;
                hatch.CuePos = new Vector2(hatch.X, hatch.CuePos.y);
            }
            // the town did its work while nobody was playing: a chapter closed on the last visit is built by now
            if (st.Has(StoryBeats.Ch2Done) && !st.Has(StoryBeats.Ch2Built)) StoryService.Record(StoryBeats.Ch2Built);
            if (st.Has(StoryBeats.Ch3Done) && !st.Has(StoryBeats.Ch3Built)) StoryService.Record(StoryBeats.Ch3Built);
            if (st.Has(StoryBeats.Ch4Done) && !st.Has(StoryBeats.Ch4Built)) StoryService.Record(StoryBeats.Ch4Built);
            spireHeard = st.Has(StoryBeats.Ch5Done);         // heard on the visit it happened, never again on a load
            MakeStorySprites();
            MakeSabaSprites();
            MakeNoorSprites();
            PlaceHatch();
            PlaceHesperPage();
            PlaceSaba();
            PlaceNoor();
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

        int storyGeneration = -1;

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
            if (s == bridge && HesperAsking(StoryService.Story))
            {
                StoryService.Record(StoryBeats.Ch2Asked);
                Inspect(s);                                  // the slip turns over: her page is in Kai's coat
                return true;
            }
            if (s.Id == "press" && OrrinAsking(StoryService.Story))
            {
                StoryService.Record(StoryBeats.Ch3Asked);
                Inspect(s);
                return true;
            }
            return NoorPress(s) || SabaPress(s);
        }

        static bool HesperAsking(StoryLedger st) => st.Has(StoryBeats.ChapterDone) && !st.Has(StoryBeats.Ch2Asked);
        static bool OrrinAsking(StoryLedger st) => st.Has(StoryBeats.Ch2Built) && !st.Has(StoryBeats.Ch3Asked);

        /// <summary>Take Hesper's page off the parapet (E on its open slip, or called directly in tests).</summary>
        public bool TakeHespersPage() => HesperAsking(StoryService.Story) && StoryService.Record(StoryBeats.Ch2Asked);
        /// <summary>Copy out Orrin's index at the press (E on its open slip, or called directly in tests).</summary>
        public bool CopyOrrinsIndex() => OrrinAsking(StoryService.Story) && StoryService.Record(StoryBeats.Ch3Asked);

        /// <summary>QA: finish the town's work now instead of waiting for it (false when nobody is working).</summary>
        public bool FinishWorkNow()
        {
            if (building == null) return false;
            FinishWork();
            return true;
        }

        void FinishWork()
        {
            string beat = building;
            building = null; buildFrom = -1f;
            if (!StoryService.Record(beat)) return;
            newsPending = true; newsKind = beat; newsAt = LiveClock.Time + 0.4f;
            if (beat == StoryBeats.Ch3Built) SabaHearsOfTheIndex();
            if (beat == StoryBeats.Ch4Built) OrrinFindsThePage();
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
            bool night = SceneLighting.Night > 0.5f;
            if (s == hatch)
            {
                var waiting = st.Has(StoryBeats.ChapterDone) ? DeskLessons.Current(st) : null;
                if (waiting == DeskLessons.Two)
                {
                    slipBody.text = st.Has(waiting.Begun) ? "The hatch beside the press. Hesper’s sum is down there, half answered." : "The hatch beside the press. Hesper’s page is folded in Kai’s coat, and down there the Desk is listening.";
                    aside = "She’ll want it back before the cart goes."; speaker = "Kai: ";
                }
                else if (waiting == DeskLessons.Three)
                {
                    slipBody.text = st.Has(waiting.Begun) ? "The hatch beside the press. Orrin’s index is down there, half read." : "The hatch beside the press. Orrin’s index is copied out in Ishia’s hand, and down there the Desk is listening.";
                    aside = "Every line. He’ll count them."; speaker = "Ishia: "; kaiNear = true;
                }
                else if (waiting == DeskLessons.Four)
                {
                    slipBody.text = st.Has(waiting.Begun) ? "The hatch beside the press. Saba’s page is down there, half measured." : "The hatch beside the press. Saba’s page is flat in Kai’s coat, and down there the Desk is listening.";
                    aside = "Page two hundred and twelve. She’ll want it back in order."; speaker = "Ishia: "; kaiNear = true;
                }
                else if (DressNoorHatch(st, waiting, ref aside, ref speaker, ref kaiNear)) { }
                else
                {
                    slipBody.text = st.Has(StoryBeats.ChapterDone) ? HatchAfter : st.Has(StoryBeats.DeskFound) ? HatchWaiting : night ? HatchFirstNight : HatchFirst;
                    if (st.Has(StoryBeats.ChapterDone)) { aside = "It said to write whenever we need to."; speaker = "Kai: "; }
                    else if (st.Has(StoryBeats.DeskFound)) { aside = "We left it in the middle of a sentence."; speaker = "Ishia: "; kaiNear = true; }
                }
                slipHint.text = $"{k}  ·  GO DOWN";
                if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
            }
            else if (s == bridge)
            {
                if (HesperAsking(st))
                {
                    slipBody.text = BridgeAsks;
                    aside = "I told her about plank seventeen. She wants to see it get one right."; speaker = "Kai: "; kaiNear = true;
                    slipHint.text = $"{k}  ·  TAKE HER PAGE";
                    if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
                }
                else if (st.Has(StoryBeats.Ch2Asked) && !st.Has(StoryBeats.Ch2Done))
                {
                    slipBody.text = BridgeWaiting;
                    aside = "She said she’d check it herself. Twice."; speaker = "Ishia: "; kaiNear = true;
                }
                else if (st.Has(StoryBeats.Ch2Done) && !st.Has(StoryBeats.Ch2Built))
                {
                    slipBody.text = night ? BridgeSawingNight : BridgeSawing;
                    aside = "Two loads. She didn’t argue. She just started sawing."; speaker = "Kai: ";
                }
                else if (st.Has(StoryBeats.Ch2Built))
                {
                    slipBody.text = night ? BridgeDoneNight : BridgeDone;
                    aside = "She tapped the braces too. One tick each."; speaker = "Kai: ";
                }
            }
            else if (s.Id == "press" && OrrinAsking(st))
            {
                slipBody.text = night ? OrrinAsksNight : OrrinAsks;
                aside = "He wants it checked. He just doesn’t want to watch."; speaker = "Ishia: "; kaiNear = true;
                slipHint.text = $"{k}  ·  COPY IT OUT";
                if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
            }
            else if (s.Id == "press" && st.Has(StoryBeats.Ch3Asked) && !st.Has(StoryBeats.Ch3Done))
            {
                slipBody.text = night ? s.NightNote : OrrinWaiting;
                aside = "He’s pretending he isn’t waiting."; speaker = "Kai: ";
            }
            else if (s.Id == "press" && st.Has(StoryBeats.Ch3Done) && !st.Has(StoryBeats.Ch3Built))
            {
                slipBody.text = OrrinSetting;
                aside = "He reads it backwards. The type is backwards."; speaker = "Ishia: "; kaiNear = true;
            }
            else if (DressNoor(s, k, st, night, ref aside, ref speaker, ref kaiNear)) { }
            else if (s.Id == "press" && st.Has(StoryBeats.Ch3Built) && CommaCat.Presence >= 0.5f)
            {
                slipBody.text = night ? OrrinPeggedNight : OrrinPegged;
                aside = "The cat’s number three. She’d want to be one."; speaker = "Kai: ";
            }
            else if (DressSaba(s, k, st, night, ref aside, ref speaker, ref kaiNear)) { }
            else if (s.Id == "mirek" && st.Has(StoryBeats.Ch4Done))
            {
                slipBody.text = AtlasAfterGauge;
                aside = "Mum never guessed a reading either."; speaker = "Kai: ";
            }
            else if (s.Id == "mirek" && st.Has(StoryBeats.Ch2Done))
            {
                slipBody.text = AtlasAfterBridge;
                aside = "Mum tested with sand. Dad did the sums. Badly, then twice."; speaker = "Kai: ";
            }
            else if (s.Id == "arch" && st.Has(StoryBeats.Ch3Done))
            {
                slipBody.text = ArchAnswered;
                aside = "It’s a draught. A draught that counts to three, twice."; speaker = "Kai: ";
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
                else if (newsKind == StoryBeats.Ch2Done)
                {
                    slipTitle.text = "THE SHARED BRIDGE";
                    slipBody.text = "From the bridge: Hesper reading her page out loud to the porters, twice. Then, flatly: “Two loads. And get me timber.”";
                    aside = "She didn’t argue with it. She checked it."; speaker = "Ishia: ";
                }
                else if (newsKind == StoryBeats.Ch2Built)
                {
                    slipTitle.text = "THE SHARED BRIDGE";
                    slipBody.text = "Back along the street the sawing stops. Somebody is tapping the new braces one by one, and listening.";
                    aside = "That’s her. She taps everything."; speaker = "Kai: ";
                }
                else if (newsKind == StoryBeats.Ch3Done)
                {
                    slipBody.text = "Orrin takes the copy without a word, reads it through twice with a finger on every line, and goes to set it in type.";
                    aside = "That’s Orrin for thank you."; speaker = "Kai: ";
                }
                else if (newsKind == StoryBeats.Ch3Built)
                {
                    slipBody.text = "From the press, the platen comes down twice. Then Orrin’s voice, reading something out loud to the cat.";
                    aside = "The new index. He’s reading her her number."; speaker = "Ishia: ";
                }
                else if (DressSabaNews(ref aside, ref speaker)) { }
                else if (DressNoorNews(ref aside, ref speaker)) { }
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
            // only into the story this street was built from: a street still standing while the ledger is replaced (a test's
            // fresh sandbox before the next street loads, a QA jump) never writes its old progress into the new story
            bool ownStory = storyGeneration == StoryService.Generation;
            if (ownStory && smoothTotal > 0 && smoothChecked == smoothTotal && !st.Has(StoryBeats.SmoothAll)) StoryService.Record(StoryBeats.SmoothAll);
            if (ownStory && OrphanRead && !st.Has(StoryBeats.OrphanRead))
                StoryService.Record(StoryBeats.OrphanRead);
            if (ownStory && StoryService.ChapterAvailable && st.Has(StoryBeats.OrphanRead) && !st.Has(StoryBeats.HatchOpen))
                StoryService.Record(StoryBeats.HatchOpen);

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
            if (deskWasOpen && !deskOpen && building == null)
            {
                string after = st.Has(StoryBeats.Ch4Done) && !st.Has(StoryBeats.Ch4Built) ? StoryBeats.Ch4Built
                             : st.Has(StoryBeats.Ch3Done) && !st.Has(StoryBeats.Ch3Built) ? StoryBeats.Ch3Built
                             : st.Has(StoryBeats.Ch2Done) && !st.Has(StoryBeats.Ch2Built) ? StoryBeats.Ch2Built : null;
                if (after != null)
                {
                    building = after; buildFrom = LiveClock.Time;
                    buildX = after == StoryBeats.Ch2Built ? BridgeX : after == StoryBeats.Ch4Built ? VatsX : Sites[0].X;
                    newsPending = true;
                    newsKind = after == StoryBeats.Ch2Built ? StoryBeats.Ch2Done : after == StoryBeats.Ch4Built ? StoryBeats.Ch4Done : StoryBeats.Ch3Done;
                    newsAt = LiveClock.Time + 1.0f;
                }
            }
            if (deskWasOpen && !deskOpen) NoorDeskClosed(st);
            deskWasOpen = deskOpen;
            if (building != null && !newsPending)
            {
                float waited = LiveClock.Time - buildFrom;
                bool outOfEarshot = ishia == null || Mathf.Abs(ishia.RenderPosition.x - buildX) > BuildAway;
                if (st.Has(building)) { building = null; buildFrom = -1f; }
                else if (waited >= BuildAtMost || (waited >= BuildAfter && outOfEarshot)) FinishWork();
            }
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
                    StoryService.ClearArrival(); openDeskAt = -1f;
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
            if (hesperPage != null)
            {
                bool asking = HesperAsking(st);
                if (!hesperPlaced && ishia != null && Mathf.Abs(ishia.RenderPosition.x - BridgeX) < 16f) PlaceHesperPage();
                bool on = asking && hesperPlaced;
                if (hesperPage.enabled != on) { hesperPage.enabled = on; hesperStone.enabled = on; }
                if (on)
                {
                    var tint = Color.Lerp(Color.white, new Color(0.80f, 0.82f, 0.92f), SceneLighting.Night);
                    hesperPage.color = tint; hesperStone.color = tint;
                }
            }
            TickSaba(st);
            TickNoor(st);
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

        /// <summary>Hesper's page on the deck, by the parapet's chalk, with a stone on it against the gorge wind (shown only
        /// while she is asking), and the bridge's cue set on the deck it stands over.</summary>
        void PlaceHesperPage()
        {
            if (hesperPage == null || ishia == null) return;
            float x = BridgeX + 0.3f;
            float y = PavingAt(x);
            if (float.IsNegativeInfinity(y)) return;
            hesperPage.transform.position = new Vector3(x, y + 0.015f, 0f);
            hesperStone.transform.position = new Vector3(x + 0.03f, y + 0.035f, 0f);
            // the cue at the parapet's chalk, just above the children's heads
            bridge.CuePos = new Vector2(BridgeX, y + 1.6f);
            if (bridge.Cue != null) bridge.Cue.transform.position = new Vector3(BridgeX, y + 1.6f, 0f);
            if (bridge.CueHalo != null) bridge.CueHalo.transform.position = new Vector3(BridgeX, y + 1.6f, 0f);
            hesperPlaced = true;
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

            // a river stone, grey and a little flat, to hold Hesper's page down
            const int RW = 16, RH = 10;
            var rt = new Texture2D(RW, RH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Stone", hideFlags = HideFlags.HideAndDontSave };
            var rp = new Color32[RW * RH];
            Color stoneLit = new Color32(0x9A, 0x93, 0x88, 0xFF), stoneDark = new Color32(0x5E, 0x58, 0x52, 0xFF);
            for (int y = 0; y < RH; y++)
                for (int x = 0; x < RW; x++)
                {
                    float u = (x + 0.5f) / RW * 2f - 1f, v = (y + 0.5f) / RH * 2f - 1f;
                    float r = u * u + v * v * 1.1f;
                    Color c = Color.Lerp(stoneDark, stoneLit, Mathf.Clamp01(0.35f + 0.55f * v - 0.25f * u));
                    c.a = r < 0.82f ? 1f : r < 1f ? (1f - r) / 0.18f : 0f;
                    rp[y * RW + x] = c;
                }
            rt.SetPixels32(rp); rt.Apply(false, true);
            stoneSprite = Sprite.Create(rt, new Rect(0, 0, RW, RH), new Vector2(0.5f, 0f), RW / 0.11f);
            stoneSprite.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(rt); ownedAssets.Add(stoneSprite);
            var hp = new GameObject("Hesper’s page"); hp.transform.SetParent(transform, false);
            hesperPage = hp.AddComponent<SpriteRenderer>(); hesperPage.sprite = scrapSprite; hesperPage.sortingOrder = -19; hesperPage.enabled = false;
            hp.transform.localRotation = Quaternion.Euler(0f, 0f, -7f);
            var hst = new GameObject("Hesper’s stone"); hst.transform.SetParent(transform, false);
            hesperStone = hst.AddComponent<SpriteRenderer>(); hesperStone.sprite = stoneSprite; hesperStone.sortingOrder = -18; hesperStone.enabled = false;
        }
    }
}
