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

        // The hero street already owns one falling sheet. Borrow it while the
        // simulation is held instead of loading another sprite or ticking a timer.
        internal static void InTitle(SpriteRenderer sheet, Camera camera, float seconds)
        {
            float u = Mathf.Clamp01(seconds / 10f);
            float sway = Mathf.Sin(2.25f * seconds);
            float pitch = Mathf.Cos(2.25f * seconds);
            var p = camera.ViewportToWorldPoint(new Vector3(0.505f + u * 0.16f, 0.69f - u * 0.29f, 0f));
            sheet.transform.position = new Vector3(p.x + 0.19f * sway, p.y + 0.046f * Mathf.Sin(4.5f * seconds), 0f);
            sheet.transform.localRotation = Quaternion.Euler(0f, 0f, -27f * pitch + 8f * sway);
            sheet.transform.localScale = new Vector3(0.53f, 0.24f + 0.26f * pitch * pitch, 1f);
            var paper = Color.Lerp(new Color(1f, 0.95f, 0.86f), new Color(0.71f, 0.75f, 0.90f), SceneLighting.Night);
            paper.a = 0.78f * Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) * 6f);
            sheet.color = paper;
            sheet.enabled = true;
        }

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
