using Ochrebound.Core.Story;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Story;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Chapter 4 in the street (10 Dec 2026; docs/STORY.md "Things that hold weight", the third of them): Saba Lintel's
    /// watering, at the dye vats below the dye-makers' stair.
    ///
    /// The vats are a place to read from the start (madder in one, indigo in the other, cloth drying on the frame over
    /// them). Once Orrin's new index is pegged, Saba hears that the Desk can file, and a while later her voice carries
    /// down the street and a page goes up on the drying frame's post: her week of rain and the cans it comes to, page 212
    /// in the corner. E reads it, E again takes it (ch4.asked); the hatch takes it down, and the Desk proposes four
    /// changes, one of which fills the Thursday nobody read with the other days' average.
    ///
    /// When the Desk closes on a true page the street hears Saba find her own mistake; three cans stand filled by the vats
    /// while the trips are carried up the stair, out of the children's sight (the same timing as the braces and the
    /// index); then the cans are gone up to the beds and her slate hangs where the page was, the week chalked on it with
    /// Thursday still not read (ch4.built). A chapter closed on the last visit is carried by the next. Nothing here
    /// allocates per frame.
    /// </summary>
    public sealed partial class StreetInspections
    {
        const string VatsId = "vats";
        /// <summary>The dye vats (world x, m): between the potter's bench (to 39.71) and the foot of the stair (41.85).</summary>
        const float VatsX = 40.62f, VatsReach = 0.72f;
        /// <summary>The drying frame's middle post, where Saba pins her page and later hangs her slate.</summary>
        const float PostX = 40.55f, PinHeight = 1.14f;
        /// <summary>Where the three cans stand, in front of the red-rimmed vat.</summary>
        static readonly float[] CanX = { 40.12f, 40.52f, 40.94f };
        /// <summary>Saba hears about the index this long after Orrin pegs it (s), unless the children are already there.</summary>
        const float SabaCallsAfter = 26f;

        Site vats;
        SpriteRenderer sabaPage, sabaSlate;
        readonly SpriteRenderer[] cans = new SpriteRenderer[3];
        Sprite sabaPageSprite, slateSprite, canSprite;
        bool sabaPlaced;
        float sabaCallAt = -1f;
        /// <summary>QA: the dye vats' site, and whether Saba's page, the cans and the slate show now.</summary>
        public Site VatsSite => vats;
        public static bool SabasPageShown => Instance != null && Instance.sabaPage != null && Instance.sabaPage.enabled;
        public static bool SabasSlateShown => Instance != null && Instance.sabaSlate != null && Instance.sabaSlate.enabled;
        public static int CansStanding => Instance == null ? 0 : (Instance.cans[0] != null && Instance.cans[0].enabled ? Instance.cans.Length : 0);

        const string VatsNote = "Two dye vats: one rimmed red with madder, one of plain oak gone blue to the hoops. Cloth dries in stripes on the frame above them.";
        const string VatsNight = "The vats are lidded for the night. The cloth on the frame hangs still, and the whole corner smells of indigo.";
        const string SabaAsks = "Pinned to the drying frame’s post, a page of small upright figures, numbered 212 in the corner. Across the top: Orrin says your desk can file. Can it measure? Check my watering. S.";
        const string SabaWaiting = "The pin is still in the post. Saba’s page is flat in Kai’s coat, so it won’t crease.";
        const string SabaCarrying = "Three cans stand filled by the vats. Saba is counting trips on her fingers and looking up the dye-makers’ stair.";
        const string SabaCarryingNight = "Three cans by the vats, filled, and a lantern hung on the frame. Saba is still counting trips under her breath.";
        const string SabaSlate = "A slate on the drying frame’s post, chalked in Saba’s figures: Mon 3, Tue 0, Wed 5, Thu not read, Fri 4 (two days). Under it: 12 trips. Done.";
        const string SabaSlateNight = "Saba’s slate on the post, the chalk pale under the lantern. Thursday still says not read.";
        const string AtlasAfterGauge = "Rain notes in the careful hand, a column a day for a whole spring. Where a day was missed there is a dash, never a number.";

        void BuildSaba()
        {
            AddSite(VatsId, "THE DYE VATS", VatsNote, VatsX, VatsReach, new Vector2(VatsX, 4.0f), VatsNight,
                kaiDay: "Everyone who works here is blue to the elbow.", kaiNight: "Don’t lean on the red one. It isn’t water.");
            vats = Sites[Sites.Count - 1];
        }

        static bool SabaAsking(StoryLedger st) => st.Has(StoryBeats.Ch3Built) && !st.Has(StoryBeats.Ch4Asked);

        /// <summary>Take Saba's page off the drying frame (E on its open slip, or called directly in tests).</summary>
        public bool TakeSabasPage() => SabaAsking(StoryService.Story) && StoryService.Record(StoryBeats.Ch4Asked);

        /// <summary>Orrin's index is up: in a while Saba hears of it (only when it happens in play, never on a load).</summary>
        void SabaHearsOfTheIndex() { sabaCallAt = LiveClock.Time + SabaCallsAfter; }

        bool SabaPress(Site s)
        {
            if (s != vats || !SabaAsking(StoryService.Story)) return false;
            StoryService.Record(StoryBeats.Ch4Asked);
            Inspect(s);                                      // the slip turns over: her page is in Kai's coat
            return true;
        }

        /// <summary>The vats' slip, as the story stands. False when the story has nothing to say there.</summary>
        bool DressSaba(Site s, string k, StoryLedger st, bool night, ref string aside, ref string speaker, ref bool kaiNear)
        {
            if (s != vats) return false;
            if (SabaAsking(st))
            {
                slipBody.text = SabaAsks;
                aside = "She numbers her pages. All of them."; speaker = "Kai: "; kaiNear = true;
                slipHint.text = $"{k}  ·  TAKE HER PAGE";
                if (slipSeal != null) slipSeal.color = Ink.A(Color.white, 0f);
            }
            else if (st.Has(StoryBeats.Ch4Asked) && !st.Has(StoryBeats.Ch4Done))
            {
                slipBody.text = SabaWaiting;
                aside = "She’ll measure whatever comes back. We should measure it first."; speaker = "Ishia: "; kaiNear = true;
            }
            else if (st.Has(StoryBeats.Ch4Done) && !st.Has(StoryBeats.Ch4Built))
            {
                slipBody.text = night ? SabaCarryingNight : SabaCarrying;
                aside = "Twelve. She said it twice, so nobody could say nine."; speaker = "Kai: ";
            }
            else if (st.Has(StoryBeats.Ch4Built))
            {
                slipBody.text = night ? SabaSlateNight : SabaSlate;
                aside = "She kept Thursday blank. On purpose, this time."; speaker = "Ishia: "; kaiNear = true;
            }
            else return false;
            return true;
        }

        /// <summary>The news slips Chapter 4 adds (false for any other kind).</summary>
        bool DressSabaNews(ref string aside, ref string speaker)
        {
            if (newsKind == "saba")
            {
                slipTitle.text = "THE DYE VATS";
                slipBody.text = "From past the square, Saba’s voice: “Orrin! If it can file, it can measure.” Then the tap of a pin going into wood.";
                aside = "She’s pinned a page to the drying frame. By the vats."; speaker = "Kai: ";
            }
            else if (newsKind == StoryBeats.Ch4Done)
            {
                slipTitle.text = "THE DYE VATS";
                slipBody.text = "From the vats, Saba reading her page out loud. “Twelve. Not nine. Who wrote me nine?” A pause. “I did.”";
                aside = "She’ll write that down too."; speaker = "Kai: ";
            }
            else if (newsKind == StoryBeats.Ch4Built)
            {
                slipTitle.text = "THE DYE VATS";
                slipBody.text = "Back along the street, the last can comes down the dye-makers’ stair empty. Then chalk on slate, one line at a time.";
                aside = "She’s writing the week up. Thursday too."; speaker = "Ishia: ";
            }
            else return false;
            return true;
        }

        void TickSaba(StoryLedger st)
        {
            // Saba calls once, a while after the index goes up, unless the children are already at the vats to see it
            if (sabaCallAt >= 0f && LiveClock.Time >= sabaCallAt && !newsPending && !slipOn && !MenuRoot.Blocking && !PlayerInput2D.Locked)
            {
                sabaCallAt = -1f;
                bool there = ishia != null && Mathf.Abs(ishia.RenderPosition.x - VatsX) < 6f;
                if (SabaAsking(st) && !there) { newsPending = true; newsKind = "saba"; newsAt = LiveClock.Time + 0.2f; }
            }
            if (sabaPage == null) return;
            if (!sabaPlaced && ishia != null && Mathf.Abs(ishia.RenderPosition.x - VatsX) < 16f) PlaceSaba();

            bool asking = SabaAsking(st) && sabaPlaced;
            bool carrying = st.Has(StoryBeats.Ch4Done) && !st.Has(StoryBeats.Ch4Built) && sabaPlaced;
            bool built = st.Has(StoryBeats.Ch4Built) && sabaPlaced;
            if (sabaPage.enabled != asking) sabaPage.enabled = asking;
            if (sabaSlate.enabled != built) sabaSlate.enabled = built;
            bool cansOn = carrying;
            for (int i = 0; i < cans.Length; i++) if (cans[i].enabled != cansOn) cans[i].enabled = cansOn;
            if (!asking && !built && !cansOn) return;

            var tint = Color.Lerp(Color.white, new Color(0.80f, 0.82f, 0.92f), SceneLighting.Night);
            if (asking)
            {
                // the page lifts on its pin in the gorge wind (still, with reduced motion)
                float t = LiveClock.Time;
                float a = SettingsService.Current.ReducedMotion ? 0f : 3.2f * Mathf.Sin(t * 1.27f) + 1.6f * Mathf.Sin(t * 3.1f + 0.8f);
                sabaPage.transform.localRotation = Quaternion.Euler(0f, 0f, -2f + a);
                sabaPage.color = tint;
            }
            if (built) sabaSlate.color = tint;
            if (cansOn) for (int i = 0; i < cans.Length; i++) cans[i].color = tint;
        }

        /// <summary>Pin Saba's page (and later her slate) to the post, stand the cans on the paving, and set the vats' cue
        /// just above the page.</summary>
        void PlaceSaba()
        {
            if (sabaPage == null || ishia == null) return;
            float y = PavingAt(VatsX);
            if (float.IsNegativeInfinity(y)) return;
            sabaPage.transform.position = new Vector3(PostX, y + PinHeight, 0f);
            sabaSlate.transform.position = new Vector3(PostX, y + PinHeight + 0.16f, 0f);   // its nail, above the pin
            for (int i = 0; i < cans.Length; i++)
            {
                float cy = PavingAt(CanX[i]);
                cans[i].transform.position = new Vector3(CanX[i], (float.IsNegativeInfinity(cy) ? y : cy) + 0.01f, 0f);
            }
            vats.CuePos = new Vector2(VatsX, y + PinHeight + 0.42f);
            if (vats.Cue != null) vats.Cue.transform.position = new Vector3(vats.CuePos.x, vats.CuePos.y, 0f);
            if (vats.CueHalo != null) vats.CueHalo.transform.position = new Vector3(vats.CuePos.x, vats.CuePos.y, 0f);
            sabaPlaced = true;
        }

        void MakeSabaSprites()
        {
            if (sabaPageSprite != null) return;

            // Saba's page: rag paper, portrait, ruled in her small upright figures, the page number in the top corner,
            // pinned at the top with an ochre-headed pin
            const int PW = 22, PH = 28;
            var pt = NewTex(PW, PH, "Saba's page");
            var pp = new Color32[PW * PH];
            Color rag = new Color32(0xF3, 0xE8, 0xCF, 0xFF), inkC = new Color32(0x3A, 0x30, 0x2C, 0xFF), pin = new Color32(0xB8, 0x6A, 0x2A, 0xFF);
            for (int y = 0; y < PH; y++)
                for (int x = 0; x < PW; x++)
                {
                    Color c = rag;
                    int row = (PH - 1 - y - 6) / 3, inRow = (PH - 1 - y - 6) % 3;
                    // five rows of figures, groups of two or three marks with a gap, one row short (the week)
                    if (PH - 1 - y >= 6 && row < 6 && inRow == 0 && x > 2 && x < PW - 3)
                    {
                        uint h = (uint)(x * 2654435761u + row * 40503u); h ^= h >> 13;
                        bool gap = (x + row * 3) % 5 == 0;
                        bool shortRow = row == 5 && x > PW / 2;
                        if (!gap && !shortRow && (h & 3) != 0) c = Color.Lerp(rag, inkC, 0.7f);
                    }
                    if (PH - 1 - y == 3 && x >= PW - 7 && x <= PW - 4 && x != PW - 6) c = Color.Lerp(rag, inkC, 0.6f);   // 212
                    c *= 1f - 0.10f * (y / (float)PH);
                    c.a = (x == 0 || y == 0 || x == PW - 1 || y == PH - 1) ? 0.6f : 1f;
                    pp[y * PW + x] = c;
                }
            for (int y = PH - 3; y < PH; y++) for (int x = PW / 2 - 1; x <= PW / 2 + 1; x++) pp[y * PW + x] = pin;
            pt.SetPixels32(pp); pt.Apply(false, true);
            sabaPageSprite = Sprite.Create(pt, new Rect(0, 0, PW, PH), new Vector2(0.5f, 0.95f), PW / 0.21f);
            Own(pt, sabaPageSprite);

            // her slate: a dark slate in an oak frame, on a cord from a nail. Four lines of chalk in her figures (the week,
            // Thursday ringed where she wrote "not read", the litres, the trips underlined), over the haze of last week's
            const int SW = 44, SH = 38;
            var stx = NewTex(SW, SH, "Saba's slate");
            var sp = new Color32[SW * SH];
            Color slate = new Color32(0x34, 0x3B, 0x3A, 0xFF), oak = new Color32(0x7A, 0x52, 0x30, 0xFF), oakHi = new Color32(0xA0, 0x74, 0x46, 0xFF);
            Color chalk = new Color32(0xEC, 0xE8, 0xDC, 0xFF), nail = new Color32(0x55, 0x4A, 0x40, 0xFF), cordC = new Color32(0x6A, 0x58, 0x44, 0xFF);
            for (int y = 0; y < SH; y++)
                for (int x = 0; x < SW; x++)
                {
                    int top = SH - 1 - y;
                    Color c = new Color(0f, 0f, 0f, 0f);
                    if (top <= 1 && Mathf.Abs(x - SW / 2) <= 1) c = nail;
                    if (top > 1 && top < 8 && (Mathf.Abs(x - (SW / 2 - (top - 1) * 2.2f)) < 0.9f || Mathf.Abs(x - (SW / 2 + (top - 1) * 2.2f)) < 0.9f)) c = cordC;
                    if (top >= 8)
                    {
                        bool frame = x < 2 || x >= SW - 2 || top < 10 || y < 2;
                        if (frame) c = top == 8 || x == 0 ? oakHi : oak;
                        else
                        {
                            uint h = (uint)(x * 73856093 ^ y * 19349663); h ^= h >> 11;
                            c = Color.Lerp(slate, Color.black, 0.08f * ((h & 7) / 7f));
                            c = Color.Lerp(c, chalk, 0.05f + 0.05f * Mathf.Sin(x * 0.35f + y * 0.2f));     // rubbed-out chalk
                            for (int r = 0; r < SlateRows.Length; r++)
                            {
                                int ry = SlateRows[r][0], cx = 4;
                                for (int g = 1; g < SlateRows[r].Length; g++)
                                {
                                    int len = SlateRows[r][g];
                                    if (len == 0)
                                    {
                                        float rx = x - (cx + 1.5f), ryy = top - (ry + 0.5f);
                                        float r2 = rx * rx / 4f + ryy * ryy / 2.2f;
                                        if (r2 >= 0.55f && r2 <= 1.25f) c = Color.Lerp(c, chalk, 0.8f);
                                        cx += 5; continue;
                                    }
                                    if (x >= cx && x < cx + len && top >= ry && top <= ry + 1 && !(top == ry && ((x * 131 + ry * 7) & 3) == 0))
                                        c = Color.Lerp(c, chalk, top == ry + 1 ? 0.82f : 0.6f);
                                    cx += len + 2;
                                }
                            }
                            if (top == 27 && x >= 4 && x <= 13) c = Color.Lerp(c, chalk, 0.55f);               // underlined
                        }
                    }
                    sp[y * SW + x] = c;
                }
            stx.SetPixels32(sp); stx.Apply(false, true);
            slateSprite = Sprite.Create(stx, new Rect(0, 0, SW, SH), new Vector2(0.5f, 1f), SW / 0.42f);
            Own(stx, slateSprite);

            // a watering can, galvanised: a tall oval body with a short neck, a D handle down the back, and a spout from the
            // foot rising to its rose; outlined in the street's own dark ink
            const int CW_ = 38, CH_ = 26;
            var cpx = new Color32[CW_ * CH_];
            Color tinLit = new Color32(0xB8, 0xB2, 0x9A, 0xFF), tinMid = new Color32(0x8C, 0x8A, 0x7A, 0xFF), tinDark = new Color32(0x4C, 0x4C, 0x44, 0xFF);
            for (int y = 0; y < CH_; y++)
                for (int x = 0; x < CW_; x++)
                {
                    Color c = new Color(0f, 0f, 0f, 0f);
                    float bx = (x - 15.5f) / 7.5f, by = (y - 12f) / 5.5f;
                    bool body = x >= 8 && x <= 23 && y <= 16 && !(y >= 13 && bx * bx + by * by > 1f);
                    bool neck = x >= 13 && x <= 18 && y > 16 && y <= 18;
                    float t = (x - 22f) / 10f;
                    bool spout = x > 22 && x <= 32 && Mathf.Abs(y - (2.5f + t * 13f)) <= 3.0f - 1.7f * t;
                    bool rose = (x - 33f) * (x - 33f) / 2.2f + (y - 16f) * (y - 16f) / 5f <= 1f;
                    float hx = (x - 8f) / 5f, hy = (y - 10f) / 6f;
                    bool handle = x <= 8 && Mathf.Abs(Mathf.Sqrt(hx * hx + hy * hy) - 1f) < 0.22f;
                    if (body || neck)
                    {
                        float u = (x - 8f) / 15f;
                        c = Color.Lerp(tinDark, tinLit, Mathf.Clamp01(1.15f * Mathf.Sin(u * Mathf.PI) + 0.25f * (1f - u) - 0.1f));
                        if (y == 1 || y == 8) c = Color.Lerp(c, tinDark, 0.45f);                                     // seams
                        if (neck && y == 18) c = Color.Lerp(c, tinDark, 0.5f);                                       // the filler
                    }
                    else if (spout) c = Color.Lerp(tinDark, tinMid, 0.7f);
                    else if (rose) c = Color.Lerp(tinDark, tinMid, 0.45f);
                    else if (handle) c = Color.Lerp(tinDark, tinMid, 0.6f);
                    cpx[y * CW_ + x] = c;
                }
            InkEdges(cpx, CW_, CH_, 0.5f);
            var ctx = NewTex(CW_, CH_, "Watering can");
            ctx.SetPixels32(cpx); ctx.Apply(false, true);
            canSprite = Sprite.Create(ctx, new Rect(0, 0, CW_, CH_), new Vector2(0.42f, 0f), CW_ / 0.46f);
            Own(ctx, canSprite);

            var root = new GameObject("Saba’s corner").transform; root.SetParent(transform, false);
            sabaPage = NewRenderer(root, "Saba’s page", sabaPageSprite, -19);
            sabaSlate = NewRenderer(root, "Saba’s slate", slateSprite, -19);
            for (int i = 0; i < cans.Length; i++)
            {
                cans[i] = NewRenderer(root, $"Watering can {i + 1}", canSprite, -18);
                cans[i].flipX = i == 1;                       // one turned the other way, as cans set down are
            }
        }

        /// <summary>The chalk on Saba's slate: each line's height from the top, then its words' lengths (0: the ring).</summary>
        static readonly int[][] SlateRows =
        {
            new[] { 12, 4, 3, 5, 2 },
            new[] { 16, 3, 1, 3, 1, 3, 0, 3, 2 },
            new[] { 20, 5, 4, 6 },
            new[] { 25, 2, 5 },
        };

        /// <summary>Darken every opaque pixel on a sprite's silhouette toward the street's ink (the painting's outline).</summary>
        static void InkEdges(Color32[] px, int w, int h, float k)
        {
            var ink = new Color32(0x2E, 0x29, 0x24, 0xFF);
            var src = (Color32[])px.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = src[y * w + x];
                    if (c.a < 128) continue;
                    bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1
                                || src[y * w + x - 1].a < 128 || src[y * w + x + 1].a < 128 || src[(y - 1) * w + x].a < 128 || src[(y + 1) * w + x].a < 128;
                    if (edge) px[y * w + x] = Color32.Lerp(c, new Color32(ink.r, ink.g, ink.b, c.a), k);
                }
        }

        Texture2D NewTex(int w, int h, string name) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name, hideFlags = HideFlags.HideAndDontSave };

        void Own(Texture2D t, Sprite s)
        {
            s.hideFlags = HideFlags.HideAndDontSave;
            ownedAssets.Add(t); ownedAssets.Add(s);
        }

        static SpriteRenderer NewRenderer(Transform root, string name, Sprite sp, int order)
        {
            var go = new GameObject(name); go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order; sr.enabled = false;
            return sr;
        }
    }
}
