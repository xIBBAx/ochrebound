using System.Collections.Generic;
using Ochrebound.Core.Settings;
using Ochrebound.Core.World;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Story;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The quarter's night, house by house (10 Dec 2026; <see cref="TownNight"/>). Each lit street window keeps its
    /// household's hours: the lamps go out one after another as the night gets on (someone comes to the lamp first, and
    /// is still there as it goes down), the bakers' lamp is lit again long before the light, and the three who built
    /// what they learned (Hesper, Orrin, Saba) are up late by a better lamp, brighter and steadier, which the street
    /// mentions once the first night it is seen. Between times someone crosses the room, or comes to the window to look
    /// out: a soft dark figure the NightPane shader takes out of the lit glass, only in windows wide enough to hold one,
    /// and never one that appears in the middle of the glass. Reduced Motion keeps the hours (a lamp only goes down or
    /// comes up) and shows no one walking.
    /// </summary>
    public sealed partial class NightOfTheBasin
    {
        /// <summary>A better lamp's light, against a wick in a dish.</summary>
        const float BetterGain = 1.28f;
        static readonly Color BetterSpill = new Color(1.00f, 0.66f, 0.34f, 0f), BetterPane = new Color(1.00f, 0.84f, 0.58f, 0f);
        static readonly int FigureId = Shader.PropertyToID("_Figure"), FigureQuadId = Shader.PropertyToID("_FigureQuad");
        /// <summary>A person's height in each street plane's own units (the painted doors and windows give the scale).</summary>
        const float PersonL4 = 0.72f, PersonL3 = 0.56f;

        sealed class Home
        {
            public TownNight.Household House;
            public int Window, Group;
            public SpriteRenderer Spill, Pane;
            public bool Figures;
            public float OpeningW, QuadHalf, Person, LampX;
            public bool BedLeft;
            public bool Lit = true, Better, Known;
            public float Share = 1f, ChangeAt = -1f, Cover;
            public double ShowSince;
            public Vector4 FigureSet;
        }

        readonly List<Home> homes = new List<Home>();
        Home[] homeOfGroup;
        bool[] betterGroup;
        MaterialPropertyBlock figureBlock;
        float lampNow, beatsReadAt = -1e9f, clockReadAt = -1e9f, nightFellAt = -1f, saidAt = -1e9f, lookedAt = -1e9f;
        int clockMinute, townMinute = -1, forcedMinute = -2;
        static readonly HashSet<string> SaidLamps = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHouseholds() { SaidLamps.Clear(); }

        /// <summary>QA: the town's minute of the day now (-1 before the first night), the lamps lit in households, the
        /// better lamps burning, and the figures seen through the glass since play began.</summary>
        public int TownMinute => townMinute;
        public string TownClock => townMinute < 0 ? "" : $"{townMinute / 60:00}:{townMinute % 60:00}";
        public int HouseholdsLit { get { int n = 0; foreach (var h in homes) if (h.Lit) n++; return n; } }
        public int HouseholdCount => homes.Count;
        public int BetterLamps { get { int n = 0; foreach (var h in homes) if (h.Better) n++; return n; } }
        public int FiguresSeen { get; private set; }
        public int LampsPutOut { get; private set; }

        /// <summary>The pane's figure geometry, set once: the quad's size, the person's height on this plane, and where
        /// their head is above the quad's bottom.</summary>
        static Vector4 FigureQuad(in StreetWindows.Light l)
        {
            float person = l.Plane == "Plane L3" ? PersonL3 : PersonL4;
            float qw = l.W * StreetWindows.PaneMargin, qh = l.H * StreetWindows.PaneMargin;
            return new Vector4(qw, qh, person, (qh - l.H) * 0.5f + TownNight.HeadY(l.H, person));
        }

        /// <summary>BuildStreetWindows: a window with its group, spill and pane (shaped: lit through its painted opening).</summary>
        void NoteHome(in StreetWindows.Light l, int group, SpriteRenderer spill, SpriteRenderer pane, bool shaped)
        {
            var house = TownNight.For(l.Name);
            if (house == null) return;
            float person = l.Plane == "Plane L3" ? PersonL3 : PersonL4;
            int window = System.Array.IndexOf(StreetWindows.All, l);
            homes.Add(new Home
            {
                House = house, Window = window, Group = group, Spill = spill, Pane = pane,
                Figures = shaped && pane != null && l.Kind == StreetWindows.Kind.Window && l.W >= 0.3f * person,
                OpeningW = l.W, QuadHalf = l.W * StreetWindows.PaneMargin * 0.5f, Person = person,
                LampX = TownNight.LampX(window, l.W), BedLeft = TownNight.BedOnLeft(window),
                ShowSince = LiveClock.Time,
            });
        }

        void BindHomes()
        {
            int n = GroupLives != null ? GroupLives.Length : 0;
            homeOfGroup = new Home[n]; betterGroup = new bool[n];
            foreach (var h in homes) if (h.Group >= 0 && h.Group < n) homeOfGroup[h.Group] = h;
            int figures = 0; foreach (var h in homes) if (h.Figures) figures++;
            Debug.Log($"[Ochrebound] night: {homes.Count} households behind the street's windows, someone can be seen in {figures}");
        }

        Home HomeOf(int group) => homeOfGroup != null && group >= 0 && group < homeOfGroup.Length ? homeOfGroup[group] : null;
        bool Better(int[] groups, int i) => betterGroup != null && groups != null && i < groups.Length && groups[i] >= 0 && groups[i] < betterGroup.Length && betterGroup[groups[i]];

        /// <summary>The town's hour: the player's own clock when the hour follows it, the Night's own clock when they
        /// brought the night on themselves (from nine, at TownNight.Rate), early evening at Amber Dusk. QA stills can fix
        /// it: ochre-town-minute=HH:MM.</summary>
        int ReadTownMinute(float w, float now)
        {
            if (forcedMinute == -2)
            {
                forcedMinute = -1;
                var v = LaunchArgs.Value("ochre-town-minute");
                if (v != null)
                {
                    var p = v.Split(':');
                    if (p.Length == 2 && int.TryParse(p[0], out int hh) && int.TryParse(p[1], out int mm)) forcedMinute = ((hh * 60 + mm) % 1440 + 1440) % 1440;
                }
            }
            if (forcedMinute >= 0) return forcedMinute;
            var s = SettingsService.Current;
            if (s != null && s.HourFromClock)
            {
                if (now - clockReadAt > 5f || now < clockReadAt) { clockReadAt = now; clockMinute = StreetExpression.LocalMinutes(); }
                return clockMinute;
            }
            if (w < 0.5f) { nightFellAt = -1f; return TownNight.Dusk; }
            if (nightFellAt < 0f || now < nightFellAt) nightFellAt = now;
            return TownNight.NightMinute(now - nightFellAt);
        }

        /// <summary>Each frame of the night: the hour, who is up, the lamps going out and coming on, and the better lamps.</summary>
        void Households(float now, bool calm)
        {
            if (homes.Count == 0) return;
            int was = townMinute;
            townMinute = ReadTownMinute(SceneLighting.Night, now);
            // a jump of the clock (the hour changed by hand, the night brought on again): the windows are simply as they
            // are at the new hour, nobody walks to every lamp at once
            bool jump = was < 0 || Mathf.Abs(TownNight.Evening(townMinute) - TownNight.Evening(was)) > 60;
            if (now - beatsReadAt > 1f || now < beatsReadAt)
            {
                beatsReadAt = now;
                foreach (var h in homes)
                {
                    bool better = h.House.Learned != null && StoryService.Has(h.House.Learned);
                    bool first = !h.Known; h.Known = true;
                    if (better == h.Better && !first) continue;
                    h.Better = better;
                    if (betterGroup != null && h.Group >= 0 && h.Group < betterGroup.Length) betterGroup[h.Group] = better;
                    if (first && !better) continue;      // the lamp it was built with keeps the colour it was built with
                    if (h.Spill != null) Tint(h.Spill, better ? BetterSpill : StreetSpill);
                    if (h.Pane != null) Tint(h.Pane, better ? BetterPane : StreetPane);
                    if (better) Debug.Log($"[Ochrebound] night: a better lamp behind the {h.House.Window} ({h.House.Who})");
                }
            }
            foreach (var h in homes)
            {
                bool lit = TownNight.Lit(h.House, townMinute, h.Better);
                if (jump) { h.Lit = lit; h.Share = lit ? 1f : 0f; h.ChangeAt = -1f; continue; }
                if (lit != h.Lit)
                {
                    h.Lit = lit; h.ChangeAt = now;
                    if (!lit) LampsPutOut++;
                    Debug.Log($"[Ochrebound] night: {TownClock}, {h.House.Who} {(lit ? "up, the lamp lit" : "to bed, the lamp out")}");
                }
                if (h.ChangeAt < 0f) { h.Share = h.Lit ? 1f : 0f; continue; }
                float u = now - h.ChangeAt;
                float end = h.Lit ? TownNight.RiseTime(calm) : TownNight.BedTime(calm);
                if (u >= end || u < 0f) { h.ChangeAt = -1f; h.Share = h.Lit ? 1f : 0f; }
                else h.Share = h.Lit ? TownNight.RiseLight(u, calm) : TownNight.BedLight(u, calm);
            }
            Look(now);
        }

        /// <summary>A window's share of its light now (its group's life): its lamp, and a little less of the spill while
        /// someone stands between the lamp and the glass. Sets the figure in the glass.</summary>
        float HomeLife(Home h, int group, float now, bool calm)
        {
            var f = new TownNight.Figure();
            bool seen = !calm && street > 0.5f && lampNow > 0.3f;
            if (TitleWindow.Active)
            {
                if (seen && h.Figures && h.Lit && h.House.Window == "printer's window")
                    f = TownNight.PressPass(TitleWindow.RoomAge, h.QuadHalf, h.Person);
            }
            else if (seen && h.Figures)
            {
                float u = now - h.ChangeAt;
                if (h.ChangeAt >= 0f)
                    f = h.Lit ? TownNight.RiseFigure(u, false, !h.BedLeft, h.LampX, h.QuadHalf, h.Person)
                              : TownNight.BedFigure(u, false, h.BedLeft, h.LampX, h.QuadHalf, h.Person);
                else if (h.Lit)
                {
                    f = TownNight.FigureAt(h.Window, now, h.OpeningW, h.QuadHalf, h.Person);
                    if (f.On && f.Since < h.ShowSince) f.On = false;     // already in the room when the window came into the light
                }
            }
            // a figure is shown only if it came in while the window was steadily lit and in the street's view
            if (!seen || !h.Lit || h.ChangeAt >= 0f) h.ShowSince = now;
            SetFigure(h, f);
            float life = h.Share;
            if (!h.Figures && !calm && h.Lit && h.ChangeAt < 0f && (GroupLives == null || group >= GroupLives.Length || GroupLives[group] >= 0.5f))
            {   // shutters and narrow windows: someone passing the lamp is a breath of shadow, as before
                float period = 17f + 4.3f * (group % 5) + 1.7f * (group % 3);
                float tp = Mathf.Repeat(now + group * 7.31f, period);
                float pass = tp < 1.6f ? Mathf.Sin(tp / 1.6f * Mathf.PI) : 0f;
                life *= 1f - 0.5f * pass * pass;
            }
            return life * (1f - 0.25f * h.Cover);
        }

        void SetFigure(Home h, in TownNight.Figure f)
        {
            if (h.Pane == null) return;
            var want = f.On ? new Vector4(f.X, f.Bob, 1f, 0f) : Vector4.zero;
            if (f.On && h.FigureSet.z < 0.5f) FiguresSeen++;
            h.Cover = f.On ? Mathf.Clamp01(1f - Mathf.Abs(f.X) / (h.QuadHalf + TownNight.HalfBody * h.Person)) * Mathf.Min(1f, 0.3f * h.Person / Mathf.Max(0.01f, h.OpeningW)) : 0f;
            // Reserve the per-pane block during the first lit exposure.
            if (figureBlock == null && TitleWindow.Active) figureBlock = new MaterialPropertyBlock();
            if ((want - h.FigureSet).sqrMagnitude < 1e-10f) return;
            h.FigureSet = want;
            figureBlock ??= new MaterialPropertyBlock();
            h.Pane.GetPropertyBlock(figureBlock);
            figureBlock.SetVector(FigureId, want);
            h.Pane.SetPropertyBlock(figureBlock);
        }

        /// <summary>The first night a better lamp is seen lit (in the street's view, nothing else open), the street says
        /// so once: who it is, and what they are up late with. One at a time, a few seconds apart.</summary>
        void Look(float now)
        {
            if (now - lookedAt < 0.5f && now >= lookedAt) return;
            lookedAt = now;
            if (now - saidAt < 8f && now >= saidAt) return;
            if (street < 0.5f || lampNow < 0.5f || StoryOverlay.Open || PauseMenu.AnyOpen || MenuRoot.Busy) return;
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var h in homes)
            {
                if (!h.Better || !h.Lit || h.Share < 0.95f || h.House.Lamp == null || SaidLamps.Contains(h.House.Window)) continue;
                var r = h.Pane != null ? h.Pane : h.Spill;
                if (r == null) continue;
                var v = cam.WorldToViewportPoint(r.bounds.center);
                if (v.x < 0.08f || v.x > 0.92f || v.y < 0.06f || v.y > 0.94f) continue;
                SaidLamps.Add(h.House.Window); saidAt = now;
                Postcard.Whisper(h.House.Lamp);
                Debug.Log($"[Ochrebound] night: {h.House.Lamp}");
                return;
            }
        }
    }
}
