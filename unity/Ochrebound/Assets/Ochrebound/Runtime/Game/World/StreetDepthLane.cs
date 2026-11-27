using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// The walkway has depth (27 Nov 2026, owner: "walking in a flat straight line across the front of the props looks
    /// artificial ... curve around them, step behind the deep ones"). The street is a narrow paved strip along the
    /// aqueduct's deck: almost every prop on it stands against a shop front, and the children's lane already runs at its
    /// front edge. Where the back of the walkway opens (the well in front of the arch's steps, Panel 3), the lane arcs back
    /// behind the prop and out again: the drawn body rises up the paving and a touch smaller (further away), the prop's
    /// occluder (tools/art/occluders.py, drawn above the children) hides their legs, and they glance at it as they pass.
    /// The depth is the street's, a function of x, so Kai follows the same arc a beat behind her; the bodies' physics,
    /// spacing and jumps are untouched (the lane is how far back on the paving they walk, not where they collide).
    /// </summary>
    public sealed class StreetDepthLane : MonoBehaviour
    {
        [System.Serializable]
        public struct Feature
        {
            public string Name;
            [Tooltip("Where the body is fully behind the prop (world x, m)")] public float X0, X1;
            [Tooltip("The arc in and the arc out (m along the street)")] public float Ramp;
            [Tooltip("How far up the paving the feet go (m on screen)")] public float Depth;
            [Tooltip("The body's size there (further away)")] public float Scale;
            [Tooltip("A glance at the prop as they come up to it")] public bool Glance;
        }

        public Feature[] Features;
        public CharacterAwareness[] Lookers;

        public static StreetDepthLane Instance { get; private set; }
        bool[] inside;

        void OnEnable() { Instance = this; }
        void OnDisable() { if (Instance == this) Instance = null; }

        static float Ease(float u) { u = Mathf.Clamp01(u); return 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI); }

        /// <summary>The lane at x: y = how far up the paving (m), z = body scale, x = slope (d depth / d x).</summary>
        public Vector3 Sample(float x)
        {
            float depth = 0f, scale = 1f, slope = 0f;
            if (Features == null) return new Vector3(0f, 0f, 1f);
            foreach (var f in Features)
            {
                float r = Mathf.Max(0.05f, f.Ramp), w, dw;
                if (x <= f.X0 - r || x >= f.X1 + r) continue;
                if (x < f.X0) { float u = (x - (f.X0 - r)) / r; w = Ease(u); dw = 0.5f * Mathf.PI * Mathf.Sin(u * Mathf.PI) / r; }
                else if (x > f.X1) { float u = ((f.X1 + r) - x) / r; w = Ease(u); dw = -0.5f * Mathf.PI * Mathf.Sin(u * Mathf.PI) / r; }
                else { w = 1f; dw = 0f; }
                depth += w * f.Depth; slope += dw * f.Depth; scale *= Mathf.Lerp(1f, f.Scale <= 0f ? 1f : f.Scale, w);
            }
            return new Vector3(slope, depth, scale);
        }

        void Update()
        {
            if (Features == null || Lookers == null) return;
            if (inside == null || inside.Length != Lookers.Length * Features.Length) inside = new bool[Lookers.Length * Features.Length];
            float now = Time.time;
            for (int k = 0; k < Lookers.Length; k++)
            {
                var a = Lookers[k]; if (a == null || a.Body == null) continue;
                float x = a.Body.RenderPosition.x, vx = a.Body.Model != null ? a.Body.Model.Velocity.X : 0f;
                for (int i = 0; i < Features.Length; i++)
                {
                    var f = Features[i]; int id = k * Features.Length + i;
                    // coming up to it: within the arc in, walking towards it
                    bool near = (x > f.X0 - f.Ramp - 0.6f && x < f.X0 && vx > 0.3f) || (x < f.X1 + f.Ramp + 0.6f && x > f.X1 && vx < -0.3f);
                    if (f.Glance && near && !inside[id]) a.Force("look", now, now + 1.1f);
                    inside[id] = near || (x >= f.X0 && x <= f.X1);
                }
            }
        }
    }
}
