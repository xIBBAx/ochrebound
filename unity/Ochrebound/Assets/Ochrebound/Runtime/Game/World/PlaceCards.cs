using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The town teaches its own names. Walking into a place for the first time shows a quiet card in the upper left:
    /// the name as the town says it, the word in its own script (Arabic or Persian, typeset with HarfBuzz + Amiri:
    /// tools/art/arabic_plates.py), and what it means. One card at a time, each once per visit to the scene; Reduced
    /// Motion keeps the fade and drops the small rise. Data: art/spec/world/places.json.
    /// </summary>
    public sealed class PlaceCards : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Card
        {
            public string Id; public float X;
            public Transform Root;
            public TextMeshPro[] Texts;
            public SpriteRenderer[] Sprites;
            [HideInInspector] public float[] TextAlpha, SpriteAlpha;
        }

        public PlatformerController Body;
        public List<Card> Cards = new List<Card>();
        public float FadeIn = 0.7f, Hold = 3.4f, FadeOut = 1.4f, Rise = 0.06f, FirstDelay = 1.2f;
        readonly HashSet<string> seen = new HashSet<string>();
        readonly Queue<Card> queue = new Queue<Card>();
        Card showing; float clock, since;

        void Awake()
        {
            foreach (var c in Cards)
            {
                c.TextAlpha = new float[c.Texts.Length]; c.SpriteAlpha = new float[c.Sprites.Length];
                for (int i = 0; i < c.Texts.Length; i++) { c.TextAlpha[i] = c.Texts[i].alpha; c.Texts[i].alpha = 0f; }
                for (int i = 0; i < c.Sprites.Length; i++) { c.SpriteAlpha[i] = c.Sprites[i].color.a; var k = c.Sprites[i].color; k.a = 0f; c.Sprites[i].color = k; }
                c.Root.gameObject.SetActive(false);
            }
        }

        void Update()
        {
            if (Body == null) return;
            since += Time.deltaTime;
            float x = Body.Position.x;
            if (Ochrebound.Game.Cinema.CinematicDirector.AnyPlaying) since = 0f;   // the first card comes after the handback
            if (since >= FirstDelay)
            {
                // the place the player stands in (the last card whose start is behind them), first time only
                Card here = null;
                foreach (var c in Cards) if (x >= c.X && (here == null || c.X > here.X)) here = c;
                if (here != null && !seen.Contains(here.Id))
                {
                    seen.Add(here.Id); queue.Clear(); queue.Enqueue(here);   // a newer place replaces any waiting card
                }
            }
            // a story line on screen, or the opening still playing: the card waits its turn (OB-05, OB-13)
            bool yield = StoryLane.Active || Ochrebound.Game.Cinema.CinematicDirector.AnyPlaying;
            if (showing == null && queue.Count > 0 && !yield) { showing = queue.Dequeue(); clock = 0f; showing.Root.gameObject.SetActive(true); }
            if (showing == null) return;
            clock += Time.deltaTime * (yield ? 3f : 1f);
            if (yield && clock < FadeIn + Hold) clock = Mathf.Max(clock, FadeIn + Hold);          // step aside quickly
            float total = FadeIn + Hold + FadeOut;
            float a = clock < FadeIn ? Smooth(clock / FadeIn) : clock < FadeIn + Hold ? 1f : 1f - Smooth((clock - FadeIn - Hold) / FadeOut);
            if (queue.Count > 0 && clock < FadeIn + Hold) clock = FadeIn + Hold;          // the next place is waiting: let go now
            bool reduced = PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1;
            showing.Root.localPosition = new Vector3(showing.Root.localPosition.x, reduced ? 0f : -Rise * (1f - a), showing.Root.localPosition.z);
            for (int i = 0; i < showing.Texts.Length; i++) showing.Texts[i].alpha = showing.TextAlpha[i] * a;
            for (int i = 0; i < showing.Sprites.Length; i++) { var k = showing.Sprites[i].color; k.a = showing.SpriteAlpha[i] * a; showing.Sprites[i].color = k; }
            if (clock >= total) { showing.Root.gameObject.SetActive(false); showing = null; }
        }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
    }
}
