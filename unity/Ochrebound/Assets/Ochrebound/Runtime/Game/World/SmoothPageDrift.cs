using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Now and then one smooth page leaves the Copyhouse's high window and rides the wind across the
    /// far sky. Deterministic timing; one page at a time; no particles.</summary>
    public sealed class SmoothPageDrift : MonoBehaviour
    {
        public Vector2 Window;           // in the parent layer's local space
        public float Interval = 17f, Flight = 12f;
        public float PathScale = 1f;     // in a scaled (distant) layer the path is longer in local units
        float t;
        SpriteRenderer sr;

        void Awake() { sr = GetComponent<SpriteRenderer>(); }

        void Update()
        {
            if (sr == null) sr = GetComponent<SpriteRenderer>();
            if (sr == null) return;
            // the opening tells its one page; the town's own drifting sheets start after the handback (OB-13)
            if (Ochrebound.Game.Cinema.CinematicDirector.AnyPlaying || (SettingsService.Current != null && SettingsService.Current.ReducedMotion))
            { t = Interval - 3f; sr.enabled = false; return; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            t += dt;
            float u = t % Interval;
            if (u > Flight) { sr.enabled = false; return; }
            sr.enabled = true;
            float k = u / Flight;
            var p = Window + PathScale * new Vector2(k * 9f + Mathf.Sin(u * 1.4f) * 0.35f, -k * 5.5f + Mathf.Sin(u * 2.1f) * 0.25f);
            transform.localPosition = new Vector3(p.x, p.y, 0);
            transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(u * 1.7f) * 35f + u * 12f);
            sr.color = new Color(1, 1, 1, Mathf.Clamp01(Mathf.Min(k * 6f, (1 - k) * 4f)));
        }
    }
}
