using System;
using System.IO;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Their room, up the alley behind the laundry arch (owner, 2 Dec 2026: "once they go in ... users won't know where they
    /// went ... play a video where Kai and Ishia relax for a bit ... every time doing some random actions or motions in their
    /// room ... once user hits S ... the video should show they're packing up and going outside").
    ///
    /// While the two are home (HomeArch.Stage.Inside) the street gives way to short silent films of the room
    /// (StreamingAssets/home, listed in Resources/Home/home_films.json): one at random each visit, never the one shown just
    /// before, and while it plays the next is made ready, a different one again, taken on at its end, for as long as they
    /// stay in. S plays the way out: they gather their things and go out of the door into the light, and the street comes
    /// back as they come down the alley's stair (HomeArch.BeginOut). The films are silent: the street's own music plays on.
    /// Esc holds the film on its frame. A film that cannot play (a missing file, a browser that refuses it) is never waited
    /// on: the street simply stays, and the S on the sill works as it always did.
    /// </summary>
    public sealed class HomeFilm : MonoBehaviour
    {
        public static HomeFilm Instance { get; private set; }
        /// <summary>The film is over the street (any part of its fade).</summary>
        public bool Showing => group != null && group.alpha > 0.001f;
        /// <summary>QA: which rest film plays now (-1 none), how many have been taken on this visit, the way out playing.</summary>
        public int CurrentRest => phase == Phase.Rest && cur >= 0 ? slots[cur].Clip : -1;
        public int RestShown { get; private set; }
        public bool LeavingNow => phase == Phase.Leaving;
        public int RestCount => rest != null ? rest.Length : 0;
        /// <summary>QA: how far the room is up over the street (0 street .. 1 the film alone), and the S cue's alpha.</summary>
        public float Visible => group != null ? group.alpha : 0f;
        public float CueShown => glyph != null ? glyph.color.a : 0f;
        /// <summary>Made ready on W and not yet up (a quick way back in finds it still armed and keeps it).</summary>
        public bool Armed => phase == Phase.Armed;
        public bool Off => phase == Phase.Off;
        /// <summary>The room is fully up over the street, its film playing: an S from here plays the way out.</summary>
        public bool FullyUp => phase == Phase.Rest && Visible >= 0.999f;

        /// <summary>The room fills the frame, whether or not the menu holds the film back: a menu opened now opens in their room.</summary>
        public bool Whole => phase == Phase.Rest && fade >= 1f && cur >= 0;
        /// <summary>The frame the film stands at.</summary>
        public Texture Picture => cur >= 0 && slots[cur] != null ? slots[cur].Rt : null;
        /// <summary>The menu's camera takes the film over: it hangs on a wall of the menu's own world while this is 1 (MenuCameraRig).</summary>
        public float Veil { get => veil; set { veil = Mathf.Clamp01(value); if (group != null) group.alpha = Mathf.SmoothStep(0f, 1f, fade) * (1f - veil); } }
        float veil;

        const float FadeIn = 0.8f, Cross = 0.6f, FadeOut = 0.9f, PrepareTimeout = 8f;
        static readonly Vector2Int Size = new Vector2Int(1920, 1080);
        static int lastRest = -1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Instance = null; lastRest = -1; lastRestNight = -1; }

        [Serializable] class ListJ { public string[] rest; public string leave; public string[] night_rest; public string night_leave; }
        sealed class Slot
        {
            public VideoPlayer Vp; public RenderTexture Rt; public RawImage Img; public int Clip = -1;
            public bool Prepared, Failed, Finished, Playing, WorldPaused; public int SeekFrame = -1; public float A;
        }
        enum Phase { Off, Armed, Rest, Leaving }

        string[] rest; string leave;
        // Night of the Basin (5 Dec 2026): the room at night (lamplight, the moon in the window, a colossal shadow passing
        // outside) has films of its own; a visit begun at Night plays them, any other visit the day's
        string[] dayRest, nightRest; string dayLeave, nightLeave;
        static int lastRestNight = -1;
        /// <summary>QA: the films of the visit now readied or showing are the night's.</summary>
        public bool NightVisit { get; private set; }
        readonly Slot[] slots = new Slot[3];      // 0, 1: the room's films in turn; 2: the way out
        int cur = -1, next = -1;
        Phase phase;
        float armedFor, enterAt = -1f, cue, fade, parkedFor; bool parked;
        Action onOut; bool outCalled, outPending; float outPendingFor;
        Canvas canvas; CanvasGroup group; TextMeshProUGUI glyph; Image keyFace;
        System.Random rng;

        void Awake()
        {
            Instance = this;
            var j = Resources.Load<TextAsset>("Home/home_films");
            if (j != null)
            {
                var l = JsonUtility.FromJson<ListJ>(j.text);
                dayRest = l.rest; dayLeave = l.leave; nightRest = l.night_rest; nightLeave = l.night_leave;
                rest = dayRest; leave = dayLeave;
            }
            rng = new System.Random(Environment.TickCount);
        }

        void OnDestroy() { Stop(); if (Instance == this) Instance = null; }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern string OchreGiantUrl(string file);
#endif
        /// <summary>On the web, the page's in-memory copy (fetched once the street is up, webgl_living.html fetchHomeFilms);
        /// else, or until it has come, the file itself.</summary>
        static string UrlFor(string file)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { var blob = OchreGiantUrl(file); if (!string.IsNullOrEmpty(blob)) return blob; } catch (Exception e) { Ochrebound.Core.Diag.Fallback("the page's copy of " + file, e); }
#endif
            string r = Application.streamingAssetsPath;
            return r.Contains("://") ? r + "/" + file : Path.Combine(r, file);
        }

        int PickRest(int not1, int not2)
        {
            if (rest == null || rest.Length == 0) return -1;
            if (rest.Length == 1) return 0;
            for (int tries = 0; tries < 16; tries++)
            {
                int k = rng.Next(rest.Length);
                if (k != not1 && (k != not2 || rest.Length == 2)) return k;
            }
            return (Mathf.Max(0, not1) + 1) % rest.Length;
        }

        // ------------------------------------------------------------------------------------------------ the way in
        /// <summary>W under the arch: the first film and the way out are made ready while they walk in (about 3 s).</summary>
        public void Arm()
        {
            Stop();
            // the hour decides the visit's films, once, as they walk in (a visit never changes its films half way)
            bool night = GiantDirector.Curfew && nightRest != null && nightRest.Length > 0;
            if (night != NightVisit)
            {   // the other set: its own "last shown" (indices belong to one list)
                int keep = lastRest; lastRest = lastRestNight; lastRestNight = keep;
            }
            NightVisit = night;
            rest = night ? nightRest : dayRest;
            leave = night ? (string.IsNullOrEmpty(nightLeave) ? dayLeave : nightLeave) : dayLeave;
            if (rest == null || rest.Length == 0) return;
            Build();
            int first = PickRest(lastRest, -1);
            Load(0, first, rest[first]);
            if (!string.IsNullOrEmpty(leave)) Load(2, -1, leave); else slots[2].Failed = true;
            cur = -1; next = 0; phase = Phase.Armed; armedFor = 0f; enterAt = -1f; RestShown = 0;
            Debug.Log($"[Ochrebound] home film: {rest.Length} {(night ? "night" : "day")} room films, first {rest[first]}");
        }

        /// <summary>A visit that turned back before the room came up: the film stays readied for the next W (its players are
        /// never cut off while they prepare; it is let go once they are ready, if no W came meanwhile).</summary>
        public void Park() { if (phase == Phase.Armed) { parked = true; parkedFor = 0f; enterAt = -1f; } }

        /// <summary>W again: the readied film is theirs once more, its wait counted from now. If the hour crossed into or
        /// out of Night while parked, re-arm with the current hour's room films so night never plays a sunlit day room.</summary>
        public void Rearm()
        {
            if (phase != Phase.Armed) return;
            bool wantNight = GiantDirector.Curfew && nightRest != null && nightRest.Length > 0;
            if (wantNight != NightVisit) { Arm(); return; }
            parked = false; armedFor = 0f; enterAt = -1f;
        }

        /// <summary>They are gone into the shade: the room comes up as soon as its first film can play.</summary>
        public void Enter() { if (phase == Phase.Armed) enterAt = Time.unscaledTime; }

        /// <summary>S: the way out. False when no film is showing (the caller walks them out at once).</summary>
        public bool Leave(Action whenOut)
        {
            if (phase != Phase.Rest || !Showing) { Stop(); return false; }
            onOut = whenOut; outCalled = false; phase = Phase.Leaving;
            var s = slots[2];
            if (s.Prepared && !s.Failed)
            {   // every film of the room starts and ends on the same picture as the way out begins: a film about to end is
                // let finish, so the two join without a seam; else the way out comes up over it at once
                var c = cur >= 0 ? slots[cur] : null;
                double rem = c != null && c.Vp != null && c.Vp.length > 0.5 ? c.Vp.length - c.Vp.time : 99.0;
                outPending = c != null && !c.Finished && !c.Failed && rem < 1.2;
                outPendingFor = 0f;
                if (!outPending) PlayFromTop(s);
                return true;
            }
            // the way out is not ready: the room fades and they come out at once
            OutNow();
            return true;
        }

        /// <summary>They come out at once (owner, 3 Dec 2026: "instantly come back"): no way out is played; whatever of the
        /// room shows fades away over the street, and nothing showing yet is put away at once.</summary>
        public void Dismiss()
        {
            if (phase == Phase.Off) return;
            if (phase == Phase.Armed) { Park(); return; }                  // not up yet: kept readied (never cut off mid-prepare)
            if (!Showing) { Stop(); return; }
            onOut = null; outCalled = true; outPending = false; phase = Phase.Leaving;
        }

        /// <summary>W while the way out plays, or waits to: they stay in. The room's film comes back up over the way out, which
        /// is held paused, still prepared, for the next S (reloaded, it was not ready again in time and the next S went
        /// straight out without it). False once they are on their way down already.</summary>
        public bool StayIn()
        {
            if (phase != Phase.Leaving || outCalled) return false;
            var o = slots[2];
            if (o != null && o.Vp != null && o.Playing) { o.Vp.Pause(); o.Playing = false; o.Finished = false; }
            onOut = null; outPending = false; phase = Phase.Rest;
            Debug.Log("[Ochrebound] home film: they stay in");
            return true;
        }

        public void SetCue(float a) => cue = a;

        void OutNow()
        {
            if (outCalled) return;
            outCalled = true;
            var cb = onOut; onOut = null;
            cb?.Invoke();
        }

        // ------------------------------------------------------------------------------------------------ players
        void Build()
        {
            var cgo = new GameObject("Home film", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
            cgo.transform.SetParent(transform, false);
            canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 300;  // under the place cards (400) and the menu (1000)
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            group = cgo.GetComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i] = new Slot(); int idx = i;
                s.Rt = new RenderTexture(Size.x, Size.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                { name = $"Home film {i}", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, useMipMap = false };
                s.Rt.Create();
                var ig = new GameObject($"Picture {i}", typeof(RawImage), typeof(AspectRatioFitter));
                ig.transform.SetParent(cgo.transform, false);
                s.Img = ig.GetComponent<RawImage>(); s.Img.texture = s.Rt; s.Img.color = new Color(1f, 1f, 1f, 0f); s.Img.raycastTarget = false;
                var fit = ig.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
                var vp = ig.AddComponent<VideoPlayer>();
                vp.playOnAwake = false; vp.source = VideoSource.Url; vp.renderMode = VideoRenderMode.RenderTexture; vp.targetTexture = s.Rt;
                vp.audioOutputMode = VideoAudioOutputMode.None; vp.isLooping = false; vp.skipOnDrop = true; vp.waitForFirstFrame = true;
                vp.prepareCompleted += _ => s.Prepared = true;
                vp.loopPointReached += _ => s.Finished = true;
                vp.errorReceived += (_, msg) => { s.Failed = true; Debug.LogWarning($"[Ochrebound] home film {idx}: {msg}"); };
                s.Vp = vp;
            }
            var plate = new GameObject("Key slip", typeof(Image));
            plate.transform.SetParent(cgo.transform, false);
            keyFace = plate.GetComponent<Image>();
            keyFace.raycastTarget = false;
            keyFace.sprite = TypeScale.KeyStock;
            keyFace.type = Image.Type.Sliced;
            keyFace.pixelsPerUnitMultiplier = 1.666667f; // 100 native canvas units to a 60-unit key
            keyFace.color = Ink.A(Color.white, 0f);
            var rt = keyFace.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 92f);
            glyph = MakeS(plate.transform, "S", MenuStyle.Load(), Ink.A(Ink.Vellum, 0f));
            RefreshKeyGlyph();
        }

        /// <summary>Keep the room's exit glyph matched to the active Descend key binding.</summary>
        public void RefreshKeyGlyph()
        {
            string s = TypeScale.KeyName("descend");
            if (string.IsNullOrEmpty(s)) s = "S";
            if (glyph == null) return;
            glyph.text = s;
            keyFace.rectTransform.sizeDelta = new Vector2(Mathf.Max(60f, glyph.preferredWidth + 28f), 60f);
        }

        static TextMeshProUGUI MakeS(Transform parent, string name, MenuStyle style, Color c)
        {
            var gg = new GameObject(name, typeof(TextMeshProUGUI)); gg.transform.SetParent(parent, false);
            var g = gg.GetComponent<TextMeshProUGUI>();
            if (style != null && style.Serif != null) g.font = style.Serif;
            g.text = "S"; TypeScale.Apply(g, TypeRole.Heading); g.alignment = TextAlignmentOptions.Midline; g.raycastTarget = false; g.color = c;
            g.textWrappingMode = TextWrappingModes.NoWrap;
            var gr = g.rectTransform;
            gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one;
            gr.offsetMin = gr.offsetMax = Vector2.zero;
            return g;
        }

        void Load(int i, int clip, string file)
        {
            var s = slots[i];
            s.Clip = clip; s.Prepared = s.Failed = s.Finished = s.Playing = s.WorldPaused = false;
            s.Vp.url = UrlFor(file);
            s.Vp.Prepare();
        }

        /// <summary>Play from the first frame. The seek is made in the same frame as the play: on the web the engine's video
        /// clock is reset only by a seek made with the play (GiantActor.Rewind, 28 Nov 2026).</summary>
        void PlayFromTop(Slot s)
        {
            if (s.SeekFrame != Time.frameCount) { s.Vp.frame = 0; s.SeekFrame = Time.frameCount; }
            s.Vp.Play(); s.Playing = true; s.Finished = false;
        }

        public void Stop()
        {
            phase = Phase.Off; cur = next = -1; enterAt = -1f; onOut = null; cue = 0f; outPending = false; fade = 0f; veil = 0f; parked = false;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i]; if (s == null) continue;
                if (s.Vp != null) { s.Vp.Stop(); }
                if (s.Rt != null) { s.Rt.Release(); Destroy(s.Rt); }
                slots[i] = null;
            }
            if (canvas != null) Destroy(canvas.gameObject);
            canvas = null; group = null; glyph = null; keyFace = null;
        }

        // ------------------------------------------------------------------------------------------------ each frame
        void SetKeyAlpha(float a)
        {
            a = Mathf.SmoothStep(0f, 1f, a);
            keyFace.color = Ink.A(Color.white, a);
            glyph.color = Ink.A(Ink.Vellum, a);
        }

        void Update()
        {
            if (phase == Phase.Off) return;
            bool paused = WorldPauseClock.Paused;
            foreach (var s in slots)
            {
                if (s == null || s.Vp == null) continue;
                if (paused && s.Vp.isPlaying) { s.Vp.Pause(); s.WorldPaused = true; }
                else if (!paused && s.WorldPaused) { s.WorldPaused = false; s.Vp.Play(); }
            }
            if (paused) return;
            float dt = Time.unscaledDeltaTime;
            if (phase == Phase.Armed) armedFor += dt;               // the walk in (~3.4 s) and the wait for the first film

            switch (phase)
            {
                case Phase.Armed:
                    if (parked)
                    {   // let go only once every player has done preparing (or failed), and a moment after
                        parkedFor += dt;
                        bool settled = true;
                        foreach (var sl in slots) if (sl != null && !sl.Prepared && !sl.Failed && !string.IsNullOrEmpty(sl.Vp != null ? sl.Vp.url : null)) settled = false;
                        if (settled && parkedFor > 2f) { Stop(); Debug.Log("[Ochrebound] home film: put away (the visit turned back)"); }
                        break;
                    }
                    if (enterAt < 0f) break;
                    var f = slots[0];
                    if (f.Failed || armedFor > PrepareTimeout + 3.4f)
                    {   // never waited on: the street stays, the sill's S works as before
                        Debug.LogWarning($"[Ochrebound] home film: the room's first film did not come ({(f.Failed ? "failed" : "not ready")}); the street stays");
                        Stop(); return;
                    }
                    if (f.Prepared && !f.Playing)
                    {
                        PlayFromTop(f); cur = 0; next = 1; phase = Phase.Rest; lastRest = f.Clip; RestShown = 1;
                        int n = PickRest(f.Clip, lastRest);
                        Load(1, n, rest[n]);
                        Debug.Log($"[Ochrebound] home film: the room ({rest[f.Clip]})");
                    }
                    break;
                case Phase.Rest:
                {
                    var c = slots[cur];
                    // the next film is taken on when this one ends (held on its last frame until the next is ready)
                    if ((c.Finished || c.Failed) && next >= 0)
                    {
                        var nx = slots[next];
                        if (nx.Failed)
                        {   // that one would not play: ask for another in its place
                            int n = PickRest(c.Clip, nx.Clip); Load(next, n, rest[n]);
                        }
                        else if (nx.Prepared && !nx.Playing)
                        {
                            PlayFromTop(nx); int was = cur; cur = next; next = was; lastRest = nx.Clip; RestShown++;
                            Debug.Log($"[Ochrebound] home film: on to {rest[nx.Clip]}");
                        }
                    }
                    // once the shown film has faded out, its player readies the one after
                    if (next >= 0 && slots[next].Playing && slots[next].A <= 0.001f && cur >= 0)
                    {
                        slots[next].Vp.Stop(); slots[next].Playing = false;
                        int n = PickRest(slots[cur].Clip, lastRest); Load(next, n, rest[n]);
                    }
                    break;
                }
                case Phase.Leaving:
                {
                    var o = slots[2];
                    if (outPending)
                    {
                        var c = slots[cur]; outPendingFor += dt;
                        if (c.Finished || c.Failed || outPendingFor > 1.5f) { outPending = false; PlayFromTop(o); }
                        break;
                    }
                    double len = o.Vp.length;
                    bool nearEnd = o.Finished || o.Failed || (len > 0.5 && o.Vp.time >= len - FadeOut);
                    if (!o.Playing || nearEnd) OutNow();
                    break;
                }
            }

            // what shows: the playing film comes up over the one before, which stays whole under it until it is fully up
            // (so the street never shows between two films); the room fades up over the street, and out again
            int showing = phase == Phase.Leaving && !outPending ? 2 : cur;
            bool incomingUp = showing >= 0 && slots[showing] != null && slots[showing].A >= 0.999f;
            bool any = false;
            for (int i = 0; i < slots.Length; i++)
            {
                var s = slots[i]; if (s == null) continue;
                // shown once its own second frame is out (a player used before still holds its last film's frame)
                bool on = i == showing && s.Playing && s.Vp.frame >= 1;
                float target = i == showing ? (on ? 1f : s.A) : (incomingUp ? 0f : s.A);
                s.A = Mathf.MoveTowards(s.A, target, dt / (i == showing ? Cross : 0.05f));
                s.Img.color = new Color(1f, 1f, 1f, s.A);
                if (i == showing) s.Img.transform.SetSiblingIndex(slots.Length - 1);
                any |= s.A > 0f;
            }

            bool up = (phase == Phase.Rest || (phase == Phase.Leaving && !outCalled)) && any;   // nothing to show yet: the street
            fade = Mathf.MoveTowards(fade, up ? 1f : 0f, dt / (up ? FadeIn : FadeOut));
            if (group != null) group.alpha = Mathf.SmoothStep(0f, 1f, fade) * (1f - veil);
            if (glyph != null)
            {

                float ga = phase == Phase.Rest || (phase == Phase.Leaving && !outCalled) ? cue : 0f;   // (a second S skips the way out)
                SetKeyAlpha(ga);
            }
            if (phase == Phase.Leaving && outCalled && fade <= 0f) Stop();
        }
    }
}
