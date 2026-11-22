using TMPro;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The one place a story line is read (audit OB-05, OB-12): a paper slip held to the screen, top centre, inside the
    /// safe area at every lens and aspect (ScreenAnchor). Inspect lines used to float above the thing in the world, so
    /// they ran off the edge of the frame, collided with the place card in the corner and sat over the traveller's face.
    /// One line at a time: a newer line replaces the current one; while a line is up, place cards step aside.
    /// The slip fits its line (one or two lines, footnote or not), so nothing overflows.
    /// </summary>
    public sealed class StoryLane : MonoBehaviour
    {
        public static StoryLane Instance { get; private set; }
        public TextMeshPro Line, Footnote;
        public SpriteRenderer Slip;
        public float FadeIn = 0.25f, Hold = 3.35f, FadeOut = 0.4f, Width = 5.2f;
        public float SlipHeight = 0.82f;     // the slip's height as built (its scale is fitted to the line from there)
        float shown = -100f; object owner; float slipBaseScaleY = 1f;
        /// <summary>A line is on screen (or fading).</summary>
        public static bool Active => Instance != null && Time.time - Instance.shown < Instance.FadeIn + Instance.Hold + Instance.FadeOut;

        void Awake()
        {
            Instance = this;
            if (Slip != null) slipBaseScaleY = Slip.transform.localScale.y;
            Apply(0f);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Show a line (and an optional small footnote under it) now, replacing whatever was showing.</summary>
        public void Show(object from, string line, string footnote = null)
        {
            owner = from; shown = Time.time;
            if (Line != null) { Line.text = line; Line.ForceMeshUpdate(); }
            if (Footnote != null) { Footnote.text = footnote ?? ""; Footnote.gameObject.SetActive(!string.IsNullOrEmpty(footnote)); }
            Fit(!string.IsNullOrEmpty(footnote));
        }

        public bool Showing(object from) => owner == from && Active;

        void Fit(bool withNote)
        {
            if (Slip == null || Line == null) return;
            float lineH = Line.GetPreferredValues(Line.text, Width, 10f).y;
            float h = Mathf.Max(0.62f, lineH + 0.28f + (withNote ? 0.36f : 0f));
            var s = Slip.transform.localScale;
            Slip.transform.localScale = new Vector3(s.x, slipBaseScaleY * h / Mathf.Max(0.1f, SlipHeight), s.z);
            var lp = Line.transform.localPosition;
            Line.transform.localPosition = new Vector3(lp.x, withNote ? 0.17f : 0f, lp.z);
            if (Footnote != null)
            {
                var fp = Footnote.transform.localPosition;
                Footnote.transform.localPosition = new Vector3(fp.x, -h * 0.5f + 0.2f, fp.z);
            }
        }

        void Update()
        {
            float t = Time.time - shown;
            float a = t < FadeIn ? t / FadeIn : t < FadeIn + Hold ? 1f : Mathf.Max(0f, 1f - (t - FadeIn - Hold) / FadeOut);
            Apply(a);
        }

        void Apply(float a)
        {
            if (Line != null) Line.color = new Color(Line.color.r, Line.color.g, Line.color.b, a);
            if (Slip != null) Slip.color = new Color(1, 1, 1, a * 0.96f);
            if (Footnote != null) Footnote.color = new Color(Footnote.color.r, Footnote.color.g, Footnote.color.b, a);
        }
    }
}
