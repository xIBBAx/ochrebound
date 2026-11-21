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
        public List<Place> Places = new List<Place>();
        AudioSource wind, town;
        readonly System.Random rng = new System.Random(77);

        AudioSource Bed(string cat, float vol)
        {
            var clip = Bank.Pick(cat, rng, out var c);
            if (clip == null) return null;
            var s = gameObject.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.volume = vol * c.Volume * AudioBus.Gain(Bus.Ambience); s.spatialBlend = 0f;
            s.time = (float)rng.NextDouble() * Mathf.Max(0f, clip.length - 0.1f);
            s.Play();
            return s;
        }

        void Start()
        {
            if (Bank == null) { enabled = false; return; }
            wind = Bed("wind", WindBedVolume);
            town = Bed("town", TownBedVolume);
            foreach (var p in Places)
            {
                p.Src = gameObject.AddComponent<AudioSource>();
                p.Src.spatialBlend = 0f; p.Src.playOnAwake = false;
                if (p.Loop)
                {
                    p.Src.clip = Bank.Pick(p.Category, rng, out _);
                    p.Src.loop = true; p.Src.volume = 0f;
                    if (p.Src.clip != null) { p.Src.time = (float)rng.NextDouble() * p.Src.clip.length * 0.9f; p.Src.Play(); }
                }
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
            if (wind != null) wind.volume = Mathf.Lerp(wind.volume, WindBedVolume * Mathf.Lerp(0.7f, 1.25f, gust) * Cat("wind") * AudioBus.Gain(Bus.Ambience), Time.deltaTime * 1.5f);
            foreach (var p in Places)
            {
                float dx = p.X - lx;
                float near = Mathf.Clamp01(1f - Mathf.Abs(dx) / p.Radius);
                near *= near;   // fall off faster at the edges
                p.Src.panStereo = Mathf.Clamp(dx / 9f, -0.8f, 0.8f);
                if (p.Loop) { p.Src.volume = Mathf.Lerp(p.Src.volume, p.Volume * near * Cat(p.Category) * AudioBus.Gain(Bus.Ambience), Time.deltaTime * 2f); continue; }
                if (Time.time < p.Next) continue;
                p.Next = Time.time + Mathf.Lerp(p.IntervalMin, p.IntervalMax, (float)rng.NextDouble());
                if (near <= 0.01f || (p.OnGust && gust < 0.35f)) continue;
                var clip = Bank.Pick(p.Category, rng, out var c);
                if (clip == null) continue;
                p.Src.pitch = 1f + ((float)rng.NextDouble() * 2f - 1f) * c.PitchJitter;
                p.Src.PlayOneShot(clip, p.Volume * near * c.Volume * AudioBus.Gain(Bus.Ambience));
            }
        }

        float Cat(string name) { var c = Bank.Get(name); return c != null ? c.Volume : 0f; }
    }
}
