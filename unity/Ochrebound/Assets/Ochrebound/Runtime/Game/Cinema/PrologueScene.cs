using Ochrebound.Core.Cinema;
using Ochrebound.Game.Audio;
using TMPro;
using UnityEngine;

namespace Ochrebound.Game.Cinema
{
    /// <summary>
    /// "Before the choice" (Core.Cinema.Prologue) posed in the title scene: three painted tableaux, each a stack of planes
    /// that slide at their own parallax under a slow camera move, cross-dissolving on their causes (the lamp dims, the
    /// wind carries the page, the paper wash). A few plain lines on a quiet slip; sound by place (the lamp, the chains in
    /// the wind, the morning). Reduced Motion: the painted framings hold, the cuts go under the paper wash.
    /// Ends on the title's paper; the title then settles into the choice of traveller.
    /// </summary>
    public sealed class PrologueScene : MonoBehaviour, ICinematicScene
    {
        [System.Serializable] public sealed class Plane { public SpriteRenderer Sprite; public float Parallax = 1f; [HideInInspector] public Vector3 BasePos, BaseScale; [HideInInspector] public float BaseAlpha = 1f; }
        [System.Serializable] public sealed class Tableau { public Transform Root; public Plane[] Planes; public string Bed; public float BedVolume = 0.5f; [HideInInspector] public AudioSource Src; }
        public Tableau[] Tableaux;
        public SpriteRenderer Lamp;                       // the warm light that moves over the print (tableau 1)
        public Vector3 LampFrom, LampTo;
        public Transform PageCorner;                      // the smooth copy's corner (tableau 2)
        public TextMeshPro Line; public SpriteRenderer LineSlip;
        public SpriteRenderer Wash;
        public SoundBank Bank;
        public float UnitsPerPlane = 1f;                 // world units the Core camera offsets are measured in
        public double Length => Prologue.Length;
        public Caption[] SoundCaptions => Prologue.SoundCaptions;
        bool full = true, based;

        void Capture()
        {
            if (based || Tableaux == null) return;
            based = true;
            foreach (var tb in Tableaux)
                foreach (var p in tb.Planes)
                    if (p.Sprite != null) { p.BasePos = p.Sprite.transform.localPosition; p.BaseScale = p.Sprite.transform.localScale; p.BaseAlpha = p.Sprite.color.a; }
        }

        public void Begin(MotionProfile profile)
        {
            gameObject.SetActive(true);              // built inactive; the bases are read on the first play
            Capture();
            full = profile == MotionProfile.Full;
            if (Bank != null)
                foreach (var tb in Tableaux)
                {
                    if (string.IsNullOrEmpty(tb.Bed)) continue;
                    var clip = Bank.Pick(tb.Bed, new System.Random(7), out _);
                    if (clip == null) continue;
                    tb.Src = gameObject.AddComponent<AudioSource>(); tb.Src.clip = clip; tb.Src.loop = true; tb.Src.volume = 0f; tb.Src.playOnAwake = false;
                }
        }

        public void Pose(double t, MotionProfile profile)
        {
            if (Tableaux == null) return;
            for (int i = 0; i < Tableaux.Length && i < Prologue.Starts.Length; i++)
            {
                var tb = Tableaux[i];
                float w = (float)Prologue.Weight(i, t);
                if (tb.Root != null && tb.Root.gameObject.activeSelf != w > 0.001f) tb.Root.gameObject.SetActive(w > 0.001f);
                var (cx, cy, zoom) = Prologue.Camera(i, t, full);
                foreach (var p in tb.Planes)
                {
                    if (p.Sprite == null) continue;
                    var c = p.Sprite.color; c.a = p.BaseAlpha * w; p.Sprite.color = c;
                    float f = p.Parallax;
                    p.Sprite.transform.localPosition = p.BasePos - new Vector3((float)cx, (float)cy, 0f) * f * UnitsPerPlane;
                    p.Sprite.transform.localScale = p.BaseScale * (1f + ((float)zoom - 1f) * f);
                }
                if (tb.Src != null)
                {
                    // [AMBIENCE-FOCUS-MUTE] if (!tb.Src.isPlaying && w > 0.01f && AudioReady.Ready(tb.Src.clip)) tb.Src.Play();
                    tb.Src.volume = tb.BedVolume * w * AudioBus.Gain(Bus.Ambience);
                }
            }
            if (Lamp != null)
            {
                var (pos, strength) = Prologue.Lamp(t);
                Lamp.transform.localPosition = Vector3.Lerp(LampFrom, LampTo, (float)pos);
                var c = Lamp.color; c.a = (float)(strength * Prologue.Weight(0, t)) * 0.8f; Lamp.color = c;
            }
            if (PageCorner != null) PageCorner.localRotation = Quaternion.Euler(0, 0, (float)Prologue.PageCorner(t) * (full ? 38f : 14f));
            string line = Prologue.LineAt(t);
            float la = (float)Prologue.LineAlpha(t);
            if (Line != null) { if (line != null && Line.text != line) Line.text = line; Line.alpha = la; }
            if (LineSlip != null) { var c = LineSlip.color; c.a = la * 0.94f; LineSlip.color = c; }
            if (Wash != null) { var c = Wash.color; c.a = (float)Prologue.Wash(t, full); Wash.color = c; }
        }

        public void HandBack()
        {
            if (Tableaux != null) foreach (var tb in Tableaux) if (tb.Src != null) tb.Src.Stop();
            gameObject.SetActive(false);
        }
    }
}
