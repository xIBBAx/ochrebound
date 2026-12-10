using System.Collections.Generic;
using Ochrebound.Core.Soundtrack;
using Ochrebound.Game.Menu;
using UnityEngine;
using UnityEngine.UI;

namespace Ochrebound.Game.Soundtrack
{
    /// <summary>What a machine is told each frame: how its wheel stands, and what the music is doing.</summary>
    public sealed class MachineState
    {
        public float Dt, Clock, Position, Turns, Speed01, Low, Mid, High, All, Attack;
        public float Arm;                                  // the reading arm, degrees lifted off its wheel (0 settled)
        public readonly float[] Tine = new float[SoundtrackEnvelope.Tines];
        public SoundtrackTrack Track;
        public bool Still;                                 // Reduced Motion: the wheels turn, nothing shakes
    }

    /// <summary>
    /// The Sound Folio's stage: the machine that plays the chosen piece. Every piece has its own (SoundtrackMechanismProfile),
    /// none of them a disc. The wheels have weight: they gather speed when the music starts, run down when it stops, and feel a
    /// scrub. What moves on the music reads the piece's baked envelope (SoundtrackEnvelope), so it keeps time on every browser;
    /// in the editor and on the desktop the live spectrum adds its shimmer. Nothing is allocated per frame.
    /// </summary>
    public sealed class SoundFolioStage
    {
        readonly RectTransform root;
        readonly SoundFolioArt art;
        readonly MachineState s = new MachineState();
        FolioMachine machine, leaving;
        SoundtrackTrack track;
        Flywheel wheel; Hinge arm;
        float change = 1f, scrubbed;
        readonly float[] tineNow = new float[SoundtrackEnvelope.Tines];
        readonly float[] spectrum = new float[256];
        float shimmer;

        public FolioMechanism Kind => track != null ? track.Mechanism.Kind : FolioMechanism.BoundTrain;
        /// <summary>QA and tests: the main wheel's turns and speed (turns a second), and the arm's lift (degrees).</summary>
        public float Turns => wheel.Turns;
        public float Speed => wheel.Speed;
        public float ArmLift => arm.At;
        public const float LiftedDegrees = 17f;

        public SoundFolioStage(RectTransform root, SoundFolioArt art) { this.root = root; this.art = art; arm.At = LiftedDegrees; }

        /// <summary>The machine for a jacket (the old one leaves as it comes). The bound folio keeps its own whatever is playing.</summary>
        public void Set(SoundtrackTrack jacket)
        {
            if (track == jacket && machine != null) return;
            leaving?.Dispose(); leaving = machine;
            track = jacket; change = leaving == null ? 1f : 0f;
            machine = FolioMachine.For(jacket.Mechanism.Kind);
            machine.Begin(root, art);
            wheel = new Flywheel(); arm.At = LiftedDegrees; arm.Velocity = 0f;
        }

        /// <summary>The needle was dragged along the piece: the wheel feels it.</summary>
        public void Scrub(float seconds) { if (track != null) wheel.Push(Mathf.Clamp(seconds * 0.05f, -0.8f, 0.8f)); scrubbed = 0.25f; }

