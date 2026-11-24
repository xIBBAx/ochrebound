using System;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A big person of the cruel upper city: the King, the Queen, or the ugly Titan behind the mountains (owner, 24 Nov
    /// 2026: "their default action is helping their own city's people, then they look at us and laugh, then back to
    /// their place, shaped differently, helping again; the same thing must not happen again and again"). Every loop is
    /// a painted Google Flow clip that starts and ends on the same drawing (tools/art/giants.py flip3), so any loop can
    /// follow any other with no pop. Loops are 12 fps keys; GiantLit blends each key into the next along its optical
    /// flow (_FlowTex), so the motion is continuous at any frame rate. <see cref="GiantDirector"/> chooses what comes
    /// next and whom to look at; this component plays it, turns the upper body toward the live target (the parapet and
    /// what the stone hides never move) and, for the Titan, lifts the veil of far air when it laughs.
    /// </summary>
    [ExecuteAlways]
    public sealed class GiantActor : MonoBehaviour
    {
        [Serializable]
        public sealed class Loop
        {
            public string Key;
            public bool Laugh;
            public Sprite[] Keys;
            public Texture2D[] Flows;
            public Vector2 FlowScale;      // uv per unit of encoded flow (the book's ±max px over the texture size)
            public Vector3 LocalPos;       // where this loop's box sits on the plane
            public Vector2 NeckUV;         // the upper body turns about this point...
            public float DeckV;            // ...above this line (the parapet: below it the stone hides him)
            public float Aspect;           // texture width / height
            public Texture2D Relief;       // the Titan: Depth Anything V2 relief at the key's size (near = 1)
        }

        public enum Phase { Help, Notice, Laugh, Settle }

        public string DisplayName = "Giant";
        public bool Titan;
        public Loop[] Loops;
        public float KeyFps = 12f;
        [Header("Titan veil (far air) when not laughing")]
        // hidden, the valley mist is closed over it (nothing of it shows: a 20 % "barely there" face read as a ghost
        // printed over the mountains in every walk frame, 24 Nov); laughing, the mist parts and it stands solid
        public float VeilHidden = 0.35f;
        [Tooltip("The Titan's waist of mist, in its texture's uv height (from, to)")] public Vector2 MistWaist = new Vector2(0.0f, 0.17f);   // below the chin: the laughing mouth stays clear

        [NonSerialized] public Phase State = Phase.Help;
        [NonSerialized] public int Current, LastHelp = -1, LastLaugh = -1;
        [NonSerialized] public float LoopStart, NoticeAt, LaughAt = -999f;   // LaughAt: when the current (or last) laugh began
        [NonSerialized] public Transform Target;
        [NonSerialized] public float Look, LookVel, Lean, LeanVel, Visible;

        SpriteRenderer sr;
        MaterialPropertyBlock mpb;
        static readonly int NextId = Shader.PropertyToID("_NextTex"), FlowId = Shader.PropertyToID("_FlowTex"),
            BlendId = Shader.PropertyToID("_Blend"), FlowScaleId = Shader.PropertyToID("_FlowScale"),
            PivotId = Shader.PropertyToID("_LookPivot"), AngleId = Shader.PropertyToID("_LookAngle"),
            ShiftId = Shader.PropertyToID("_LookShift"), DeckId = Shader.PropertyToID("_LookDeck"),
            AspectId = Shader.PropertyToID("_LookAspect"), VeilId = Shader.PropertyToID("_Veil"), ColorId = Shader.PropertyToID("_Color"),
            ReliefTexId = Shader.PropertyToID("_ReliefTex"), ReliefId = Shader.PropertyToID("_Relief"), ReliefShiftId = Shader.PropertyToID("_ReliefShift"),
            ReliefTexelId = Shader.PropertyToID("_ReliefTexel"), RimId = Shader.PropertyToID("_Rim"), BreathId = Shader.PropertyToID("_Breath"),
            SolidId = Shader.PropertyToID("_Solid"), RevealId = Shader.PropertyToID("_Reveal"), MistEdgeId = Shader.PropertyToID("_MistEdge");

        void OnEnable() { sr = GetComponent<SpriteRenderer>(); mpb ??= new MaterialPropertyBlock(); }

        public float Duration(int i) => Loops != null && i >= 0 && i < Loops.Length && Loops[i].Keys != null ? Loops[i].Keys.Length / KeyFps : 1f;
        public bool IsLaugh(int i) => Loops != null && i >= 0 && i < Loops.Length && Loops[i].Laugh;

        /// <summary>The point the giant looks from (its neck), in world space, for aiming at a target.</summary>
        public Vector3 NeckWorld()
        {
            if (sr == null) OnEnable();
            if (sr == null || sr.sprite == null) return transform.position;
            var b = sr.sprite.bounds; var l = Loops[Mathf.Clamp(Current, 0, Loops.Length - 1)];
            return transform.TransformPoint(new Vector3(b.min.x + l.NeckUV.x * b.size.x, b.min.y + l.NeckUV.y * b.size.y, 0f));
        }

        public bool OnScreen(Camera cam)
        {
            if (sr == null) OnEnable();
            if (cam == null || sr == null || sr.sprite == null) return false;
            var b = sr.bounds; float h = cam.orthographicSize, w = h * cam.aspect; var c = cam.transform.position;
            return b.max.x > c.x - w * 0.85f && b.min.x < c.x + w * 0.85f && b.max.y > c.y - h && b.min.y < c.y + h;
        }

        public void ResetState()
        {
            State = Phase.Help; Current = 0; LastHelp = 0; LastLaugh = -1; LoopStart = 0f; NoticeAt = 0f; LaughAt = -999f; Target = null;
            Look = LookVel = Lean = LeanVel = 0f; Visible = 0f;
            Show(0f);
        }

        static float Spring(float x, ref float v, float to, float dt, float omega)
        {   // critically damped: no overshoot, no snap, whatever the frame time
            float f = 1f + 2f * dt * omega, oo = omega * omega, hoo = dt * oo, hhoo = dt * hoo;
            float det = 1f / (f + hhoo);
            float x2 = (f * x + dt * v + hhoo * to) * det;
            v = (v + hoo * (to - x)) * det;
            return x2;
        }

        /// <summary>Advance the look (and the Titan's veil) toward where the state wants them.</summary>
        public void StepLook(float t, float dt)
        {
            float wantLook = 0f, wantLean = 0f;
            bool engaged = (State == Phase.Notice && t >= NoticeAt) || State == Phase.Laugh;
            if (engaged && Target != null)
            {
                var n = NeckWorld(); var p = Target.position;
                float dx = p.x - n.x, dy = p.y - n.y;
                float side = Mathf.Clamp(dx / 7f, -1f, 1f);
                wantLook = -side * (Titan ? 0.07f : 0.11f) + (dy < 0f ? 0.02f * Mathf.Sign(-side == 0 ? 1 : -side) : 0f);
                wantLean = side;
            }
            Look = Spring(Look, ref LookVel, wantLook, dt, engaged ? 3.2f : 1.6f);
            Lean = Spring(Lean, ref LeanVel, wantLean, dt, engaged ? 3.2f : 1.6f);
            if (Titan)
            {
                float vt = State == Phase.Laugh || (State == Phase.Notice && t >= NoticeAt) ? 1f : 0f;
                // "all of a sudden visible": the air clears fast when it laughs, closes back slowly after
                Visible = Mathf.MoveTowards(Visible, vt, dt * (vt > Visible ? 1.6f : 0.3f));
            }
        }

        /// <summary>Show the drawing for time t (the loop clock is kept by the director).</summary>
        public void Show(float t)
        {
            if (sr == null) OnEnable();
            if (sr == null || Loops == null || Loops.Length == 0) return;
            var l = Loops[Mathf.Clamp(Current, 0, Loops.Length - 1)];
            if (l.Keys == null || l.Keys.Length == 0) return;
            if (transform.localPosition != l.LocalPos) transform.localPosition = l.LocalPos;
            float f = Mathf.Max(0f, (t - LoopStart) * KeyFps);
            int n = l.Keys.Length, i = Mathf.Clamp(Mathf.FloorToInt(f), 0, n - 1);
            float blend = Mathf.Clamp01(f - i);
            if (sr.sprite != l.Keys[i]) sr.sprite = l.Keys[i];
            sr.GetPropertyBlock(mpb);
            var next = l.Keys[(i + 1) % n];
            if (next != null) mpb.SetTexture(NextId, next.texture);
            if (l.Flows != null && i < l.Flows.Length && l.Flows[i] != null) { mpb.SetTexture(FlowId, l.Flows[i]); mpb.SetFloat(BlendId, blend); }
            else mpb.SetFloat(BlendId, 0f);
            mpb.SetVector(FlowScaleId, new Vector4(l.FlowScale.x, l.FlowScale.y, 0f, 0f));
            mpb.SetVector(PivotId, new Vector4(l.NeckUV.x, l.NeckUV.y, 0f, 0f));
            mpb.SetFloat(AngleId, Look);
            mpb.SetVector(ShiftId, new Vector4(Lean * 0.022f, -Mathf.Abs(Lean) * 0.012f, 0f, 0f));
            mpb.SetFloat(DeckId, l.DeckV);
            mpb.SetFloat(AspectId, l.Aspect > 0f ? l.Aspect : 1f);
            if (Titan && l.Relief != null)
            {
                var cam = Camera.main;
                float shift = cam != null ? Mathf.Clamp((cam.transform.position.x - NeckWorld().x) / 12f, -1f, 1f) : 0f;
                mpb.SetTexture(ReliefTexId, l.Relief);
                mpb.SetFloat(ReliefId, 0.006f); mpb.SetFloat(ReliefShiftId, shift);
                mpb.SetVector(ReliefTexelId, new Vector4(2f / l.Relief.width, 2f / l.Relief.height, 0f, 0f));
                mpb.SetFloat(RimId, 0.55f); mpb.SetFloat(BreathId, 0.012f);
            }
            mpb.SetFloat(SolidId, 1f);
            if (Titan)
            {
                float v = Visible * Visible * (3f - 2f * Visible);
                mpb.SetFloat(VeilId, Mathf.Lerp(VeilHidden, 0.04f, v));
                mpb.SetFloat(RevealId, v);
                mpb.SetVector(MistEdgeId, new Vector4(MistWaist.x, MistWaist.y, 0f, 0f));
                mpb.SetColor(ColorId, Color.white);
            }
            sr.SetPropertyBlock(mpb);
        }
    }
}
