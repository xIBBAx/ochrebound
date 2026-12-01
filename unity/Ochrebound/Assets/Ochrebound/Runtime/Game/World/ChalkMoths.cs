using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Chalk-Moths (the Master Narrative's pale insects drawn to high-frequency resonance; they cluster at hidden
    /// Palimpsest joints, a clue with no arrow). Two or three flutter in the Door's warm air: erratic, never on a loop,
    /// now and then settling on the frame with their wings folded before lifting off again. Play only, and only after
    /// the first seconds, so the opening frame is the painting's own.
    /// A child who stands still near them for more than four seconds draws them down: they drift to the boots and settle on
    /// the paving there, wings folded; the first step scatters them up and away before they wander home (owner, 29 Nov
    /// 2026: "Chalk-Moths drifting quietly around Kai and Ishia's boots when standing still > 4 s by the Door or the
    /// Walled-Up Arch"). The Door's swarm brings a second one to the Walled-Up Arch at run time (same drawings), so the
    /// scene needs no rebuild. Everything runs on scaled time: the pause holds them where they are.
    /// </summary>
    public sealed class ChalkMoths : MonoBehaviour
    {
        public Sprite[] Frames;                        // wings open, folded
        public Vector2 Centre;                         // world: the Door
        public Vector2 Box = new Vector2(0.9f, 0.8f);  // where they flutter (around the centre)
        public int Count = 3;
        public float Span = 0.065f;
        public int SortingOrder = -19;
        public float AppearAfter = 5f;
        public int Seed = 77;
        [Tooltip("A child standing still this long within Reach draws them down to the boots (s)")] public float StillAfter = 4f;
        [Tooltip("How far along the street from Centre a still child is noticed (m)")] public float Reach = 2.4f;
        [Tooltip("The Door's swarm adds the Walled-Up Arch's at run time")] public bool SpawnArchSwarm = true;
        [Tooltip("Sorting order while down by the boots: in front of the children (9, 10), or their own boots hide them")] public int BootsOrder = 11;

        /// <summary>The air inside the Walled-Up Arch: the bricked arch spans x 58.7-61.2 m over the terrace paving at y 1.95 m
        /// (tools/qa/plane_view.py at camera x 57.75, 29 Nov 2026); they flutter a metre above the paving.</summary>
        public static readonly Vector2 ArchAir = new Vector2(59.95f, 2.95f);
        /// <summary>QA: how far the swarm has come down to a child's boots (0 at home .. 1 at the boots) and whether it is fleeing.</summary>
        public float Gathered => gather;
        public bool Scattering => Time.time < scatterUntil;

        /// <summary>A quiet disturbance at the Door or the Walled-Up Arch (StreetInspections, E): any resting moths lift
        /// and flutter softly outward around the stone without fleeing away.</summary>
        public void Stir()
        {
            if (moths == null || rng == null) return;
            float now = Time.time;
            for (int i = 0; i < moths.Length; i++)
            {
                moths[i].RestUntil = 0f;
                moths[i].NextRest = now + U(4.5f, 9f);
                moths[i].PerchAtBoots = false;
            }
        }

        sealed class Moth { public SpriteRenderer Sr; public float[] F, P; public float RestUntil, NextRest, FlapPhase, Hz; public Vector2 Perch, At, Flee; public bool PerchAtBoots; }
        Moth[] moths;
        System.Random rng;
        float t0;

        // the children: found once (no per-frame search), each with an anchor (where it last stood) and how long it has stood
        PlatformerController[] kids; Vector2[] kidAnchor; float[] kidStill; float kidsLookedAt = -99f;
        readonly Vector2[] boots = new Vector2[2]; int bootCount;
        float gather, scatterUntil = -99f, calmAt = -99f;
        const float MoveTolerance = 0.05f;   // m the feet may settle without counting as a step

        float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void Start()
        {
            if (SpawnArchSwarm && Frames != null && Frames.Length >= 2)
            {
                var arch = new GameObject("Chalk-moths (the Walled-Up Arch)").AddComponent<ChalkMoths>();
                arch.SpawnArchSwarm = false; arch.Frames = Frames; arch.Centre = ArchAir; arch.Box = new Vector2(1.2f, 1.1f);
                arch.Count = Count; arch.Span = Span; arch.SortingOrder = SortingOrder; arch.BootsOrder = BootsOrder; arch.AppearAfter = AppearAfter; arch.Seed = Seed + 19;
                arch.transform.SetParent(transform.parent, false);
            }
            rng = new System.Random(Seed);
            t0 = Time.time;
            moths = new Moth[Mathf.Max(1, Count)];
            for (int i = 0; i < moths.Length; i++)
            {
                var go = new GameObject("chalk-moth"); go.transform.SetParent(transform, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sortingOrder = SortingOrder; sr.enabled = false;
                if (Frames != null && Frames.Length > 0) sr.sprite = Frames[0];
                var m = new Moth { Sr = sr, F = new float[6], P = new float[6] };
                for (int k = 0; k < 6; k++) { m.F[k] = U(0.25f, 1.6f) * (k < 3 ? 1f : 1.3f); m.P[k] = U(0f, 6.28f); }
                m.NextRest = Time.time + U(6f, 14f); m.Hz = U(13f, 18f);
                moths[i] = m;
            }
        }

        /// <summary>Who has stood still near the swarm for long enough (their boots), and the startle when one of them moves.</summary>
        void WatchChildren(float now, float dt)
        {
            if ((kids == null || kids.Length == 0) && now - kidsLookedAt > 2f)
            {
                kidsLookedAt = now;
                kids = FindObjectsByType<PlatformerController>();
                kidAnchor = new Vector2[kids.Length]; kidStill = new float[kids.Length];
                for (int i = 0; i < kids.Length; i++) kidAnchor[i] = kids[i].Position;
            }
            bool wasDown = bootCount > 0;
            bootCount = 0;
            bool startled = false;
            for (int i = 0; kids != null && i < kids.Length; i++)
            {
                var k = kids[i];
                if (k == null || !k.isActiveAndEnabled) { if (kidStill != null && i < kidStill.Length) kidStill[i] = 0f; continue; }
                Vector2 p = k.Position;
                // a drawing walked away from its body (the stair, the way home) has no boots here to settle on
                bool moved = (p - kidAnchor[i]).sqrMagnitude > MoveTolerance * MoveTolerance || !k.Contacts.Grounded || k.DrawOverride != null;
                if (moved)
                {
                    if (wasDown && kidStill[i] > StillAfter && Mathf.Abs(p.x - Centre.x) < Reach + 1f) startled = true;
                    kidAnchor[i] = p; kidStill[i] = 0f;
                }
                else kidStill[i] += dt;
                float need = StreetExpression.Resting ? StillAfter * 0.45f : StillAfter;
                if (kidStill[i] > need && Mathf.Abs(p.x - Centre.x) < Reach && bootCount < boots.Length) boots[bootCount++] = p;
            }
            if (startled)
            {   // the first step: every moth lifts off, up and away from the boots, then wanders home
                scatterUntil = now + 1.4f; calmAt = scatterUntil + 2.5f; bootCount = 0;
                foreach (var m in moths)
                {
                    float side = m.At.x >= Centre.x ? 1f : -1f;
                    m.Flee = m.At + new Vector2(side * U(0.4f, 1.1f), U(0.8f, 1.5f));
                    m.RestUntil = 0f; m.NextRest = scatterUntil + U(4f, 9f); m.PerchAtBoots = false;
                }
            }
            if (now < calmAt) bootCount = 0;                                  // not straight back down after a fright
            gather = Mathf.MoveTowards(gather, bootCount > 0 ? 1f : 0f, dt * (bootCount > 0 ? 0.3f : 0.6f));   // a quiet drift down
            if (gather > 0.85f) Ochrebound.Game.Menu.FieldLedger.Witness("moths");
        }

        void Update()
        {
            if (!Application.isPlaying || moths == null || Frames == null || Frames.Length < 2) return;
            if (VistaOverlookZone.Instance != null && VistaOverlookZone.Instance.OnParapet)
            {
                for (int i = 0; i < moths.Length; i++) if (moths[i].Sr != null) moths[i].Sr.enabled = false;
                return;
            }
            float now = Time.time, t = now - t0, dt = Time.deltaTime;
            if (dt > 0f) WatchChildren(now, dt);
            float appear = Mathf.Clamp01((t - AppearAfter) / 1.5f);
            bool fleeing = now < scatterUntil;
            for (int i = 0; i < moths.Length; i++)
            {
                var m = moths[i];
                if (appear <= 0f) { m.Sr.enabled = false; continue; }
                // home: the swarm's own air, drawn down to a still child's boots as gather rises (each moth to one pair)
                Vector2 boot = bootCount > 0 ? boots[i % bootCount] + new Vector2(0f, 0.16f) : Centre;
                Vector2 home = Vector2.Lerp(Centre, boot, gather);
                Vector2 box = Vector2.Lerp(Box, new Vector2(0.55f, 0.24f), gather);
                Vector2 target;
                bool resting = !fleeing && now < m.RestUntil;
                if (m.PerchAtBoots && gather < 0.5f) { resting = false; m.RestUntil = 0f; m.PerchAtBoots = false; }   // the boots left
                if (!fleeing && !resting && now >= m.NextRest)
                {
                    if (gather > 0.85f)
                    {   // down on the paving by the boots, wings folded, for longer
                        m.RestUntil = now + U(2.5f, 6f); m.NextRest = m.RestUntil + U(1.5f, 4f);
                        m.Perch = boots[i % Mathf.Max(1, bootCount)] + new Vector2(U(-0.28f, 0.28f), U(0f, 0.03f)); m.PerchAtBoots = true;
                    }
                    else
                    {   // settle on the frame for a moment
                        m.RestUntil = now + U(1.5f, 4f); m.NextRest = m.RestUntil + U(6f, 14f);
                        m.Perch = Centre + new Vector2(U(-Box.x, Box.x) * 0.5f, U(-Box.y, Box.y) * 0.5f); m.PerchAtBoots = false;
                    }
                    resting = true;
                }
                if (fleeing) target = m.Flee;
                else if (resting) target = m.Perch;
                else
                {
                    float x = 0f, y = 0f;
                    for (int k = 0; k < 3; k++) { x += Mathf.Sin(t * m.F[k] + m.P[k]) / 3f; y += Mathf.Sin(t * m.F[k + 3] + m.P[k + 3]) / 3f; }
                    target = home + new Vector2(x * box.x * 0.5f, y * box.y * 0.5f);
                }
                m.At = Vector2.Lerp(m.At == Vector2.zero ? target : m.At, target, dt * (fleeing ? 5f : resting ? 3f : 6f));
                var tr = m.Sr.transform;
                tr.position = new Vector3(m.At.x, m.At.y, 0f);
                m.FlapPhase += dt * (resting ? 0.6f : fleeing ? m.Hz * 1.4f : m.Hz);
                int f = resting ? (Mathf.Sin(m.FlapPhase * 6.28f) > 0.85f ? 0 : 1) : (Mathf.FloorToInt(m.FlapPhase * 2f) % 2);
                m.Sr.sprite = Frames[f];
                float w = Mathf.Max(0.001f, Frames[0].bounds.size.x);
                tr.localScale = Vector3.one * (Span / w);
                m.Sr.color = new Color(1f, 1f, 1f, 0.92f * appear);
                int ord = gather > 0.5f ? BootsOrder : SortingOrder;            // the Door's air, or the paving by the boots
                if (m.Sr.sortingOrder != ord) m.Sr.sortingOrder = ord;
                m.Sr.enabled = true;
            }
        }
    }
}