        public void Tick(float dt, float clock, SoundtrackTrack sounding, float position, bool playing, SoundtrackEnvelope env, AudioSource live, bool still)
        {
            if (machine == null) return;
            var m = track.Mechanism;
            scrubbed = Mathf.Max(0f, scrubbed - dt);
            wheel.Tick(playing ? m.TurnsPerBar / sounding.BarSeconds : 0f, dt, m.SpinUp, m.CoastDown);
            arm.Tick(playing && scrubbed <= 0f ? 0f : LiftedDegrees, dt, 90f, 13f);

            // the music, as the machine hears it: gone when it stops, and falling rather than snapping there
            float k = playing ? 1f : 0f, fall = dt * 2.2f;
            float Level(int c, float now) { float v = env != null ? env.At(position, c) * k : 0f; return v > now ? v : Mathf.Max(v, now - fall); }
            float beat = env == null && playing ? Mathf.Exp(-FolioMotion.BeatPhase(sounding, position) * 5f) : 0f;   // no table: the beat alone
            s.Low = Mathf.Max(Level(SoundtrackEnvelope.Low, s.Low), beat * 0.7f); s.Mid = Mathf.Max(Level(SoundtrackEnvelope.Mid, s.Mid), beat * 0.4f);
            s.High = Level(SoundtrackEnvelope.High, s.High); s.All = Mathf.Max(Level(SoundtrackEnvelope.All, s.All), beat * 0.5f); s.Attack = Level(SoundtrackEnvelope.Attack, s.Attack);
            Shimmer(live, playing, dt);
            for (int i = 0; i < tineNow.Length; i++)
            {
                float v = env != null ? env.Tine(position, i) * k : beat * (i % 4 == 0 ? 0.6f : 0.15f);
                tineNow[i] = v > tineNow[i] ? v : Mathf.Max(v, tineNow[i] - dt * 3.2f);
                s.Tine[i] = tineNow[i];
            }
            s.High = Mathf.Max(s.High, shimmer);
            s.Dt = dt; s.Clock = clock; s.Position = position; s.Turns = wheel.Turns; s.Track = sounding; s.Still = still; s.Arm = arm.At;
            float full = m.TurnsPerBar / sounding.BarSeconds; s.Speed01 = full > 0f ? Mathf.Clamp(wheel.Speed / full, -2f, 2f) : 0f;

            change = Mathf.MoveTowards(change, 1f, dt / 0.45f);
            machine.Show(MenuUi.Ease(change)); machine.Move(s);
            if (leaving != null)
            {
                leaving.Show(1f - MenuUi.Ease(change)); leaving.Move(s);
                if (change >= 1f) { leaving.Dispose(); leaving = null; }
            }
        }

        /// <summary>The live spectrum's top, where there is one (never on the web, where it answers zeros).</summary>
        void Shimmer(AudioSource live, bool playing, float dt)
        {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            float v = 0f;
            if (playing && live != null && live.isPlaying)
            {
                live.GetSpectrumData(spectrum, 0, FFTWindow.Hanning);
                for (int i = 24; i < 120; i++) v += spectrum[i];
                v = Mathf.Clamp01(v * 14f);
            }
            shimmer = v > shimmer ? v : Mathf.Max(v, shimmer - dt * 4f);
#endif
        }

        public void Clear() { machine?.Dispose(); leaving?.Dispose(); machine = leaving = null; track = null; change = 1f; }
    }

    /// <summary>One machine: parts laid on the stage (700 x 560 canvas units, the middle at 0, 0) and how they move.</summary>
    public abstract class FolioMachine
    {
        public const float W = 700f, H = 560f;
        protected RectTransform Root;
        CanvasGroup group; SoundFolioArt art;
        sealed class Fading { public Graphic G; public float Alpha; public bool Landed; }
        readonly List<Fading> parts = new List<Fading>();
        static readonly Color Shade = new Color(0.03f, 0.02f, 0.015f, 0.46f);

        // furniture several machines share
        RawImage[] tines; RectTransform armRt; Vector2 armHome; float armContact;
        InkTrace trace; RectTransform nib; Vector2 nibHome;

        public static FolioMachine For(FolioMechanism k) => k switch
        {
            FolioMechanism.ProofSealAstrolabe => new AstrolabeMachine(), FolioMechanism.WaterClock => new WaterClockMachine(), FolioMechanism.CurfewEscapement => new CurfewMachine(),
            FolioMechanism.StoneCompass => new CompassMachine(), FolioMechanism.InkRoller => new InkRollerMachine(), FolioMechanism.ThreadWheel => new ThreadWheelMachine(),
            FolioMechanism.Metronome => new MetronomeMachine(), _ => new BoundTrainMachine(),
        };

        public void Begin(RectTransform stage, SoundFolioArt a)
        {
            art = a; Root = MenuUi.Stretch(MenuUi.Rect(GetType().Name, stage)); group = Root.gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
            Build();
        }

