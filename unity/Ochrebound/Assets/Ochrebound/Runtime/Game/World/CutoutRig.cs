using System;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// One 2D skeleton shared by every background inhabitant (owner's Painterly 2D Environment Revamp: townsfolk,
    /// rooftop runners and the colossus are pure 2D skeletal figures; only Ishia, Kai and the doors come from 3D). Bones
    /// are transforms with painted parts on them (tools/art/figure_painter.py); a pose is eleven angles and a hip
    /// height, so skins share every motion. Angles are degrees, counter-clockwise: for a figure facing right, a positive
    /// thigh or upper-arm angle swings it forward, a negative shin bends the knee, a positive forearm bends the elbow.
    /// Optional stepping (Stepped frames per second) gives distant figures the brief's low-fps flipbook cadence.
    /// </summary>
    public sealed class CutoutRig : MonoBehaviour
    {
        public Transform Hips, Torso, Head, ArmFarUp, ArmFarLo, ArmNearUp, ArmNearLo, LegFarUp, LegFarLo, LegNearUp, LegNearLo;
        public Transform Prop;
        public float Stepped;                 // 0: smooth; otherwise poses update this many times a second
        Vector3 hipsBase;
        bool init;
        float stepClock = -1f;
        Pose shown;

        [Serializable]
        public struct Pose
        {
            public float HipsY, HipsX, Torso, Head, ArmFU, ArmFL, ArmNU, ArmNL, LegFU, LegFL, LegNU, LegNL;

            public static Pose Lerp(in Pose a, in Pose b, float t)
            {
                return new Pose
                {
                    HipsY = Mathf.Lerp(a.HipsY, b.HipsY, t), HipsX = Mathf.Lerp(a.HipsX, b.HipsX, t),
                    Torso = Mathf.Lerp(a.Torso, b.Torso, t), Head = Mathf.Lerp(a.Head, b.Head, t),
                    ArmFU = Mathf.Lerp(a.ArmFU, b.ArmFU, t), ArmFL = Mathf.Lerp(a.ArmFL, b.ArmFL, t),
                    ArmNU = Mathf.Lerp(a.ArmNU, b.ArmNU, t), ArmNL = Mathf.Lerp(a.ArmNL, b.ArmNL, t),
                    LegFU = Mathf.Lerp(a.LegFU, b.LegFU, t), LegFL = Mathf.Lerp(a.LegFL, b.LegFL, t),
                    LegNU = Mathf.Lerp(a.LegNU, b.LegNU, t), LegNL = Mathf.Lerp(a.LegNL, b.LegNL, t),
                };
            }

            public static Pose operator +(Pose a, Pose b) => new Pose
            {
                HipsY = a.HipsY + b.HipsY, HipsX = a.HipsX + b.HipsX, Torso = a.Torso + b.Torso, Head = a.Head + b.Head,
                ArmFU = a.ArmFU + b.ArmFU, ArmFL = a.ArmFL + b.ArmFL, ArmNU = a.ArmNU + b.ArmNU, ArmNL = a.ArmNL + b.ArmNL,
                LegFU = a.LegFU + b.LegFU, LegFL = a.LegFL + b.LegFL, LegNU = a.LegNU + b.LegNU, LegNL = a.LegNL + b.LegNL,
            };
        }

        /// <summary>A walk at phase 0..1: thighs swing, the knee folds through the swing, arms counter-swing, the hips dip at
        /// each contact. Feet travel 2 x step per cycle, so the caller moves the body by StrideLength() per cycle.</summary>
        public static Pose Walk(float phase, float thigh = 22f, float knee = 38f, float arm = 15f, float bob = 0.022f)
        {
            float s = Mathf.Sin(phase * Mathf.PI * 2f), c = Mathf.Cos(phase * Mathf.PI * 2f);
            return new Pose
            {
                LegNU = thigh * s, LegFU = -thigh * s,
                LegNL = -knee * Mathf.Max(0f, c) - 4f, LegFL = -knee * Mathf.Max(0f, -c) - 4f,
                ArmNU = -arm * s, ArmFU = arm * s, ArmNL = 12f + 6f * Mathf.Max(0f, -s), ArmFL = 12f + 6f * Mathf.Max(0f, s),
                HipsY = -bob * Mathf.Cos(phase * Mathf.PI * 4f) - bob, Torso = -2f,
            };
        }

        public static float StrideLength(float thigh = 22f, float legLength = 0.44f) => 4f * legLength * Mathf.Sin(thigh * Mathf.Deg2Rad);

        public bool FacingRight
        {
            get => transform.localScale.x >= 0f;
            set { var s = transform.localScale; s.x = Mathf.Abs(s.x) * (value ? 1f : -1f); transform.localScale = s; }
        }

        void Init()
        {
            if (init || Hips == null) return;
            hipsBase = Hips.localPosition; init = true;
        }

        public void Apply(in Pose p)
        {
            Init();
            if (!init) return;
            if (Stepped > 0f)
            {
                float step = 1f / Stepped;
                if (stepClock >= 0f && Time.time - stepClock < step) return;
                stepClock = Time.time;
            }
            shown = p;
            Hips.localPosition = hipsBase + new Vector3(p.HipsX, p.HipsY, 0f);
            Set(Torso, p.Torso); Set(Head, p.Head);
            Set(ArmFarUp, p.ArmFU); Set(ArmFarLo, p.ArmFL); Set(ArmNearUp, p.ArmNU); Set(ArmNearLo, p.ArmNL);
            Set(LegFarUp, p.LegFU); Set(LegFarLo, p.LegFL); Set(LegNearUp, p.LegNU); Set(LegNearLo, p.LegNL);
        }

        public Pose Shown => shown;

        static void Set(Transform t, float deg) { if (t != null) t.localRotation = Quaternion.Euler(0f, 0f, deg); }

        /// <summary>World position of a foot (the shin bone's lower end), for dust and contact.</summary>
        public Vector3 Foot(bool near, float shin = 0.45f)
        {
            var lo = near ? LegNearLo : LegFarLo;
            return lo != null ? lo.TransformPoint(new Vector3(0f, -shin, 0f)) : transform.position;
        }
    }
}
