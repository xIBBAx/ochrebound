using System;
using System.Collections.Generic;
using Ochrebound.Core.Story;
using Ochrebound.Game.Story;
using Ochrebound.Game.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ochrebound.Game.Menu
{
    /// <summary>
    /// THE FIELD LEDGER (1 Dec 2026; docs/STORY.md + OCHREBOUND_Master_Narrative.txt): Ishia and Kai's hand-bound
    /// street notebook, opened from the street (L or Tab) or from the Pause page. Two parchment leaves:
    ///   1. PLACES WALKED — the eight places of the Old Quarter (PlaceLedger.Places). Unwalked places stay unwritten
    ///      (zero spoilers: places introduce themselves only on arrival); each walked place carries its marginal sigil
    ///      from place_sigils.png, its canon epithet, a short field line in the siblings' own hand, and an ochre
    ///      thumbprint Proof-Seal (Ink.Thumbprint).
    ///   2. LIVING NOTES — six quiet, unannounced observations witnessed on the street (Comma waking on the fresh
    ///      sheets, the way home through the laundry arch, the High Parapet, Chalk-Moths settling at the boots, a
    ///      Giant's laugh shuddering the quarter, and the three-beat hum behind the Walled-Up Arch).
    ///   3. THE LAST HOUR (10 Dec 2026, once the first Proof-Seal is pressed at the Listening Desk) — the seals (a print for
    ///      each one pressed, the newest named, as each chapter adds its own), the
    ///      Desk, the page in Noor's hand, and the four folios of the Unfinished Atlas in the order they were found (newest
    ///      first, because the hour can only be read backwards), each one blank until it is.
    /// Nothing ever shows while walking; opened only when the player asks for it. Allocation-free per frame when still.
    /// </summary>
    public sealed class FieldLedger
    {
        public sealed class Note
        {
            public string Id, Title, Text;
            public bool Seen;
        }

        public static readonly List<Note> Notes = new List<Note>
        {
            new Note
            {
                Id = "comma",
                Title = "COMMA ON THE FRESH SHEETS",
                Text = "Belongs to nobody. The town swears she can tell a smooth page from a true one. She just likes warm paper."
            },
            new Note
            {
                Id = "home",
                Title = "THE WAY HOME",
                Text = "Up nine worn treads behind the laundry arch into cool shade. The oil jar on the sill still smells of dry clay."
            },
            new Note
            {
                Id = "parapet",
                Title = "THE BASIN FROM ABOVE",
                Text = "From the High Parapet the aqueducts cross the valley like ruled lines drawn across a ledger page."
            },
            new Note
            {
                Id = "moths",
                Title = "CHALK-MOTHS AT THE BOOTS",
                Text = "Stand still by the Door or the sealed brick and the pale moths come down to fold their wings on the paving."
            },
            new Note
            {
                Id = "laugh",
                Title = "THE MOUNTAIN\u2019S LAUGH",
                Text = "The pigeons and kiln-swifts lift first. Then the indigo vat rings. Only the street shakes, never the stone above."
            },
            new Note
            {
                Id = "arch",
                Title = "THE LISTENING STONE",
                Text = "Behind the walled-up brick, a dry draught of paper-dust and a faint three-beat hum, slow as a mountain\u2019s pulse."
            },
            new Note
            {
                Id = "swifts",
                Title = "SWIFTS AT DUSK",
                Text = "When the light turns amber the kiln-swifts leave the warm flues together and go up to feed on the evening air."
            },
            new Note
            {
                Id = "wish",
                Title = "A WISH OVER THE BASIN",
                Text = "Stop under the night and look up long enough, and something crosses the sky. Neither of them says what they asked for."
            },
        };

        /// <summary>Short canon field lines for each place in PlaceLedger.Places (same ids).</summary>
        static readonly Dictionary<string, string> PlaceNotes = new Dictionary<string, string>
        {
            { "bridge", "Fresh prints drying beside the press; Comma owns the top sheet." },
            { "door", "Cut into the lintel, worn smooth by palms: To the world, for the world." },
            { "lane", "Forge smoke, planed timber and sparks: every trade works in the open." },
            { "square", "Warm loaves, dipped quills and clay turning under a sunlit well." },
            { "steps", "Indigo vats at the foot; thirteen worn treads climbing into the fig crown." },
            { "parapet", "The whole quarter falls away below the coping, under both Titans\u2019 gaze." },
            { "scar", "His hands are holding the ridge down, like a scribe holding a page flat in the wind." },
            { "walled", "Mortar older than the wall beside it. Even the moths gather along its seam." },
        };

        static readonly string[] SigilOrder = { "bridge", "door", "lane", "square", "steps", "parapet", "scar", "walled" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var n in Notes) n.Seen = false;
        }

        public static void Witness(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            for (int i = 0; i < Notes.Count; i++)
            {
                if (Notes[i].Id == id)
                {
                    if (!Notes[i].Seen)
                    {
                        Notes[i].Seen = true;
                        Debug.Log($"[Ochrebound] ledger: noted {Notes[i].Title} ({WitnessedCount} of {Notes.Count})");
                    }
                    return;
                }
            }
        }

        public static bool HasWitnessed(string id)
        {
            for (int i = 0; i < Notes.Count; i++) if (Notes[i].Id == id) return Notes[i].Seen;
            return false;
        }

        public static int WitnessedCount
        {
            get { int n = 0; for (int i = 0; i < Notes.Count; i++) if (Notes[i].Seen) n++; return n; }
        }

        public static string CombinedTally => $"{PlaceLedger.Tally}   \u00B7   Notes  \u00B7  {WitnessedCount} of {Notes.Count}";

        public readonly CanvasGroup Group;
        public Action Closed;
        public readonly Drift Frame = new Drift(), Leaf = new Drift();
        public int Tab => tab;
        public bool Open => Group.alpha > 0.01f && Group.blocksRaycasts;

        readonly MenuStyle style;
        readonly RectTransform panel, body;
        readonly TextMeshProUGUI[] tabs = new TextMeshProUGUI[3];
        readonly RawImage tabRule, closeRule;
        readonly TextMeshProUGUI head, caption, tally, creed, closeWord;
        readonly Texture2D sigils;
        int tab;
        float closeLit, closeW;
        bool closeHover;
        static readonly string[] TabNames = { "Places Walked", "Living Notes", "The Last Hour" };
        /// <summary>The Last Hour's leaf is bound in once the first Proof-Seal is pressed.</summary>
        static int TabCount => StoryService.Has(StoryBeats.LessonDone) ? 3 : 2;
        static float TabX(int i, int n) => n == 3 ? -380f + 380f * i : -175f + 350f * i;
        const float PanelW = 1220f, PanelH = 812f;

        public FieldLedger(RectTransform canvas, MenuStyle style)
        {
            this.style = style;
            sigils = Resources.Load<Texture2D>("Menu/place_sigils");
            var root = MenuUi.Stretch(MenuUi.Rect("Field ledger", canvas));
            Group = MenuUi.Group(root);
            var dim = MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Dim", Texture2D.whiteTexture, Ink.A(Ink.Night, 0.38f)).transform);
            MenuUi.Backdrop(dim, () => Closed?.Invoke());          // a press begun and ended outside the folio closes it

            panel = MenuUi.At(MenuUi.Rect("Folio", root), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PanelW, PanelH));
            var paper = MenuUi.Stretch((RectTransform)MenuUi.Raw(panel, "Parchment", Ink.Paper(), Ink.A(Ink.Parchment, 0.97f)).transform);
            paper.GetComponent<RawImage>().uvRect = new Rect(0, 0, PanelW / 256f, PanelH / 256f);
            // eat clicks on the parchment so clicking inside never accidentally closes the ledger
            var blocker = paper.gameObject.GetComponent<RawImage>(); blocker.raycastTarget = true;
            FrameLines(panel, 14f, 1.6f, 0.55f); FrameLines(panel, 20f, 0.8f, 0.35f);

            var serif = style != null ? style.Serif : null;
            var italic = style != null ? style.SerifItalic : null;

            head = MenuUi.Text(panel, "Heading", serif, TypeRole.Body, Ink.A(Ink.Black, 0.88f), TextAlignmentOptions.Center);
            head.text = "FIELD LEDGER"; head.characterSpacing = 30f;
            MenuUi.At((RectTransform)head.transform, new Vector2(0.5f, 1f), new Vector2(0, -40f), new Vector2(700f, 40f));

            for (int i = 0; i < tabs.Length; i++)
            {
                var t = MenuUi.Text(panel, "Leaf " + TabNames[i], serif, TypeRole.Label, Ink.A(Ink.Brown, 0.8f), TextAlignmentOptions.Center);
                t.text = TabNames[i].ToUpperInvariant(); t.characterSpacing = 14f; tabs[i] = t;
                var rt = MenuUi.At((RectTransform)t.transform, new Vector2(0.5f, 1f), new Vector2(TabX(i, 2), -92f), new Vector2(330f, 34f));
                int k = i;
                MenuUi.HitArea(rt, () => { }, () => SetTab(k));
            }
            tabRule = MenuUi.Raw(panel, "Leaf rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0.85f));
            var sep = MenuUi.Raw(panel, "Rule under leaves", Texture2D.whiteTexture, Ink.A(Ink.Black, 0.18f));
            MenuUi.At((RectTransform)sep.transform, new Vector2(0.5f, 1f), new Vector2(0, -128f), new Vector2(PanelW - 120f, 1f));

            caption = MenuUi.Text(panel, "Caption", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.88f), TextAlignmentOptions.Center);
            caption.text = "Every checked page carries an ochre thumbprint.";
            MenuUi.At((RectTransform)caption.transform, new Vector2(0.5f, 1f), new Vector2(0, -142f), new Vector2(900f, 28f));

            body = MenuUi.Stretch(MenuUi.Rect("Entries", panel));

            var footSep = MenuUi.Raw(panel, "Footer rule", Texture2D.whiteTexture, Ink.A(Ink.Black, 0.14f));
            MenuUi.At((RectTransform)footSep.transform, new Vector2(0.5f, 0f), new Vector2(0, 92f), new Vector2(PanelW - 120f, 1f));

            closeWord = MenuUi.Text(panel, "Close", serif, TypeRole.Label, Ink.A(Ink.Brown, 0.85f), TextAlignmentOptions.Left);
            closeWord.text = "CLOSE"; closeWord.characterSpacing = 16f;
            closeWord.ForceMeshUpdate(); closeW = closeWord.preferredWidth * 0.96f;
            var cr = MenuUi.At((RectTransform)closeWord.transform, new Vector2(0, 0), new Vector2(72f, 46f), new Vector2(140f, 32f));
            cr.pivot = new Vector2(0f, 0.5f);
            closeRule = MenuUi.Raw(cr, "Rule", Ink.Hairline(), Ink.A(Ink.Rubric, 0.85f));
            var crr = (RectTransform)closeRule.transform; crr.anchorMin = crr.anchorMax = new Vector2(0, 0); crr.pivot = new Vector2(0, 0.5f); crr.anchoredPosition = new Vector2(-2f, 2f); crr.sizeDelta = new Vector2(0f, 8f);
            MenuUi.HitArea(cr, () => closeHover = true, () => Closed?.Invoke());

            tally = MenuUi.Text(panel, "Tally", serif, TypeRole.Label, Ink.A(Ink.Brown, 0.78f), TextAlignmentOptions.Center);
            tally.characterSpacing = 10f;
            MenuUi.At((RectTransform)tally.transform, new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(560f, 26f));

            creed = MenuUi.Text(panel, "Creed", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.78f), TextAlignmentOptions.Right);
            creed.text = "To the world, for the world.";
            MenuUi.At((RectTransform)creed.transform, new Vector2(1, 0), new Vector2(-72f, 44f), new Vector2(360f, 28f));

            Frame.Add((RectTransform)head.transform, () => 6f);
            for (int i = 0; i < tabs.Length; i++) { int k = i; Frame.Add((RectTransform)tabs[i].transform, () => 5f + k * 0.1f); }
            Frame.Add((RectTransform)tabRule.transform, () => 5.5f);
            Frame.Add((RectTransform)caption.transform, () => 4.2f);
            Frame.Add((RectTransform)closeWord.transform, () => 2f).Add((RectTransform)tally.transform, () => 2.2f).Add((RectTransform)creed.transform, () => 2.4f);
            Frame.Snap(false);
            SetTab(0);
        }

        static void FrameLines(RectTransform p, float inset, float w, float a)
        {
            var c = Ink.A(Ink.Black, a);
            void Line(string n, Vector2 amin, Vector2 amax, Vector2 omin, Vector2 omax)
            {
                var r = (RectTransform)MenuUi.Raw(p, n, Texture2D.whiteTexture, c).transform;
                r.anchorMin = amin; r.anchorMax = amax; r.offsetMin = omin; r.offsetMax = omax;
            }
            Line("Frame top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(inset, -inset - w), new Vector2(-inset, -inset));
            Line("Frame bottom", new Vector2(0, 0), new Vector2(1, 0), new Vector2(inset, inset), new Vector2(-inset, inset + w));
            Line("Frame left", new Vector2(0, 0), new Vector2(0, 1), new Vector2(inset, inset), new Vector2(inset + w, -inset));
            Line("Frame right", new Vector2(1, 0), new Vector2(1, 1), new Vector2(-inset - w, inset), new Vector2(-inset, -inset));
        }

        public void Show(bool on)
        {
            if (on) { closeHover = false; RebuildLeaf(); }
            Frame.Set(on);
            Leaf.Set(on, on ? 0.04f : 0f);
            MenuUi.Show(Group, on);
        }

        public void SetTab(int t)
        {
            int n = TabCount;
            tab = ((t % n) + n) % n;
            RebuildLeaf();
        }

        public void Keys(int change, int leafStep, bool confirm, bool back)
        {
            if (back) { Closed?.Invoke(); return; }
            if (leafStep != 0) { SetTab(tab + leafStep); return; }
            if (change != 0) { SetTab(tab + change); return; }
            if (confirm) Closed?.Invoke();
        }

        public void Tick(float dt, float targetAlpha)
        {
            if (Group.alpha <= 0f && targetAlpha <= 0f) return;
            Group.alpha = Mathf.MoveTowards(Group.alpha, targetAlpha, dt * (targetAlpha > Group.alpha ? 4.5f : 6f));
            Frame.Tick(dt); Leaf.Tick(dt);
            closeLit = Mathf.MoveTowards(closeLit, closeHover ? 1f : 0f, dt * 5f);
            closeWord.color = Color.Lerp(Ink.A(Ink.Brown, 0.85f), Ink.Rubric, MenuUi.Ease(closeLit));
            ((RectTransform)closeRule.transform).sizeDelta = new Vector2(closeW * MenuUi.Ease(closeLit), 8f);
            closeHover = false;
        }

        void RebuildLeaf()
        {
            Leaf.Clear();
            foreach (Transform c in body) UnityEngine.Object.Destroy(c.gameObject);
            int shown = TabCount;
            if (tab >= shown) tab = 0;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].gameObject.SetActive(i < shown);
                tabs[i].color = i == tab ? Ink.Rubric : Ink.A(Ink.Brown, 0.72f);
                var trt = (RectTransform)tabs[i].transform;
                if (Mathf.Abs(trt.anchoredPosition.x - TabX(i, shown)) > 0.5f) trt.anchoredPosition = new Vector2(TabX(i, shown), -92f);
            }
            tabs[tab].ForceMeshUpdate();
            var tr = (RectTransform)tabRule.transform; float tw = tabs[tab].preferredWidth;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 1f); tr.pivot = new Vector2(0f, 0.5f);
            tr.sizeDelta = new Vector2(tw, 8f); tr.anchoredPosition = new Vector2(TabX(tab, shown) - tw * 0.5f, -131f);

            caption.text = tab == 0
                ? "Places introduce themselves only when you walk into them. Every walked place carries an ochre thumbprint."
                : tab == 1 ? "Quiet things noticed along the street, left blank until Ishia and Kai witness them."
                : "Pages in their parents\u2019 hands, in the order found. Each one found was written earlier than the last.";
            tally.text = shown == 3
                ? $"{PlaceLedger.SeenCount} OF {PlaceLedger.Places.Count} PLACES   \u00B7   {WitnessedCount} OF {Notes.Count} NOTES   \u00B7   {StoryService.FoliosFound} OF {LastHour.Places.Length} FOLIOS"
                : $"{PlaceLedger.SeenCount} OF {PlaceLedger.Places.Count} PLACES   \u00B7   {WitnessedCount} OF {Notes.Count} NOTES";
            ((RectTransform)tally.transform).sizeDelta = new Vector2(shown == 3 ? 820f : 560f, 26f);

            var serif = style != null ? style.Serif : null;
            var italic = style != null ? style.SerifItalic : null;
            var thumb = Ink.Thumbprint();

            if (tab == 0)
            {
                const float ColW = 508f, RowH = 124f, TopY = -188f;
                for (int i = 0; i < PlaceLedger.Places.Count; i++)
                {
                    var p = PlaceLedger.Places[i];
                    int col = i / 4, row = i % 4;
                    float x = col == 0 ? 74f : 638f;
                    float y = TopY - row * RowH;
                    var cell = MenuUi.At(MenuUi.Rect("Place " + p.Id, body), new Vector2(0, 1), new Vector2(x, y), new Vector2(ColW, RowH - 12f));

                    var rule = MenuUi.Raw(cell, "Bottom rule", Texture2D.whiteTexture, Ink.A(Ink.Black, p.Seen ? 0.14f : 0.08f));
                    MenuUi.At((RectTransform)rule.transform, new Vector2(0, 0), new Vector2(0, 4f), new Vector2(ColW, 1f));

                    if (p.Seen)
                    {
                        if (sigils != null)
                        {
                            int si = Array.IndexOf(SigilOrder, p.Id);
                            if (si >= 0)
                            {
                                var sg = MenuUi.Raw(cell, "Sigil", sigils, Ink.A(Color.white, 0.9f));
                                sg.uvRect = new Rect(si / (float)SigilOrder.Length, 0f, 1f / SigilOrder.Length, 1f);
                                MenuUi.At((RectTransform)sg.transform, new Vector2(0, 1), new Vector2(0, -4f), new Vector2(28f, 28f));
                            }
                        }
                        var nm = MenuUi.Text(cell, "Name", serif, TypeRole.Label, Ink.A(Ink.Black, 0.9f), TextAlignmentOptions.TopLeft);
                        nm.text = p.Name; nm.characterSpacing = 12f;
                        MenuUi.At((RectTransform)nm.transform, new Vector2(0, 1), new Vector2(38f, -6f), new Vector2(ColW - 92f, 28f));

                        var ep = MenuUi.Text(cell, "Note", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.92f), TextAlignmentOptions.TopLeft);
                        ep.textWrappingMode = TextWrappingModes.Normal; ep.lineSpacing = -4f;
                        ep.text = PlaceNotes.TryGetValue(p.Id, out string noteStr) ? noteStr : p.Line;
                        MenuUi.At((RectTransform)ep.transform, new Vector2(0, 1), new Vector2(38f, -38f), new Vector2(ColW - 96f, 66f));

                        var seal = MenuUi.Raw(cell, "Proof seal", thumb, Ink.A(Color.white, 0.68f));
                        var sr = MenuUi.At((RectTransform)seal.transform, new Vector2(1, 1), new Vector2(-4f, -10f), new Vector2(46f, 56f));
                        sr.localRotation = Quaternion.Euler(0f, 0f, -8f + (i % 3) * 7f);
                    }
                    else
                    {
                        var blank = MenuUi.Text(cell, "Unwritten", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.38f), TextAlignmentOptions.MidlineLeft);
                        blank.text = "An unwritten leaf.";
                        MenuUi.At((RectTransform)blank.transform, new Vector2(0, 1), new Vector2(12f, -30f), new Vector2(ColW - 24f, 44f));
                    }
                    int k = i;
                    Leaf.Add(cell, () => k * 0.5f);
                }
            }
            else if (tab == 2) LastHourLeaf(serif, italic, thumb);
            else
            {
                const float ColW = 508f, RowH = 124f, TopY = -188f;   // four rows of two, the places page's own spacing
                for (int i = 0; i < Notes.Count; i++)
                {
                    var n = Notes[i];
                    int col = i % 2, row = i / 2;
                    float x = col == 0 ? 74f : 638f;
                    float y = TopY - row * RowH;
                    var cell = MenuUi.At(MenuUi.Rect("Note " + n.Id, body), new Vector2(0, 1), new Vector2(x, y), new Vector2(ColW, RowH - 12f));

                    var rule = MenuUi.Raw(cell, "Bottom rule", Texture2D.whiteTexture, Ink.A(Ink.Black, n.Seen ? 0.14f : 0.08f));
                    MenuUi.At((RectTransform)rule.transform, new Vector2(0, 0), new Vector2(0, 4f), new Vector2(ColW, 1f));

                    if (n.Seen)
                    {
                        var mark = MenuUi.Raw(cell, "Rubric", Texture2D.whiteTexture, Ink.A(Ink.Rubric, 0.65f));
                        MenuUi.At((RectTransform)mark.transform, new Vector2(0, 1), new Vector2(0, -10f), new Vector2(2f, 92f));

                        var title = MenuUi.Text(cell, "Title", serif, TypeRole.Label, Ink.A(Ink.Black, 0.9f), TextAlignmentOptions.TopLeft);
                        title.text = n.Title; title.characterSpacing = 12f;
                        MenuUi.At((RectTransform)title.transform, new Vector2(0, 1), new Vector2(18f, -6f), new Vector2(ColW - 76f, 28f));

                        var desc = MenuUi.Text(cell, "Text", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.94f), TextAlignmentOptions.TopLeft);
                        desc.textWrappingMode = TextWrappingModes.Normal; desc.lineSpacing = -3f;
                        desc.text = n.Text;
                        MenuUi.At((RectTransform)desc.transform, new Vector2(0, 1), new Vector2(18f, -40f), new Vector2(ColW - 82f, 70f));   // three lines inside the row

                        var seal = MenuUi.Raw(cell, "Proof seal", thumb, Ink.A(Color.white, 0.72f));
                        var sr = MenuUi.At((RectTransform)seal.transform, new Vector2(1, 1), new Vector2(-4f, -12f), new Vector2(46f, 56f));
                        sr.localRotation = Quaternion.Euler(0f, 0f, -6f + (i % 3) * 6f);
                    }
                    else
                    {
                        var blank = MenuUi.Text(cell, "Unwritten", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.38f), TextAlignmentOptions.MidlineLeft);
                        blank.text = "Still unwritten.";
                        MenuUi.At((RectTransform)blank.transform, new Vector2(0, 1), new Vector2(18f, -46f), new Vector2(ColW - 36f, 44f));
                    }
                    int k = i;
                    Leaf.Add(cell, () => k * 0.6f);
                }
            }
            Leaf.Snap(false);
            Leaf.Set(Frame.Shown, Frame.Shown ? 0.02f : 0f);
        }

        /// <summary>The third leaf: on the left what the Desk gave them (the seal, the Desk, the page in Noor's hand); on the
        /// right the four folios in the order found, the newest the parents wrote first.</summary>
        void LastHourLeaf(TMP_FontAsset serif, TMP_FontAsset italic, Texture2D thumb)
        {
            const float ColW = 508f, RowH = 124f, TopY = -188f;
            var st = StoryService.Story;

            RectTransform Cell(string name, float x, float y, float h)
            {
                var c = MenuUi.At(MenuUi.Rect(name, body), new Vector2(0, 1), new Vector2(x, y), new Vector2(ColW, h));
                var rule = MenuUi.Raw(c, "Bottom rule", Texture2D.whiteTexture, Ink.A(Ink.Black, 0.12f));
                MenuUi.At((RectTransform)rule.transform, new Vector2(0, 0), new Vector2(0, 4f), new Vector2(ColW, 1f));
                return c;
            }
            TextMeshProUGUI Words(RectTransform c, string name, TMP_FontAsset f, TypeRole size, Color col, float x, float y, float w, float h, string text, float spacing = 0f)
            {
                var t = MenuUi.Text(c, name, f, size, col, TextAlignmentOptions.TopLeft);
                t.textWrappingMode = TextWrappingModes.Normal; t.lineSpacing = -3f; t.characterSpacing = spacing; t.text = text;
                MenuUi.At((RectTransform)t.transform, new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
                return t;
            }

            // the seals, one print for each pressed (10 Dec 2026: Chapters 2 to 5), the newest on top and named
            int pressed = Mathf.Max(1, DeskLessons.SealsPressed(st));
            var latest = DeskLessons.One;
            foreach (var l in DeskLessons.All) if (st.Has(l.Done)) latest = l;
            var seal = Cell("Proof-Seal", 74f, TopY, RowH * 2f - 12f);
            for (int i = pressed - 1; i >= 0; i--)
            {
                bool newest = i == 0;
                var print = MenuUi.Raw(seal, newest ? "Print" : $"Print {pressed - i}", thumb, Ink.A(Color.white, newest ? 0.9f : 0.55f - 0.12f * i));
                var pr = MenuUi.At((RectTransform)print.transform, new Vector2(0, 1), new Vector2(6f + 9f * i, -14f - 5f * i), new Vector2(96f, 118f));
                pr.localRotation = Quaternion.Euler(0f, 0f, -6f + 11f * i);
            }
            Words(seal, "Seal", serif, TypeRole.Label, Ink.A(Ink.Black, 0.9f), 124f, -18f, ColW - 130f, 56f, latest.SealTitle.ToUpperInvariant(), 10f);
            Words(seal, "Why", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.94f), 124f, -84f, ColW - 130f, 70f, latest.SealLine);
            string tally = latest == DeskLessons.Five
                ? "Five prints, the whole First Pillar. The smooth page hangs over Orrin\u2019s press, every line traced, and one shutter of the Spire stands open."
                : latest == DeskLessons.Four
                ? "Four prints on the First Pillar. Saba\u2019s slate keeps Thursday blank, and the dye beds had their hundred and twenty litres."
                : latest == DeskLessons.Three
                ? "Three prints on the First Pillar. Orrin\u2019s index runs one to four, and the arch hums its three beats twice."
                : latest == DeskLessons.Two
                    ? "On Kai\u2019s tally of the Shared Bridge: the dye cart crosses in two loads, and every new brace has its tick."
                    : "On Kai\u2019s tally of the Shared Bridge: thirty-nine planks ring true, and seventeen is still cracked.";
            Words(seal, "Kai's tally", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.75f), 124f, -160f, ColW - 130f, 60f, tally);
            Leaf.Add(seal, () => 0f);

            var desk = Cell("Desk", 74f, TopY - RowH * 2f, RowH - 12f);
            Words(desk, "Title", serif, TypeRole.Label, Ink.A(Ink.Black, 0.9f), 18f, -6f, ColW - 30f, 28f, "THE LISTENING DESK", 12f);
            Words(desk, "Text", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.94f), 18f, -38f, ColW - 30f, 70f,
                  "Under the Presshouse. It says where every change comes from, and changes nothing until a person presses it.");
            Leaf.Add(desk, () => 0.5f);

            var noor = Cell("Noor's page", 74f, TopY - RowH * 3f, RowH - 12f);
            Words(noor, "Title", serif, TypeRole.Label, Ink.A(Ink.Black, 0.9f), 18f, -6f, ColW - 30f, 28f, "THE PAGE WITH NO ORIGINAL", 12f);
            Words(noor, "Text", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.94f), 18f, -38f, ColW - 30f, 70f,
                  "In Noor\u2019s hand: The thread holds. Keep writing. <s>We were wrong about the machine.</s> Copies never keep a crossing-out.");
            Leaf.Add(noor, () => 1f);

            for (int i = 0; i < LastHour.Places.Length; i++)
            {
                var c = Cell("Folio " + i, 638f, TopY - i * RowH, RowH - 12f);
                var f = st.FoliosFound().Count > i ? LastHour.ByFindOrder(i) : null;
                if (f != null)
                {
                    var mark = MenuUi.Raw(c, "Rubric", Texture2D.whiteTexture, Ink.A(Ink.Rubric, 0.65f));
                    MenuUi.At((RectTransform)mark.transform, new Vector2(0, 1), new Vector2(0, -10f), new Vector2(2f, 92f));
                    Words(c, "Time", serif, TypeRole.Label, Ink.Rubric, 18f, -6f, 90f, 28f, f.Time, 6f);
                    Words(c, "Hand", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.75f), 100f, -9f, ColW - 110f, 24f, f.Hand == "Noor" ? "Noor\u2019s hand" : "Idris\u2019s hand");
                    Words(c, "Text", italic, TypeRole.Secondary, Ink.A(Ink.Black, 0.88f), 18f, -38f, ColW - 30f, 74f, f.Text);
                }
                else
                {
                    Words(c, "Unwritten", italic, TypeRole.Secondary, Ink.A(Ink.Brown, 0.38f), 18f, -40f, ColW - 36f, 44f, "Not yet found.");
                }
                int k = i;
                Leaf.Add(c, () => 1.5f + k * 0.5f);
            }
        }
    }
}