        protected abstract void Build();
        public abstract void Move(MachineState s);
        public void Show(float a) { if (group != null) group.alpha = a; Land(); }
        public void Dispose() { if (Root != null) Object.Destroy(Root.gameObject); Root = null; }

        // ---- laying parts ----

        /// <summary>A part, centred at a place. Its picture lands when it has been fetched, and it fades in then.</summary>
        protected RectTransform Part(string file, float x, float y, float w, float h = 0f, bool shadow = true, float alpha = 1f, Vector2? pivot = null)
        {
            var holder = MenuUi.Rect(file, Root); holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0.5f); holder.pivot = pivot ?? new Vector2(0.5f, 0.5f);
            holder.anchoredPosition = new Vector2(x, y); holder.sizeDelta = new Vector2(w, h > 0f ? h : w);
            RawImage under = null;
            if (shadow) { under = MenuUi.Raw(holder, "Shade", null, Color.clear); Fit(under); }
            var img = MenuUi.Raw(holder, "Part", null, Color.clear); Fit(img);
            var f = new Fading { G = img, Alpha = alpha }; parts.Add(f);
            Fading fu = null; if (under != null) { fu = new Fading { G = under, Alpha = Shade.a * alpha }; parts.Add(fu); }
            art.Ask("parts/" + file + ".png", t =>
            {
                if (img == null) return;
                img.texture = t; img.color = new Color(1f, 1f, 1f, 0f); f.Landed = true;
                if (h <= 0f && t.width != t.height) holder.sizeDelta = new Vector2(w, w * t.height / t.width);     // as wide as asked, its own shape
                if (under != null) { under.texture = t; under.color = new Color(Shade.r, Shade.g, Shade.b, 0f); fu.Landed = true; }
            });
            shades.Add(under != null ? (holder, (RectTransform)under.transform) : (holder, null));
            return holder;
        }

        readonly List<(RectTransform part, RectTransform shade)> shades = new List<(RectTransform, RectTransform)>();

        static void Fit(RawImage r) => MenuUi.Stretch((RectTransform)r.transform);

