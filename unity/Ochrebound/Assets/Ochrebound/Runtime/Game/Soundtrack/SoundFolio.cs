using System;
using System.Collections.Generic;
using Ochrebound.Core.Soundtrack;
using Ochrebound.Game.Audio;
using Ochrebound.Game.Audio;
using Ochrebound.Game.Menu;
using Ochrebound.Game.Performance;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Ochrebound.Game.Soundtrack
{
    /// <summary>
    /// THE SOUND FOLIO (10 Dec 2026): the soundtrack, as a room. On the left the jacket in hand, alive; in the middle the
    /// machine that plays its piece, one for each and never a disc; beside it the liner notes; below, the whole piece as a
    /// line of ink to scrub along, the transport, and the shelf: the bound folio (OCHRE-00) and all seven pieces.
    ///
    ///   Space, or the pad's South    play and pause            F, or North      the jacket, full size
    ///   Left and Right, Q and E, LB and RB   the piece before and after
    ///   A and D, LT and RT           ten seconds back and on   Up and Down      volume, M mute
    ///   R, or West                   what comes after: this piece again, the next, or nothing
    ///   Esc, or East                 back, and the music that was playing goes on from where it was
    ///
    /// It reads its own keys, and only while it is open; every other page and the street stay quiet behind it
    /// (MenuRoot.Blocking). Its pictures and its recordings are let go when it shuts.
    /// </summary>
    public sealed class SoundFolio : IDisposable
    {
        public const float Level = 0.7f;                       // the score's own level everywhere in the game
        const float CoverSmall = 132f, JacketSize = 560f, PosterSize = 1000f;
        const string VolumeKey = "ochre.folio.volume", MuteKey = "ochre.folio.mute", ModeKey = "ochre.folio.mode";

        public readonly CanvasGroup Group;
        public Action Closed;
        public FolioTransport Transport { get; }
        public SoundFolioStage Stage { get; }
        public LivingJacket Jacket { get; }
        public bool IsOpen { get; private set; }
        bool ownsSession;
        public bool PosterUp { get; private set; }
        RectTransform posterBack; Backdrop posterBackHit;
        public float Volume { get; private set; } = 1f;
        public bool Muted { get; private set; }
        public float Alpha => Group.alpha;
        /// <summary>QA and tests: what is sounding (null when nothing is), and how many pictures are held.</summary>
        public AudioSource Sounding => src;
        public SoundFolioArt Art => art;

        readonly MonoBehaviour host;
        readonly MenuStyle style;
        readonly RectTransform canvas, content, jacketRt, stageRt, shelfRt;
        readonly CanvasGroup rest;                             // everything but the jacket, put away for the poster
        readonly SoundFolioArt art;
        readonly RawImage wallA, wallB; bool wallFront; float wallTurn = 1f; SoundtrackTrack wallOf;
        readonly TextMeshProUGUI catalog, title, role, place, key, epigraph, playedBy, credit, now, whole, posterHint;
        readonly InkWave wave; readonly RectTransform waveNib, volumeFill, volumeKnob;
        readonly RawImage noteRule;

        sealed class Word { public TextMeshProUGUI T; public RawImage Rule, Mark; public float Lit; public bool Over; public Action Do; }
        readonly List<Word> words = new List<Word>();
        readonly Word playWord, modeWord, muteWord;

        sealed class Cover { public RectTransform Rt; public RawImage Img, Rule; public TextMeshProUGUI N; public float Lit; public bool Over; public SoundtrackTrack Track; public Texture2D Tex; }
        readonly List<Cover> shelf = new List<Cover>();

        static readonly Color Cream = new Color32(0xF4, 0xEC, 0xDD, 0xFF), Brass = new Color32(0xE2, 0xB4, 0x62, 0xFF), Dark = new Color32(0x0E, 0x09, 0x07, 0xFF);

        // the recording
        AudioSource src, old;
        float oldFade; int cue = -1; bool waiting, dragging, resumeDrag; float lastTime, sinceStart;
        readonly HashSet<AudioClip> borrowed = new HashSet<AudioClip>();
        readonly ScoreRecordings recordings; string asked;      // the piece asked for (its recording may still be on its way)
        SoundtrackEnvelope envelope; string envelopeId;
        float clock, fade, poster, seekTold = -99f;
        bool padL, padR, padNavX;

        TMP_FontAsset Serif => style != null ? style.Serif : null;
        TMP_FontAsset Italic => style != null ? style.SerifItalic : null;

        public SoundFolio(RectTransform canvasRt, MenuStyle style, MonoBehaviour host)
        {
            this.host = host; this.style = style; canvas = canvasRt; art = new SoundFolioArt(host); recordings = new ScoreRecordings(host);
            Transport = new FolioTransport(SoundtrackCatalog.Shelf.Count, i => SoundtrackCatalog.Shelf[i].Length);
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f)); Muted = PlayerPrefs.GetInt(MuteKey, 0) == 1; Transport.Repeat = (FolioTransport.Mode)Mathf.Clamp(PlayerPrefs.GetInt(ModeKey, (int)FolioTransport.Mode.LoopArchive), 0, 2);

            var root = MenuUi.Stretch(MenuUi.Rect("Sound Folio", canvasRt)); Group = MenuUi.Group(root);
            MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Dark", Texture2D.whiteTexture, Dark).transform);
            wallA = Wall(root, "Wall A"); wallB = Wall(root, "Wall B");
            MenuUi.Stretch((RectTransform)MenuUi.Raw(root, "Dim", Texture2D.whiteTexture, Ink.A(Dark, 0.58f)).transform);
            var fall = (RectTransform)MenuUi.Raw(root, "Lamp", Ink.Radial(), new Color(1f, 0.78f, 0.46f, 0.07f)).transform; fall.anchorMin = new Vector2(-0.2f, -0.2f); fall.anchorMax = new Vector2(1.2f, 1.3f); fall.offsetMin = fall.offsetMax = Vector2.zero;

            content = MenuUi.Rect("Content", root); content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f); content.sizeDelta = new Vector2(1920f, 1080f);
            var restRt = MenuUi.Stretch(MenuUi.Rect("Room", content)); rest = restRt.gameObject.AddComponent<CanvasGroup>();

            // the head
            var head = Say(restRt, "Head", Serif, TypeRole.Heading, Cream, 100f, 44f, 900f, 52f); head.text = "The Sound Folio".ToUpperInvariant(); head.characterSpacing = 12f;
            var sub = Say(restRt, "Sub", Italic, TypeRole.Body, Ink.A(Cream, 0.72f), 102f, 98f, 900f, 34f); sub.text = "Ochrebound · Original Score and Pressing Archive";
            AddWord(restRt, "Back", 1820f, 56f, TextAlignmentOptions.TopRight, () => Closed?.Invoke());

            // the liner notes
            catalog = Say(restRt, "Catalogue", Serif, TypeRole.Body, Brass, 1460f, 150f, 370f, 34f); catalog.characterSpacing = 12f;
            title = Say(restRt, "Title", Serif, TypeRole.Heading, Cream, 1460f, 186f, 370f, 100f, true); title.lineSpacing = -14f;
            role = Say(restRt, "Role", Italic, TypeRole.Body, Ink.A(Cream, 0.72f), 1460f, 290f, 370f, 34f);
            noteRule = MenuUi.Raw(restRt, "Rule", Ink.Hairline(), Ink.A(Brass, 0.75f)); Top((RectTransform)noteRule.transform, 1458f, 338f, 118f, 7f);
            place = Say(restRt, "Place", Italic, TypeRole.Body, Ink.A(Cream, 0.95f), 1460f, 362f, 370f, 70f, true);
            key = Say(restRt, "Key", Serif, TypeRole.Body, Ink.A(Cream, 0.95f), 1460f, 434f, 370f, 34f);
            epigraph = Say(restRt, "Epigraph", Italic, TypeRole.Body, Ink.A(Cream, 0.72f), 1460f, 486f, 370f, 170f, true); epigraph.lineSpacing = 4f;
            playedBy = Say(restRt, "Played by", Italic, TypeRole.Body, Ink.A(Brass, 0.95f), 1460f, 676f, 370f, 30f);
            credit = Say(restRt, "Credit", Italic, TypeRole.Body, Ink.A(Cream, 0.72f), 1460f, 646f, 370f, 30f);

            // the stage
            stageRt = MenuUi.Rect("Stage", restRt); Top(stageRt, 715f, 150f, FolioMachine.W, FolioMachine.H);
            var bed = (RectTransform)MenuUi.Raw(stageRt, "Bed", Ink.Radial(), new Color(0f, 0f, 0f, 0.50f)).transform; bed.anchorMin = new Vector2(-0.22f, -0.24f); bed.anchorMax = new Vector2(1.22f, 1.24f); bed.offsetMin = bed.offsetMax = Vector2.zero;
            Stage = new SoundFolioStage(stageRt, art);

            // the piece, as a line of ink
            var bar = MenuUi.Rect("Wave", restRt); Top(bar, 200f, 738f, 1520f, 62f);
            var ink = MenuUi.Stretch(MenuUi.Rect("Ink", bar)); ink.gameObject.AddComponent<CanvasRenderer>(); wave = ink.gameObject.AddComponent<InkWave>(); wave.raycastTarget = false; wave.color = Ink.A(Cream, 0.30f);
            var nib = MenuUi.Raw(bar, "Nib", Texture2D.whiteTexture, Brass); waveNib = (RectTransform)nib.transform; waveNib.anchorMin = waveNib.anchorMax = new Vector2(0f, 0.5f); waveNib.sizeDelta = new Vector2(3f, 76f);
            var hit = bar.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.canvasRenderer.cullTransparentMesh = true;
            var slide = bar.gameObject.AddComponent<Slide>(); slide.Held = Drag; slide.Moved = f => SeekTo(f * Transport.Length);
            now = Say(restRt, "Now", Serif, TypeRole.Body, Ink.A(Cream, 0.95f), 80f, 752f, 100f, 34f); now.alignment = TextAlignmentOptions.TopRight;
            whole = Say(restRt, "Whole", Serif, TypeRole.Body, Ink.A(Cream, 0.72f), 1740f, 752f, 100f, 34f);

            // the transport
            const float wy = 826f;
            modeWord = AddWord(restRt, "Mode", 200f, wy, TextAlignmentOptions.TopLeft, () => { Transport.CycleMode(); Keep(); });
            AddWord(restRt, "Previous", 760f, wy, TextAlignmentOptions.Top, () => Step(-1), PressCut.Previous);
            playWord = AddWord(restRt, "Play", 960f, wy, TextAlignmentOptions.Top, Toggle, PressCut.Play);
            AddWord(restRt, "Next", 1130f, wy, TextAlignmentOptions.Top, () => Step(1), PressCut.Next);
            AddWord(restRt, "Poster", 1330f, wy, TextAlignmentOptions.Top, () => Poster(!PosterUp));
            muteWord = AddWord(restRt, "Mute", 1720f, wy, TextAlignmentOptions.TopRight, () => { Muted = !Muted; Keep(); }, PressCut.Mute);
            var vol = MenuUi.Rect("Volume", restRt); Top(vol, 1430f, wy - 2f, 170f, 36f);
            var vh = vol.gameObject.AddComponent<Image>(); vh.color = Color.clear; vh.canvasRenderer.cullTransparentMesh = true;
            var vs = vol.gameObject.AddComponent<Slide>(); vs.Moved = f => { Volume = f; Muted = false; Keep(); };
            var line = (RectTransform)MenuUi.Raw(vol, "Line", Texture2D.whiteTexture, Ink.A(Cream, 0.30f)).transform; line.anchorMin = new Vector2(0f, 0.5f); line.anchorMax = new Vector2(1f, 0.5f); line.sizeDelta = new Vector2(0f, 2f);
            volumeFill = (RectTransform)MenuUi.Raw(vol, "Fill", Texture2D.whiteTexture, Brass).transform; volumeFill.anchorMin = volumeFill.anchorMax = new Vector2(0f, 0.5f); volumeFill.pivot = new Vector2(0f, 0.5f);
            volumeKnob = (RectTransform)MenuUi.Raw(vol, "Knob", Texture2D.whiteTexture, Brass).transform; volumeKnob.anchorMin = volumeKnob.anchorMax = new Vector2(0f, 0.5f); volumeKnob.sizeDelta = new Vector2(4f, 20f);

            // the shelf
            int n = SoundtrackCatalog.Shelf.Count; float gap = 30f, wide = n * CoverSmall + (n - 1) * gap; shelfRt = MenuUi.Rect("Shelf", restRt); Top(shelfRt, 960f - wide * 0.5f, 880f, wide, 180f);
            for (int i = 0; i < n; i++) shelf.Add(AddCover(i, i * (CoverSmall + gap)));

            // full size, the jacket stands alone: a press begun and ended anywhere outside it puts it back (11 Dec 2026: only F,
            // the pad's North or a second click on the jacket itself did), and nothing behind it can be clicked meanwhile
            posterBack = MenuUi.Stretch(MenuUi.Rect("Poster backdrop", content));
            posterBackHit = MenuUi.Backdrop(posterBack, () => Poster(false), () => PosterUp);
            posterBack.gameObject.SetActive(false);
            // the jacket, over everything, so it can come forward
            jacketRt = MenuUi.Rect("Jacket", content); Top(jacketRt, 100f, 150f, JacketSize, JacketSize);
            var shade = (RectTransform)MenuUi.Raw(jacketRt, "Shade", Ink.Radial(), new Color(0f, 0f, 0f, 0.75f)).transform; shade.anchorMin = new Vector2(-0.14f, -0.16f); shade.anchorMax = new Vector2(1.14f, 1.10f); shade.offsetMin = shade.offsetMax = Vector2.zero;
            var face = MenuUi.Stretch(MenuUi.Rect("Face", jacketRt)); Jacket = new LivingJacket(face, art);
