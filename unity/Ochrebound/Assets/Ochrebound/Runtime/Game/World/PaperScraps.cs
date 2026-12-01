using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Loose paper on the market's paving, moved by the same WindField as the cloths, banners and lanterns, each sheet by
    /// its own weight: at rest it lies flat; when a gust passes over it, it lifts a little, tumbles downwind and settles
    /// again a short way on (a light scrap travels further and turns more than a folded, heavier one). Bounded: a scrap
    /// never leaves its stretch of street, so the town keeps its litter where it was painted.
    /// </summary>
    public sealed class PaperScraps : MonoBehaviour
    {
        [System.Serializable] public sealed class Scrap { public Transform T; public float Weight = 1f; [HideInInspector] public float Home, BaseY, Lift, Vel, Spin, Busy; }
        public Scrap[] Scraps;
        public float Range = 1.6f;          // how far from home a scrap may wander
        public float Threshold = 0.45f;     // share of a full gust that moves the lightest sheet

        void Start()
        {
            if (Scraps == null) return;
            foreach (var s in Scraps) if (s.T != null) { s.Home = s.T.position.x; s.BaseY = s.T.position.y; }
        }

        void Update()
        {
            var ws = WindService.Instance;
            if (ws == null || Scraps == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;
            float now = LiveClock.Time;
            foreach (var s in Scraps)
            {
                if (s.T == null) continue;
                var p = s.T.position;
                Vector2 air = GlobalWindField.Instance != null ? GlobalWindField.AirAt(new Vector2(p.x, p.y + 0.2f)) : WindService.At(new Vector2(p.x, p.y + 0.2f));
                float gust = Mathf.Clamp01((air.magnitude - ws.Field.S.BaseStrength) / Mathf.Max(0.1f, ws.Field.S.GustStrength));
                float push = Mathf.Max(0f, gust - Threshold * s.Weight);
                if (push > 0.02f && s.Busy <= 0f) s.Busy = 0.9f + 0.6f / s.Weight;
                float target = s.Busy > 0f ? Mathf.Sign(air.x == 0f ? 1f : air.x) * push * 1.8f / s.Weight : 0f;
                s.Vel = Mathf.MoveTowards(s.Vel, target, dt * 3f);
                float x = p.x + s.Vel * dt;
                if (Mathf.Abs(x - s.Home) > Range) { x = s.Home + Mathf.Sign(x - s.Home) * Range; s.Vel = 0f; }
                s.Lift = Mathf.MoveTowards(s.Lift, s.Busy > 0f ? Mathf.Min(0.12f, 0.08f / s.Weight) * Mathf.Abs(Mathf.Sin(now * 7f + s.Home)) : 0f, dt * 0.6f);
                s.Spin = Mathf.MoveTowards(s.Spin, s.Busy > 0f ? s.Vel * 140f / s.Weight : 0f, dt * 300f);
                s.Busy = Mathf.Max(0f, s.Busy - dt);
                s.T.position = new Vector3(x, s.BaseY + s.Lift, p.z);
                s.T.localRotation = Quaternion.Euler(0, 0, s.T.localEulerAngles.z + s.Spin * dt * (s.Lift > 0.005f ? 1f : 0.15f));
            }
        }
    }
}