        /// <summary>A plain shape in the room's own inks (a paper, a ray of light).</summary>
        protected RawImage Wash(string name, Texture tex, Color c, float x, float y, float w, float h)
        {
            var r = MenuUi.Raw(Root, name, tex, c); var rt = (RectTransform)r.transform; rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h); return r;
        }

        void Land()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = 0; i < parts.Count; i++)
            {
                var f = parts[i]; if (!f.Landed || f.G == null) continue;
                var c = f.G.color; if (c.a == f.Alpha) continue;
                c.a = Mathf.MoveTowards(c.a, f.Alpha, dt * 3f); f.G.color = c;
            }
            // a shadow falls the same way however its wheel has turned
            for (int i = 0; i < shades.Count; i++)
            {
                var (p, sh) = shades[i]; if (sh == null || p == null) continue;
                Vector3 off = Quaternion.Inverse(p.localRotation) * new Vector3(7f, -10f, 0f);
                sh.offsetMin = sh.offsetMax = off;
            }
        }

        protected static void Spin(RectTransform r, float turns) { if (r != null) r.localRotation = Quaternion.Euler(0f, 0f, -360f * (turns - Mathf.Floor(turns))); }
        protected static void Tilt(RectTransform r, float degrees) { if (r != null) r.localRotation = Quaternion.Euler(0f, 0f, degrees); }

        // ---- the reading arm ----

        /// <summary>The brass reading arm: its pivot, its length, the angle at which its nib touches its wheel.</summary>
        protected void Arm(float x, float y, float length, float contact)
        {
            armRt = Part("arm", x, y, length, 0f, true, 1f, new Vector2(0.08f, 0.62f)); armContact = contact;
        }

        // ---- the comb ----

        // where the comb's sixteen tines stand on its picture, and how far down its bar begins (build_folio_parts.py measures them)
        static readonly float[] TineAt = { 0.0398f, 0.1016f, 0.1633f, 0.2234f, 0.2844f, 0.3453f, 0.4062f, 0.4688f, 0.5297f, 0.5906f, 0.6531f, 0.7133f, 0.7742f, 0.8352f, 0.8977f, 0.9594f };
        const float CombBar = 0.8018f, CombTall = 545f / 640f, TineWide = 0.050f;

        /// <summary>The brass comb: one picture, its bar kept whole and each tine cut free to bend where it joins the bar.</summary>
        protected void Comb(float x, float bottom, float w)
        {
            float h = w * CombTall, barTop = h * (1f - CombBar);
            tines = new RawImage[SoundtrackEnvelope.Tines];
            RawImage Slice(string name, float u, float uw, bool bar)
            {
                var r = MenuUi.Raw(Root, name, null, Color.clear); var rt = (RectTransform)r.transform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(x - w * 0.5f + w * (u + uw * 0.5f), bottom + (bar ? 0f : barTop)); rt.sizeDelta = new Vector2(w * uw, bar ? barTop : h - barTop);
                r.uvRect = bar ? new Rect(u, 0f, uw, 1f - CombBar) : new Rect(u, 1f - CombBar, uw, CombBar);
                var f = new Fading { G = r, Alpha = 1f }; parts.Add(f);
                art.Ask("parts/comb.png", t => { if (r == null) return; r.texture = t; r.color = new Color(1f, 1f, 1f, 0f); f.Landed = true; });
                return r;
            }
            for (int i = 0; i < tines.Length; i++) tines[i] = Slice("Tine " + i, TineAt[i] - TineWide * 0.5f, TineWide, false);
            Slice("Comb bar", 0f, 1f, true);
        }

        // ---- the pen and its strip of paper ----

        protected void Pen(float x, float y, float w, float h)
        {
            var shade = Wash("Strip shade", Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.35f), x + 5f, y - 7f, w, h);
            var paper = Wash("Strip", Ink.Paper(), new Color(0.93f, 0.86f, 0.72f, 1f), x, y, w, h); paper.uvRect = new Rect(0f, 0f, w / 256f, h / 256f);
            var rt = MenuUi.Rect("Ink", Root); rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); rt.anchoredPosition = new Vector2(x - 20f, y); rt.sizeDelta = new Vector2(w - 60f, h * 0.82f);
            rt.gameObject.AddComponent<CanvasRenderer>(); trace = rt.gameObject.AddComponent<InkTrace>(); trace.raycastTarget = false; trace.color = new Color32(0x8A, 0x2B, 0x1B, 0xF0);
            nibHome = new Vector2(x - 20f + (w - 60f) * 0.5f, y);
            nib = Part("arm", nibHome.x + 78f, nibHome.y + 6f, 104f, 0f, true, 1f, new Vector2(0.08f, 0.62f)); nib.localScale = new Vector3(-1f, 1f, 1f);
        }

        /// <summary>The shared furniture, every frame.</summary>
        protected void Furniture(MachineState s)
        {
            if (armRt != null)
            {
                float shake = s.Still ? 0f : Mathf.Sin(s.Clock * 61f) * s.High * 0.55f * Mathf.Clamp01(1f - Mathf.Abs(s.Arm) / 4f);
                Tilt(armRt, armContact + s.Arm + shake);
            }
            if (tines != null)
                for (int i = 0; i < tines.Length; i++)
                {
                    float v = s.Tine[i], bend = FolioMotion.Deflect(v, 0f, 2.6f, 0.10f);
                    float ring = s.Still ? 0f : Mathf.Sin(s.Clock * (38f + i * 3.1f)) * v * 0.7f;
                    Tilt((RectTransform)tines[i].transform, -bend - ring);
                    var c = Color.Lerp(new Color(0.80f, 0.78f, 0.74f), Color.white, v); c.a = tines[i].color.a; tines[i].color = c;
                }
            if (trace != null)
            {
                float swing = Mathf.Sin(s.Position * Mathf.PI * 2f * s.Track.Bpm / 60f), y = Mathf.Clamp(swing * (0.12f + 0.75f * s.All) + (s.Attack - 0.3f) * 0.35f * Mathf.Sign(swing), -1f, 1f) * Mathf.Clamp01(Mathf.Abs(s.Speed01));
                trace.Tick(y, Mathf.Abs(s.Speed01), s.Dt);
                nib.anchoredPosition = nibHome + new Vector2(78f, 10f + trace.Nib);
            }
        }
    }

    /// <summary>OCHRE-01. Two engraved rings turning against each other round the Proof-Seal, a pointer sweeping the degrees.</summary>
    sealed class AstrolabeMachine : FolioMachine
    {
        RectTransform outer, inner, gear, seal, hand;
        protected override void Build()
        {
            gear = Part("gear", -66f, 24f, 310f, 0f, true, 0.9f); outer = Part("ring", -66f, 24f, 470f); inner = Part("ring", -66f, 24f, 330f);
            hand = Part("rod", -66f, 24f, 30f, 250f, true, 1f, new Vector2(0.5f, 0.06f)); seal = Part("seal", -66f, 24f, 152f);
            Arm(-340f, 240f, 250f, -29f); Comb(252f, -272f, 190f);
        }
        public override void Move(MachineState s)
        {
            Spin(outer, s.Turns); Spin(inner, -s.Turns * 2f); Spin(gear, s.Turns * 3f); Spin(hand, s.Turns * 4f);
            float b = 1f + 0.055f * s.Low; seal.localScale = new Vector3(b, b, 1f); Spin(seal, -s.Turns);
            Furniture(s);
        }
    }

    /// <summary>OCHRE-02. The aqueduct's wheel, geared to a copper printing cylinder; an escapement ticks the beat between them,
    /// and ochre dust lifts off the wheel as the strings swell.</summary>
    sealed class WaterClockMachine : FolioMachine
    {
        RectTransform wheel, gear, escape, cylinder; RawImage engraving;
        const int Motes = 16; readonly RawImage[] mote = new RawImage[Motes];
        protected override void Build()
        {
            wheel = Part("waterwheel", -142f, 46f, 398f); gear = Part("gear", 118f, 70f, 214f); escape = Part("escape", 248f, 176f, 150f);
            cylinder = Part("cylinder", 176f, -96f, 320f);
            engraving = Wash("Engraving", Lines(), new Color(0.12f, 0.05f, 0.02f, 0.34f), 176f, -96f, 214f, 62f);
            Arm(-34f, -6f, 260f, -16f);
            Pen(-20f, -226f, 600f, 74f);
            for (int i = 0; i < Motes; i++) mote[i] = Wash("Ochre", Ink.Radial(), Color.clear, 0f, 0f, 7f, 7f);
        }
        public override void Move(MachineState s)
        {
            Spin(wheel, s.Turns); Spin(gear, -s.Turns * 398f / 214f); Spin(escape, FolioMotion.Escape(s.Track, s.Position) / 24f);
            engraving.uvRect = new Rect(0f, s.Turns * 6f, 3f, 1f);
            for (int i = 0; i < Motes; i++)
            {
                float ph = i * 0.618f - Mathf.Floor(i * 0.618f), u = Mathf.Repeat(s.Clock * (0.10f + 0.05f * (i % 3)) + ph, 1f);
                var rt = (RectTransform)mote[i].transform; rt.anchoredPosition = new Vector2(-310f + 340f * Mathf.Repeat(ph * 5.3f, 1f) + 14f * Mathf.Sin(s.Clock * 0.9f + i), -110f + 360f * u);
                mote[i].color = new Color(0.94f, 0.66f, 0.28f, Mathf.Sin(u * Mathf.PI) * (0.10f + 0.75f * s.Mid) * Mathf.Clamp01(s.Speed01));
            }
            Furniture(s);
        }

        static Texture2D lines;
        internal static Texture2D Lines()
        {
            if (lines != null) return lines;
            const int N = 64; lines = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave, name = "Folio engraving" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { bool on = y % 8 < 2 || (x % 16 < 2 && (y / 8 + x / 16) % 3 == 0); px[y * N + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0)); }
            lines.SetPixels32(px); lines.Apply(true, true); return lines;
        }
    }

    /// <summary>OCHRE-03. The curfew lantern's slotted drum turning, throwing amber and indigo across the dark; the escapement
    /// counting the night; below, the Titan's head on its long rod.</summary>
    sealed class CurfewMachine : FolioMachine
    {
        RectTransform lantern, gear, escape, pinion, pendulum; readonly RawImage[] ray = new RawImage[6], slot = new RawImage[6];
        protected override void Build()
        {
            for (int i = 0; i < 6; i++) ray[i] = Wash("Ray", Ink.Radial(), Color.clear, 0f, 20f, 260f, 620f);
            gear = Part("gear", 108f, 116f, 250f); pinion = Part("pinion", 262f, 52f, 112f); escape = Part("escape", 238f, 206f, 150f);
            pendulum = Part("pendulum", 40f, 274f, 176f, 0f, true, 1f, new Vector2(0.5f, 0.985f));
            lantern = Part("lantern", -196f, 10f, 244f);
            for (int i = 0; i < 6; i++) slot[i] = Wash("Slot", Ink.Radial(), Color.clear, 0f, 0f, 22f, 190f);
            Comb(224f, -272f, 232f);
        }
        public override void Move(MachineState s)
        {
            float turn = s.Turns * 2f, still = s.Still ? 0f : 1f, flame = 0.80f + 0.20f * Mathf.PerlinNoise(s.Clock * 4.2f, 0.3f) * still;
            for (int i = 0; i < 6; i++)
            {   // a slot comes round the front of the drum and its light swings across the wall
                float a = (turn + i / 6f) * Mathf.PI * 2f, x = Mathf.Sin(a), front = Mathf.Cos(a); bool amber = i % 2 == 0;
                var rt = (RectTransform)ray[i].transform; rt.anchoredPosition = new Vector2(-196f + x * 500f, -30f); rt.localRotation = Quaternion.Euler(0f, 0f, -x * 24f); rt.sizeDelta = new Vector2(170f + 230f * Mathf.Max(0f, front), 760f);
                float k = Mathf.Max(0f, front); k *= k;
                ray[i].color = amber ? new Color(1f, 0.62f, 0.22f, k * (0.24f + 0.34f * s.Low) * flame) : new Color(0.24f, 0.38f, 0.95f, k * (0.26f + 0.20f * s.Mid));
                var st = (RectTransform)slot[i].transform; st.anchoredPosition = new Vector2(-196f + x * 72f, -38f); st.sizeDelta = new Vector2(6f + 22f * k, 176f);
                slot[i].color = new Color(1f, 0.72f, 0.34f, k * (0.22f + 0.50f * s.Low) * flame);
            }
            Spin(gear, -s.Turns * 2f); Spin(pinion, s.Turns * 2f * 48f / 15f); Spin(escape, FolioMotion.Escape(s.Track, s.Position) / 24f);
            float swing = Mathf.Sin(s.Position * Mathf.PI * s.Track.Bpm / 120f);                                    // two beats across, two back
            Tilt(pendulum, swing * (5f + 6f * s.Low) * Mathf.Clamp01(s.Speed01));
            Furniture(s);
        }
    }

    /// <summary>OCHRE-04. A stone rose with a ring of brass degrees turning about it, and a needle that will not settle.</summary>
    sealed class CompassMachine : FolioMachine
    {
        RectTransform rose, ring, needle, pinion; Hinge hunt;
        protected override void Build()
        {
            ring = Part("ring", -30f, 40f, 470f); rose = Part("compass", -30f, 40f, 344f); pinion = Part("pinion", 246f, 190f, 118f);
            needle = Part("rod", -30f, 40f, 34f, 330f, true, 1f, new Vector2(0.5f, 0.42f)); Arm(-326f, 240f, 220f, -27f); Pen(0f, -232f, 600f, 70f);
        }
        public override void Move(MachineState s)
        {
            Spin(ring, s.Turns); Spin(rose, -s.Turns * 0.5f); Spin(pinion, -s.Turns * 4f);
            hunt.Tick((s.Mid - 0.4f) * 80f * Mathf.Clamp01(s.Speed01), s.Dt, 26f, 3.6f); Tilt(needle, -hunt.At);
            Furniture(s);
        }
    }

    /// <summary>OCHRE-05. The ink roller going over the standing type and back, a bar each way.</summary>
    sealed class InkRollerMachine : FolioMachine
    {
        RectTransform bed, roller, gear, pinion; RawImage wet;
        protected override void Build()
        {
            bed = Part("typecase", -60f, 46f, 450f, 358f); wet = Wash("Wet ink", Ink.WashLeft(), new Color(0.05f, 0.03f, 0.03f, 0.0f), -60f, 46f, 416f, 320f);
            gear = Part("gear", 256f, 176f, 200f); pinion = Part("pinion", 268f, 18f, 110f); roller = Part("roller", -40f, 36f, 300f); Comb(232f, -272f, 214f);
        }
        public override void Move(MachineState s)
        {
            float u = Mathf.Sin(s.Turns * Mathf.PI * 2f), y = 36f + 118f * u, dir = Mathf.Cos(s.Turns * Mathf.PI * 2f);
            roller.anchoredPosition = new Vector2(-60f, y); float press = 1f - 0.02f * s.Low; roller.localScale = new Vector3(press, 1f, 1f);
            var w = (RectTransform)wet.transform; w.localRotation = Quaternion.Euler(0f, 0f, dir > 0f ? -90f : 90f); w.sizeDelta = new Vector2(286f, 416f); wet.color = new Color(0.05f, 0.03f, 0.03f, 0.42f * Mathf.Abs(dir) * Mathf.Clamp01(s.Speed01));
            Spin(gear, u * 0.9f); Spin(pinion, -u * 0.9f * 48f / 15f);
            Furniture(s);
        }
    }

    /// <summary>OCHRE-06. The thread-wheel feeding Noor's needle: one stitch down the page to the bar.</summary>
    sealed class ThreadWheelMachine : FolioMachine
    {
        RectTransform wheel, needle; RawImage thread; readonly RawImage[] stitch = new RawImage[12];
        const float PX = 214f, PY = 60f;
        protected override void Build()
        {
            Wash("Leaf shade", Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.36f), PX + 7f, PY - 9f, 236f, 316f);
            var leaf = Wash("Leaf", Ink.Paper(), new Color(0.94f, 0.88f, 0.75f, 1f), PX, PY, 236f, 316f); leaf.uvRect = new Rect(0f, 0f, 1f, 1.3f);
            for (int i = 0; i < stitch.Length; i++) stitch[i] = Wash("Stitch", Texture2D.whiteTexture, Color.clear, PX - 92f, PY + 134f - i * 24f, 4f, 15f);
            thread = Wash("Thread", Texture2D.whiteTexture, new Color32(0x9A, 0x2B, 0x1C, 0xFF), 0f, 0f, 10f, 2.6f); wheel = Part("thread", -134f, 46f, 400f);
            needle = Part("rod", 0f, 0f, 14f, 92f, true, 1f, new Vector2(0.5f, 0.02f)); Pen(0f, -232f, 600f, 70f);
        }
        public override void Move(MachineState s)
        {
            Spin(wheel, s.Turns);
            float bars = s.Position / s.Track.BarSeconds, at = Mathf.Repeat(bars, stitch.Length); int n = (int)at; float k = at - n;
            for (int i = 0; i < stitch.Length; i++) stitch[i].color = new Color32(0x9A, 0x2B, 0x1C, (byte)(i < n ? 235 : i == n ? (byte)(235 * Mathf.Clamp01(k * 1.6f)) : 0));
            var tip = new Vector2(PX - 92f, PY + 126f - Mathf.Min(at, stitch.Length - 0.5f) * 24f); float bob = Mathf.Sin(k * Mathf.PI) * 22f;
            needle.anchoredPosition = tip + new Vector2(-bob * 0.6f, bob); Tilt(needle, 24f + bob * 0.4f);
            Vector2 rim = new Vector2(-134f + 190f * 0.94f, 46f + 190f * 0.34f), eye = needle.anchoredPosition + (Vector2)(needle.localRotation * new Vector3(0f, 86f, 0f)), d = eye - rim;
            var t = (RectTransform)thread.transform; t.anchoredPosition = (rim + eye) * 0.5f; t.sizeDelta = new Vector2(d.magnitude, 2.6f + 1.2f * s.Attack); t.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            Furniture(s);
        }
    }

    /// <summary>OCHRE-07. A metronome on the Presshouse counter, and Comma, who is asleep and in perfect time.</summary>
    sealed class MetronomeMachine : FolioMachine
    {
        RectTransform box, rod, cat; float ear;
        protected override void Build()
        {
            box = Part("metronome", 176f, 34f, 236f); rod = Part("rod", 176f, -66f, 44f, 250f, true, 1f, new Vector2(0.5f, 0.03f)); cat = Part("cat", -126f, -44f, 380f, 0f, true, 1f, new Vector2(0.5f, 0.0f));
            cat.anchoredPosition = new Vector2(-126f, -164f); Pen(0f, -232f, 600f, 70f);
        }
        public override void Move(MachineState s)
        {
            float go = Mathf.Clamp01(s.Speed01); Tilt(rod, Mathf.Sin(s.Position * Mathf.PI * s.Track.Bpm / 60f) * 21f * go);
            float breath = s.Still ? 0f : Mathf.Sin(s.Clock * 1.5f) * 0.5f + 0.5f; ear = Mathf.MoveTowards(ear, s.Attack > 0.92f ? 1f : 0f, s.Dt * (s.Attack > 0.92f ? 12f : 2f));
            cat.localScale = new Vector3(1f + 0.004f * breath, 1f + 0.016f * breath + 0.006f * ear, 1f);
            Furniture(s);
        }
    }

    /// <summary>OCHRE-00. Seven wheels in one train, a wheel for every piece; the one that is playing catches the light.</summary>
    sealed class BoundTrainMachine : FolioMachine
    {
        static readonly (string part, float x, float y, float size, float ratio)[] Train =
        {
            ("ring", -236f, 128f, 178f, 1f), ("waterwheel", -70f, 186f, 168f, -1.06f), ("escape", 92f, 150f, 166f, 1.07f), ("compass", 232f, 62f, 160f, -1.1f),
            ("gear", 136f, -78f, 190f, 0.94f), ("thread", -52f, -92f, 178f, -1f), ("pinion", -214f, -46f, 158f, 1.12f),
        };
        readonly RectTransform[] w = new RectTransform[7]; readonly RawImage[] lit = new RawImage[7]; RectTransform seal; readonly float[] glow = new float[7];
        protected override void Build()
        {
            for (int i = 0; i < 7; i++) lit[i] = Wash("Light", Ink.Radial(), Color.clear, Train[i].x, Train[i].y, Train[i].size * 1.9f, Train[i].size * 1.9f);
            for (int i = 0; i < 7; i++) w[i] = Part(Train[i].part, Train[i].x, Train[i].y, Train[i].size);
            seal = Part("seal", -2f, 42f, 108f); Comb(232f, -270f, 212f);
        }
        public override void Move(MachineState s)
        {
            int now = int.TryParse(s.Track.Number, out int n) ? n - 1 : -1;
            for (int i = 0; i < 7; i++)
            {
                Spin(w[i], s.Turns * Train[i].ratio); glow[i] = Mathf.MoveTowards(glow[i], i == now ? 1f : 0f, s.Dt * 1.6f);
                lit[i].color = new Color(1f, 0.74f, 0.36f, glow[i] * (0.22f + 0.40f * s.Low)); float k = 1f + 0.06f * glow[i]; w[i].localScale = new Vector3(k, k, 1f);
            }
            float b = 1f + 0.05f * s.Low; seal.localScale = new Vector3(b, b, 1f);
            Furniture(s);
        }
    }
}