#if UNITY_WEBGL && !UNITY_EDITOR
            // Link just the three overlay programs under the initial drawing.
            // No covers or recordings are requested until Sound Folio opens.
            var programs = new ShaderVariantCollection();
            void Prime(Shader shader)
            {
                if (shader != null && shader.isSupported)
                    programs.Add(new ShaderVariantCollection.ShaderVariant(shader, UnityEngine.Rendering.PassType.Normal));
            }
            Prime(Graphic.defaultGraphicMaterial.shader);
            Prime(title.fontSharedMaterial?.shader);
            Prime(Shader.Find("Ochrebound/UI/LivingJacket"));
            programs.WarmUp();
            UnityEngine.Object.Destroy(programs);
#endif
            MenuUi.HitArea(face, null, () => Poster(!PosterUp));
            posterHint = Say(content, "Poster hint", Serif, TypeRole.Body, Ink.A(Cream, 0f), 1580f, 1012f, 300f, 34f); posterHint.alignment = TextAlignmentOptions.TopRight; posterHint.text = "F · Back"; posterHint.characterSpacing = 8f;
        }

        // ---------------------------------------------------------------- building

        static void Top(RectTransform rt, float x, float y, float w, float h) { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h); }

        TextMeshProUGUI Say(RectTransform parent, string name, TMP_FontAsset font, TypeRole size, Color c, float x, float y, float w, float h, bool wrap = false)
        {
            var t = MenuUi.Text(parent, name, font, size, c); Top(t.rectTransform, x, y, w, h);
            if (wrap) t.textWrappingMode = TextWrappingModes.Normal;
            return t;
        }

        static RawImage Wall(RectTransform root, string name)
        {
            var r = MenuUi.Raw(root, name, null, new Color(1f, 1f, 1f, 0f)); var rt = (RectTransform)r.transform; MenuUi.Stretch(rt);
            var f = r.gameObject.AddComponent<AspectRatioFitter>(); f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; f.aspectRatio = 1f;
            return r;
        }

        Word AddWord(RectTransform parent, string label, float x, float y, TextAlignmentOptions align, Action act, PressCut glyph = PressCut.None)
        {
            // Keep the entire UNMUTE cut inside the existing hit, clear of the slider ending at 1600.
            bool volume = glyph == PressCut.Mute;
            var w = new Word { Do = act };
            w.T = MenuUi.Text(parent, label, Serif, volume ? TypeRole.Label : TypeRole.Body, Ink.A(Cream, 0.72f), align);
            w.T.characterSpacing = volume ? 2f : 10f;
            w.T.text = label.ToUpperInvariant();
            float wide = 250f, px = align == TextAlignmentOptions.TopRight ? x - wide : align == TextAlignmentOptions.Top ? x - wide * 0.5f : x;
            Top(w.T.rectTransform, volume ? px + 9f : px, volume ? y + 2f : y, wide, 36f);
            w.Mark = PressCuts.Beside(w.T, glyph);
            w.Rule = MenuUi.Raw(parent, label + " rule", Ink.Hairline(), Ink.A(Brass, 0f));
            var hitRt = MenuUi.Rect(label + " hit", parent); Top(hitRt, align == TextAlignmentOptions.Top ? x - 90f : align == TextAlignmentOptions.TopRight ? x - 130f : x - 10f, y - 6f, align == TextAlignmentOptions.Top ? 180f : align == TextAlignmentOptions.TopRight ? 140f : 270f, 46f);
            var hit = MenuUi.HitArea(hitRt, () => w.Over = true, () => w.Do?.Invoke()); hit.gameObject.AddComponent<Leave>().Out = () => w.Over = false;
            words.Add(w); return w;
        }

        Cover AddCover(int i, float x)
        {
            var t = SoundtrackCatalog.Shelf[i]; var c = new Cover { Track = t, Rt = MenuUi.Rect(t.Catalog, shelfRt) }; Top(c.Rt, x, 34f, CoverSmall, CoverSmall);
            c.N = MenuUi.Text(shelfRt, t.Catalog + " number", Serif, TypeRole.Body, Ink.A(Cream, 0.72f)); Top(c.N.rectTransform, x, 0f, CoverSmall, 30f); c.N.text = t.Number; c.N.characterSpacing = 8f;
            c.Img = MenuUi.Raw(c.Rt, "Cover", null, new Color(1f, 1f, 1f, 0f)); MenuUi.Stretch((RectTransform)c.Img.transform);
            c.Rule = MenuUi.Raw(c.Rt, "Chosen", Texture2D.whiteTexture, Ink.A(Brass, 0f)); var rr = (RectTransform)c.Rule.transform; rr.anchorMin = new Vector2(0f, 0f); rr.anchorMax = new Vector2(1f, 0f); rr.pivot = new Vector2(0.5f, 1f); rr.anchoredPosition = new Vector2(0f, -8f); rr.sizeDelta = new Vector2(0f, 3f);
            var hit = MenuUi.HitArea(c.Rt, () => c.Over = true, () => { if (Transport.Chosen == i) { if (!Transport.Playing) Toggle(); } else { Choose(i); if (!Transport.Playing) Transport.Play(); } });
            hit.gameObject.AddComponent<Leave>().Out = () => c.Over = false;
            return c;
        }

        // ---------------------------------------------------------------- opening and shutting

        public void Show(bool on)
        {
            if (on == IsOpen) return;
            IsOpen = on; MenuUi.Show(Group, on);
            if (on)
            {
                ownsSession = true;
                Fit();
                foreach (var c in shelf) { c.Tex = Resources.Load<Texture2D>(c.Track.CoverPath); if (c.Tex == null) Debug.LogWarning("[Ochrebound] sound folio: no jacket for " + c.Track.Catalog); c.Img.texture = c.Tex; c.Img.color = new Color(0.6f, 0.6f, 0.6f, c.Tex != null ? 1f : 0f); }
                if (StreetMusic.Instance != null) StreetMusic.Instance.FolioHold(true);
                cue = -1; Poster(false); poster = 0f; fade = 0f; dragging = false;
                Bind(); Transport.Play();
                Debug.Log("[Ochrebound] sound folio: open");
            }
            else
            {
                Transport.Pause(); Poster(false);
                if (StreetMusic.Instance != null) StreetMusic.Instance.FolioHold(false);
                Debug.Log("[Ochrebound] sound folio: shut");
            }
        }

        /// <summary>Fully shut: the recordings and the pictures go back where they came from.</summary>
        void Release()
        {
            ownsSession = false;
            Transport.Stop(); cue = -1; waiting = false; asked = null;
            foreach (var s in new[] { src, old }) if (s != null) { s.Stop(); UnityEngine.Object.Destroy(s.gameObject); }
            src = old = null;
            foreach (var c in borrowed) if (c != null) c.UnloadAudioData();
            borrowed.Clear(); recordings.LetGo(); envelope = null; envelopeId = null; wallOf = null;
            Stage.Clear(); Jacket.LetGo(); art.LetGo();
            wallA.texture = wallB.texture = null; wallA.color = wallB.color = new Color(1f, 1f, 1f, 0f);
            foreach (var c in shelf) { c.Img.texture = null; c.Img.color = new Color(1f, 1f, 1f, 0f); if (c.Tex != null) Resources.UnloadAsset(c.Tex); c.Tex = null; }
        }

        public void Dispose() { Release(); Jacket.Dispose(); }

        void Keep()
        {
            PlayerPrefs.SetFloat(VolumeKey, Volume); PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0); PlayerPrefs.SetInt(ModeKey, (int)Transport.Repeat);
        }

        void Fit()
        {
            var s = canvas.rect.size; float k = Mathf.Min(s.x / 1920f, s.y / 1080f); if (k > 0f) content.localScale = new Vector3(k, k, 1f);
        }

        // ---------------------------------------------------------------- choosing

        public void Choose(int i) { Transport.Choose(i); Bind(); }
        public void Step(int d) { Transport.Step(d); Bind(); }
        public void Toggle() => Transport.Toggle();
        public void Poster(bool on) { PosterUp = on; if (posterBack != null && posterBack.gameObject.activeSelf != on) posterBack.gameObject.SetActive(on); }
        /// <summary>The full-size jacket's backdrop (the tests press it).</summary>
        public Backdrop PosterBackdrop => posterBackHit;

        public void SeekTo(float seconds)
        {
            float moved = Transport.Seek(seconds);
            if (Mathf.Abs(moved) < 0.01f) return;
            Stage.Scrub(moved); seekTold = clock;
            if (src != null && src.clip != null && src.clip.loadState == AudioDataLoadState.Loaded) { src.time = Mathf.Clamp(Transport.Position, 0f, Mathf.Max(0f, src.clip.length - 0.05f)); lastTime = src.time; }
        }

        void Drag(bool on)
        {
            if (on == dragging) return;
            dragging = on;
            if (on) { resumeDrag = Transport.Playing; } else if (resumeDrag) Transport.Play();
        }

        /// <summary>The jacket in hand: its notes, its picture, its machine.</summary>
        void Bind()
        {
            var t = SoundtrackCatalog.Shelf[Transport.Chosen];
            catalog.text = t.Catalog; title.text = t.Title; role.text = t.Role; place.text = t.Place + "\n" + t.Hour;
            epigraph.text = t.Epigraph; playedBy.text = t.Mechanism.Name; credit.text = t.Credit ?? "Sound production by Ibrahim Sultan";
            // The jacket already has a printed cover. Request the mechanism
            // first so its center can appear while the larger layers develop.
            Stage.Set(t);
            Tex(t, out var tex); Jacket.Show(t, tex);
            if (wallOf != t)
            {
                wallOf = t;
                art.Ask("jackets/" + t.Catalog.ToLowerInvariant().Replace('-', '_') + "_wall.jpg", x =>
                {
                    if (wallOf != t) return;
                    wallFront = !wallFront; var front = wallFront ? wallB : wallA; front.texture = x; front.transform.SetSiblingIndex(2); wallTurn = 0f;      // over the other wall, under the dimming
                });
            }
            SayPiece(); Flow();
        }

        /// <summary>The liner notes, set down the column one under another, whatever their lengths.</summary>
        void Flow()
        {
            float y = 150f;
            float Set(TextMeshProUGUI t, float gap) { float h = Mathf.Max(30f, t.GetPreferredValues(t.text, 370f, 0f).y); Top(t.rectTransform, 1460f, y, 370f, h); return y += h + gap; }
            Set(catalog, 6f); Set(title, 4f); Set(role, 18f);
            Top((RectTransform)noteRule.transform, 1458f, y, 118f, 7f); y += 26f;
            Set(place, 14f); Set(key, 18f); Set(epigraph, 18f);
            float foot = 710f - 30f; Top(playedBy.rectTransform, 1460f, foot, 370f, 30f); Top(credit.rectTransform, 1460f, foot - 30f, 370f, 30f);
        }

        void Tex(SoundtrackTrack t, out Texture2D tex) { tex = null; foreach (var c in shelf) if (c.Track == t) tex = c.Tex; }

        /// <summary>What depends on the piece sounding, not the jacket (they differ in the bound folio).</summary>
        void SayPiece()
        {
            var j = SoundtrackCatalog.Shelf[Transport.Chosen]; var p = SoundtrackCatalog.Shelf[Transport.Sounding];
            key.text = j.IsMaster ? p.Number + "  " + p.Title : $"{p.Key}  ·  {Mathf.RoundToInt(p.Bpm)} BPM";
            whole.text = FolioTransport.Clock(p.Length);
        }

        // ---------------------------------------------------------------- the recording

        AudioSource NewSource()
        {
            var s = new GameObject("Sound folio").AddComponent<AudioSource>(); s.transform.SetParent(host.transform, false);
            s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f; s.priority = 0; s.ignoreListenerPause = false; return s;
        }

        void CueUp()
        {
            cue = Transport.Cue;
            var t = SoundtrackCatalog.Shelf[Transport.Sounding];
            if (envelopeId != t.Id)
            {
                envelopeId = t.Id; envelope = null; var ta = Resources.Load<TextAsset>(t.EnvelopePath);
                if (ta != null) { envelope = SoundtrackEnvelope.Parse(ta.bytes); Resources.UnloadAsset(ta); }
                if (envelope == null) Debug.LogWarning($"[Ochrebound] sound folio: no envelope for {t.Catalog}; its machine runs on the beat alone");
                var e = envelope; float len = t.Length; wave.Set(f => e != null ? 0.10f + 0.90f * e.At(f * len, SoundtrackEnvelope.All) : 0.35f);
            }
            SayPiece();
            if (asked == t.Id)
            {   // the same piece again: from the top, if it has landed
                if (src != null) { src.Stop(); src.time = 0f; lastTime = 0f; sinceStart = 0f; waiting = true; }
                return;
            }
            if (old != null) { old.Stop(); UnityEngine.Object.Destroy(old.gameObject); }
            old = src; oldFade = 1f; src = null; asked = t.Id; lastTime = 0f; sinceStart = 0f; waiting = true; fade = 0f;
            recordings.Ask(t.Id, clip =>
            {
                if (clip == null || asked != t.Id || src != null) return;
                src = NewSource(); src.clip = clip;
                if (clip.loadState == AudioDataLoadState.Unloaded) { borrowed.Add(clip); clip.LoadAudioData(); }
            });
        }

        void TickSound(float dt, float open)
        {
            if (cue != Transport.Cue || asked == null) { if (Transport.Now != FolioTransport.State.Stopped) CueUp(); else if (src != null && src.isPlaying) src.Pause(); }
            float want = Level * (Muted ? 0f : Volume * Volume) * open * AudioBus.Music;
            if (old != null)
            {
                oldFade = Mathf.MoveTowards(oldFade, 0f, dt / 0.45f); EqualPower.Gains(1f - oldFade, out float g, out _); old.volume = Mathf.Min(old.volume, want * g + 1e-4f);
                if (oldFade <= 0f) { old.Stop(); UnityEngine.Object.Destroy(old.gameObject); old = null; }
            }
            if (src == null || src.clip == null) return;
            var t = SoundtrackCatalog.Shelf[Transport.Sounding]; bool ready = src.clip.loadState == AudioDataLoadState.Loaded;
            src.loop = Transport.Repeat == FolioTransport.Mode.LoopTrack;
            if (Transport.Playing && !dragging)
            {
                if (waiting && ready) { waiting = false; src.time = Mathf.Clamp(Transport.Position, 0f, Mathf.Max(0f, src.clip.length - 0.05f)); src.Play(); sinceStart = 0f; lastTime = src.time; }
                else if (!waiting && !src.isPlaying && !AudioListener.pause && sinceStart < 0f) { src.UnPause(); if (!src.isPlaying) { src.time = Mathf.Clamp(Transport.Position, 0f, Mathf.Max(0f, src.clip.length - 0.05f)); src.Play(); } sinceStart = 0f; }
                fade = Mathf.MoveTowards(fade, 1f, dt / 0.35f);
            }
            else fade = Mathf.MoveTowards(fade, 0f, dt / 0.28f);                          // the pause runs down with the machine
            EqualPower.Gains(fade, out _, out float rise);
            src.volume = Mathf.Clamp01(want * SoundtrackCatalog.PlayGain(t) * rise);
            if (!Transport.Playing || dragging) { if (fade <= 0f && src.isPlaying) { src.Pause(); sinceStart = -1f; } else if (fade <= 0f) sinceStart = -1f; return; }
            if (waiting || !ready || AudioListener.pause) return;
            sinceStart += dt;
            if (src.isPlaying)
            {
                float at = src.time;
                if (src.loop && at + 1f < lastTime) { int before = Transport.Cue; Transport.ReachEnd(); if (Transport.Cue != before) cue = Transport.Cue; }   // round again: the recording loops itself
                lastTime = at; Transport.Follow(at);
            }
            else if (sinceStart > 0.5f) { int was = Transport.Sounding; Transport.ReachEnd(); if (was != Transport.Sounding || !Transport.Playing) Bind(); }
        }

        // ---------------------------------------------------------------- per frame

        public void Tick(float dt, float want)
        {
            // A quick Back may precede the first note and the first turn of
            // the mechanism. Release those pending requests just like a playing record.
            if (Group.alpha <= 0f && want <= 0f) { if (ownsSession && !IsOpen) Release(); return; }
            Group.alpha = Mathf.MoveTowards(Group.alpha, want, dt * (want > 0f ? 2.6f : 3.4f));
            clock += dt; Fit();
            if (IsOpen && want > 0f) Keys(dt);
            TickSound(dt, MenuUi.Ease(Group.alpha));
            bool still = SettingsService.Current.ReducedMotion, eco = PerformanceGovernor.ActiveTier == Ochrebound.Core.Performance.QualityTier.Eco;
            var piece = SoundtrackCatalog.Shelf[Transport.Sounding]; float at = Transport.Position;
            bool sounding = Transport.Playing && src != null && src.isPlaying;
            Stage.Tick(dt, clock, piece, at, sounding, envelope, src, still);

            // the jacket, and the visitor's eye on it
            poster = Mathf.MoveTowards(poster, PosterUp ? 1f : 0f, dt / 0.5f); float p = MenuUi.Ease(poster), size = Mathf.Lerp(JacketSize, PosterSize, p);
            Top(jacketRt, Mathf.Lerp(100f, 960f - PosterSize * 0.5f, p), Mathf.Lerp(150f, 540f - PosterSize * 0.5f, p), size, size);
            rest.alpha = 1f - p; rest.blocksRaycasts = rest.interactable = poster <= 0f; posterHint.color = Ink.A(Cream, 0.72f * p);
            var lean = Vector2.zero; var m = Mouse.current; var g = Gamepad.current;
            if (m != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(jacketRt, m.position.ReadValue(), null, out var lp)) lean = Vector2.ClampMagnitude(lp / size * 1.6f - new Vector2(0.8f, -0.8f), 1f);
            if (g != null && g.rightStick.ReadValue().sqrMagnitude > 0.05f) lean = g.rightStick.ReadValue();
            float L(int c) => envelope != null && sounding ? envelope.At(at, c) : 0f;
            Jacket.Tick(dt, clock, lean, L(SoundtrackEnvelope.Low), L(SoundtrackEnvelope.Mid), L(SoundtrackEnvelope.High), L(SoundtrackEnvelope.All), still || eco, Mathf.Lerp(0.8f, 1.15f, p));

            // the wall: the jacket's own colours, far out of focus
            wallTurn = Mathf.MoveTowards(wallTurn, 1f, dt / 1.1f); var (on, off) = wallFront ? (wallB, wallA) : (wallA, wallB); float we = MenuUi.Ease(wallTurn);
            on.color = new Color(1f, 1f, 1f, on.texture != null ? we : 0f); off.color = new Color(1f, 1f, 1f, off.texture != null && wallTurn < 1f ? 1f : 0f);
            float drift = still ? 0f : 0.03f * Mathf.Sin(clock * 0.07f); on.uvRect = off.uvRect = new Rect(0.06f + drift, 0.10f, 0.88f, 0.88f);

            // the line of ink
            float fr = Transport.Fraction; wave.Show(fr); waveNib.anchoredPosition = new Vector2(1520f * fr, 0f); now.text = Clocked(at);
            volumeFill.sizeDelta = new Vector2(170f * (Muted ? 0f : Volume), 2f); volumeKnob.anchoredPosition = new Vector2(170f * (Muted ? 0f : Volume), 0f);
            if (Transport.Playing) ActionLabel(playWord, "PAUSE", PressCut.Pause);
            else ActionLabel(playWord, "PLAY", PressCut.Play);
            if (Muted) ActionLabel(muteWord, "UNMUTE", PressCut.Unmute);
            else ActionLabel(muteWord, "MUTE", PressCut.Mute);
            Put(modeWord.T, ModeWords[(int)Transport.Repeat]);
            for (int i = 0; i < words.Count; i++)
            {
                var w = words[i]; w.Lit = Mathf.MoveTowards(w.Lit, w.Over && UiInput.Hover.Accepts && rest.interactable ? 1f : 0f, dt * 6f); w.T.color = Color.Lerp(Ink.A(Cream, 0.72f), Cream, w.Lit); w.Rule.color = Ink.A(Brass, 0.9f * w.Lit);
                if (w.Mark != null) w.Mark.color = w.T.color;
                if (w.Lit > 0f) { var tr = w.T.rectTransform; float pw = w.T.preferredWidth + w.T.margin.x, x = w.T.alignment == TextAlignmentOptions.TopRight ? tr.anchoredPosition.x + tr.sizeDelta.x - pw : w.T.alignment == TextAlignmentOptions.Top ? tr.anchoredPosition.x + (tr.sizeDelta.x - pw) * 0.5f : tr.anchoredPosition.x; var rr = (RectTransform)w.Rule.transform; rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(0f, 1f); rr.anchoredPosition = new Vector2(x - 2f, tr.anchoredPosition.y - 34f); rr.sizeDelta = new Vector2(pw * MenuUi.Ease(w.Lit), 8f); }
            }
            for (int i = 0; i < shelf.Count; i++)
            {
                var c = shelf[i]; bool chosen = i == Transport.Chosen; c.Lit = Mathf.MoveTowards(c.Lit, chosen ? 1f : c.Over && UiInput.Hover.Accepts ? 0.5f : 0f, dt * 5f); float e = MenuUi.Ease(c.Lit), v = Mathf.Lerp(0.55f, 1f, e);
                c.Rt.anchoredPosition = new Vector2(c.Rt.anchoredPosition.x, -34f + 8f * e); if (c.Tex != null) c.Img.color = new Color(v, v, v, 1f); c.Rule.color = Ink.A(Brass, chosen ? e : 0f); c.N.color = Color.Lerp(Ink.A(Cream, 0.72f), Brass, chosen ? e : 0f);
            }
        }

        /// <summary>What comes after, in FolioTransport.Mode's order.</summary>
        static readonly string[] ModeWords = { "This piece again".ToUpperInvariant(), "The whole folio".ToUpperInvariant(), "Once through".ToUpperInvariant() };

        static void ActionLabel(Word word, string label, PressCut glyph)
        {
            if (word.T.text == label) return;
            word.T.text = label;
            if (word.Mark != null) word.Mark.uvRect = PressCuts.Uv(glyph);
        }

        static void Put(TextMeshProUGUI t, string s) { if (!ReferenceEquals(t.text, s) && t.text != s) t.text = s; }

        // the clock's label changes once a second, so it is only made then
        int clockAt = -1; string clockText = "0:00";
        string Clocked(float s) { int k = Mathf.FloorToInt(s); if (k != clockAt) { clockAt = k; clockText = FolioTransport.Clock(k); } return clockText; }

        void Keys(float dt)
        {
            if (Group.alpha < 0.35f) return;                                              // the key that opened it is not also a key in it
            var k = Keyboard.current; var g = Gamepad.current; bool back = false;
            if (k != null && !(k.ctrlKey.isPressed || k.altKey.isPressed))
            {
                if (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) Toggle();
                if (k.leftArrowKey.wasPressedThisFrame || k.qKey.wasPressedThisFrame) Step(-1);
                if (k.rightArrowKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame) Step(1);
                if (k.aKey.wasPressedThisFrame) SeekTo(Transport.Position - 10f);
                if (k.dKey.wasPressedThisFrame) SeekTo(Transport.Position + 10f);
                if (k.homeKey.wasPressedThisFrame) Choose(0);
                if (k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame) Louder(0.1f);
                if (k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame) Louder(-0.1f);
                if (k.mKey.wasPressedThisFrame) { Muted = !Muted; Keep(); }
                if (k.rKey.wasPressedThisFrame) { Transport.CycleMode(); Keep(); }
                if (k.fKey.wasPressedThisFrame) Poster(!PosterUp);
                back = k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
            }
            if (g != null)
            {
                if (g.buttonSouth.wasPressedThisFrame) Toggle();
                if (g.leftShoulder.wasPressedThisFrame || g.dpad.left.wasPressedThisFrame) Step(-1);
                if (g.rightShoulder.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame) Step(1);
                if (g.dpad.up.wasPressedThisFrame) Louder(0.1f);
                if (g.dpad.down.wasPressedThisFrame) Louder(-0.1f);
                if (g.buttonNorth.wasPressedThisFrame) Poster(!PosterUp);
                if (g.buttonWest.wasPressedThisFrame) { Transport.CycleMode(); Keep(); }
                if (g.leftStickButton.wasPressedThisFrame) { Muted = !Muted; Keep(); }
                bool l = g.leftTrigger.ReadValue() > 0.5f, r = g.rightTrigger.ReadValue() > 0.5f;
                if (l && !padL) SeekTo(Transport.Position - 10f); if (r && !padR) SeekTo(Transport.Position + 10f); padL = l; padR = r;
                float x = g.leftStick.ReadValue().x; bool far = Mathf.Abs(x) > 0.6f; if (far && !padNavX) Step(x > 0f ? 1 : -1); padNavX = far;
                back |= g.buttonEast.wasPressedThisFrame;
            }
            // one layer per Back: the full-size jacket first, then the folio (Menu.UiInput: never also the page under it)
            if (back && UiInput.TakeBack()) { if (PosterUp) Poster(false); else Closed?.Invoke(); }
        }

        void Louder(float d) { Volume = Mathf.Clamp01(Mathf.Round((Volume + d) * 10f) / 10f); Muted = false; Keep(); }
    }

    /// <summary>Tells a word the pointer has gone.</summary>
    public sealed class Leave : MonoBehaviour, UnityEngine.EventSystems.IPointerExitHandler
    {
        public Action Out;
        public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => Out?.Invoke();
    }
}
