using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ochrebound.Game.Audio
{
    /// <summary>
    /// The town's sound, restrained: a wind bed whose level follows the one WindField (gusts lift it), a quiet
    /// distant-town bed, and places that make their own sound where they are (the water wheel and stream in the
    /// gorge, Orrin's press, Hesper tapping planks, lanterns creaking when a gust swings them). A side-scroller
    /// hears by horizontal distance: each place fades over its radius and pans by where it sits on screen.
    /// </summary>
    public sealed class AmbienceDirector : MonoBehaviour
    {
        [Serializable]
        public sealed class Place
        {
            public string Name, Category;
            public float X, Radius = 9f, Volume = 0.5f;
            public bool Loop;
            public float IntervalMin = 2f, IntervalMax = 5f;   // one-shots: seconds between events
            public bool OnGust;                                 // one-shots only when the wind gusts
            [NonSerialized] public AudioSource Src;
            [NonSerialized] public float Next;
        }

        public SoundBank Bank;
        public Transform Listener;               // the player (falls back to the camera)
        public float WindBedVolume = 0.32f, TownBedVolume = 0.14f;
        /// <summary>Meadow Light (owner's reference, 22 Nov): the open meadow (larks, breeze in long grass) replaces the
        /// town murmur as the second bed when the bank has it; calm and even, it never swells.</summary>
        public float MeadowBedVolume = 0.22f;
        /// <summary>The town grows quieter as the traveller climbs (the market's murmur below, the Pillars' hush above).</summary>
        public float TownQuietFromY = 1.0f, TownQuietToY = 3.4f, TownQuietLevel = 0.35f;
        public float PlaceFade = 0.9f;           // local sources cross-fade slowly as the traveller passes
        public List<Place> Places = new List<Place>();
        AudioSource wind, town;
        string townCat = "town";
        readonly System.Random rng = new System.Random(77);

        AudioSource Bed(string cat)
        {
            var clip = Bank.Pick(cat, rng, out _);
            if (clip == null) return null;
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.volume = 0f; s.spatialBlend = 0f; s.playOnAwake = false;
            return s;
        }

        /// <summary>A looping source starts (at a random point of its loop, faded in from silence) only once its clip is
        /// decoded: nothing asks a clip for its length before then (OB-06).</summary>
        void StartWhenReady(AudioSource s, float spread)
        {
            if (s == null || s.isPlaying || s.clip == null || !AudioReady.Ready(s.clip)) return;
            s.time = (float)rng.NextDouble() * Mathf.Max(0f, s.clip.length * spread - 0.1f);
            // [AMBIENCE-FOCUS-MUTE] s.Play();
        }

        void Start()
        {
            if (Bank == null) { enabled = false; return; }
            AudioReady.Warm(Bank);
            wind = Bed("wind");
            townCat = Bank.Get("meadow") != null ? "meadow" : "town";
            town = Bed(townCat);
            foreach (var p in Places)
            {
                p.Src = gameObject.AddComponent<AudioSource>();
                p.Src.spatialBlend = 0f; p.Src.playOnAwake = false;
                if (p.Loop) { p.Src.clip = Bank.Pick(p.Category, rng, out _); p.Src.loop = true; p.Src.volume = 0f; }
                p.Next = Time.time + Mathf.Lerp(p.IntervalMin, p.IntervalMax, (float)rng.NextDouble());
            }
        }

        void Update()
        {
            var lt = Listener != null ? Listener : (Camera.main != null ? Camera.main.transform : null);
            if (lt == null) return;
            float lx = lt.position.x;
            float gust = 0f;
            var ws = WindService.Instance;
            if (ws != null)
            {
                var v = ws.Field.Sample(new Ochrebound.Core.Vec2(lx, lt.position.y + 1f), ws.SimTime);
                gust = Mathf.Clamp01((v.Length - ws.Field.S.BaseStrength) / Mathf.Max(0.1f, ws.Field.S.GustStrength));
            }
            StartWhenReady(wind, 1f); StartWhenReady(town, 1f);
            float climb = Mathf.Clamp01((lt.position.y - TownQuietFromY) / Mathf.Max(0.1f, TownQuietToY - TownQuietFromY));
            // higher up the air opens: the wind a little fuller as the town's sound falls away below (Pillar Stair)
            if (wind != null) wind.volume = Mathf.Lerp(wind.volume, WindBedVolume * Mathf.Lerp(0.7f, 1.25f, gust) * Mathf.Lerp(1f, 1.3f, climb) * Cat("wind") * AudioBus.Gain(Bus.Ambience), Time.deltaTime * 1.5f);
            float bed = townCat == "meadow" ? MeadowBedVolume * Mathf.Lerp(1f, 0.7f, climb) : TownBedVolume * Mathf.Lerp(1f, TownQuietLevel, climb);
            if (town != null) town.volume = Mathf.Lerp(town.volume, bed * Cat(townCat) * AudioBus.Gain(Bus.Ambience), Time.deltaTime * 0.8f);
            foreach (var p in Places)
            {
                float dx = p.X - lx;
                float near = Mathf.Clamp01(1f - Mathf.Abs(dx) / p.Radius);
                near *= near;   // fall off faster at the edges
                p.Src.panStereo = Mathf.Clamp(dx / 9f, -0.8f, 0.8f);
                if (p.Loop) { StartWhenReady(p.Src, 0.9f); p.Src.volume = Mathf.Lerp(p.Src.volume, p.Volume * near * Cat(p.Category) * AudioBus.Gain(Bus.Ambience), Time.deltaTime * PlaceFade); continue; }
                if (Time.time < p.Next) continue;
                p.Next = Time.time + Mathf.Lerp(p.IntervalMin, p.IntervalMax, (float)rng.NextDouble());
                if (near <= 0.01f || (p.OnGust && gust < 0.35f)) continue;
                var clip = Bank.Pick(p.Category, rng, out var c);
                if (clip == null || !AudioReady.Ready(clip)) continue;
                p.Src.pitch = 1f + ((float)rng.NextDouble() * 2f - 1f) * c.PitchJitter;
                // [AMBIENCE-FOCUS-MUTE] p.Src.PlayOneShot(clip, p.Volume * near * c.Volume * AudioBus.Gain(Bus.Ambience));
            }
        }

        float Cat(string name) { var c = Bank.Get(name); return c != null ? c.Volume : 0f; }
    }
}
