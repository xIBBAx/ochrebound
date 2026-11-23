using Ochrebound.Game.Audio;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A colossus hauling a monolith across the valley (Painterly revamp, tier 3 scale storytelling). It lives on its own
    /// plane sandwiched between the far citadel and the mid aqueduct, so the aqueduct's arches cut across its legs while
    /// its shoulders rise over the roofs; Shaders/GiantHaze veils its lower body in golden mist and backlights its upper
    /// silhouette. It walks slowly and heavily (one stride in several seconds), and every footfall reaches across the
    /// planes: a backlit dust plume at the foot, a dust skid behind the monolith, a faint low rumble, the market's hanging
    /// cloths stirring (WindSway.Nudge) and a micro-shake of the camera so small it is felt more than seen (none at all
    /// with Reduced motion). At the end of the valley it dissolves into the haze and walks in again from the other side.
    /// </summary>
    public sealed class GiantStride : MonoBehaviour
    {
        public CutoutRig Rig;
        public float MinX = -6f, MaxX = 70f;     // local to its plane
        public float Cycle = 5.6f;               // seconds per two strides
        public float StrideScale = 1f;           // the rig is drawn this many times life size
        public Transform Monolith;
        public Transform Rope;                   // a stretched sprite from the near hand to the block
        public float RopeLength = 3.2f;
        public ParticleSystem Dust;
        public SoundBank Bank;
        public string StepSound = "giant_step";
        public Transform Listener;
        public float Fade = 3.5f;

        public float Height = 1.7f;              // the rig's height in its own units (times its scale = world height)
        float phase, lastPhase, alpha = 1f;
        MaterialPropertyBlock mpb;
        static readonly int BaseYId = Shader.PropertyToID("_BaseY"), HeightId = Shader.PropertyToID("_Height");
        bool fadingOut, fadingIn;
        SpriteRenderer[] renderers;
        AudioSource src;
        System.Random rng = new System.Random(5);

        void Start()
        {
            renderers = GetComponentsInChildren<SpriteRenderer>(true);
            src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0f;
        }

        void Update()
        {
            if (Rig == null) return;
            float dt = Time.deltaTime;
            float stride = CutoutRig.StrideLength(17f) * StrideScale;
            float speed = stride / Cycle;
            var p = transform.localPosition;
            p.x += speed * dt;
            lastPhase = phase;
            phase = (phase + dt / Cycle) % 1f;
            var pose = CutoutRig.Walk(phase, 17f, 26f, 6f, 0.03f);
            pose.Torso = -15f;                                 // leaning into the haul
            pose.Head = -7f + 1.5f * Mathf.Sin(phase * Mathf.PI * 4f);
            pose.ArmNU = 58f; pose.ArmNL = 72f;                // both hands on the rope before the chest, the rope back over the shoulder
            pose.ArmFU = 48f; pose.ArmFL = 78f;
            Rig.Apply(pose);
            if (!fadingOut && p.x > MaxX) fadingOut = true;
            if (fadingOut) { alpha -= dt / Fade; if (alpha <= 0f) { alpha = 0f; fadingOut = false; fadingIn = true; p.x = MinX; } }
            else if (fadingIn) { alpha += dt / Fade; if (alpha >= 1f) { alpha = 1f; fadingIn = false; } }
            transform.localPosition = p;
            // the haze shader measures mist and rim along the body: feet and height in the world, every frame
            mpb ??= new MaterialPropertyBlock();
            float baseY = transform.position.y, hWorld = Height * Mathf.Abs(transform.lossyScale.y);
            foreach (var r in renderers)
            {
                var c = r.color; c.a = alpha; r.color = c;
                if (r.transform == Monolith || r.transform == Rope) continue;
                r.GetPropertyBlock(mpb); mpb.SetFloat(BaseYId, baseY); mpb.SetFloat(HeightId, hWorld); r.SetPropertyBlock(mpb);
            }
            // the haul: the monolith skids behind on the rope, the rope stretched from the near hand
            if (Monolith != null)
            {
                var mp = Monolith.localPosition;
                mp.x = Mathf.Min(mp.x, p.x - RopeLength * StrideScale * 0.35f);
                mp.x = Mathf.Max(mp.x, p.x - RopeLength * StrideScale);
                mp.x += speed * dt * 0.85f;
                Monolith.localPosition = mp;
                if (Rope != null && Rig.ArmNearLo != null)
                {
                    var hand = Rig.ArmNearLo.TransformPoint(new Vector3(0f, -0.28f, 0f));
                    var block = Monolith.TransformPoint(new Vector3(0.95f, 1.15f, 0f));
                    Rope.position = (hand + block) * 0.5f;
                    var d = hand - block;
                    Rope.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    float ps = Rope.parent != null ? Mathf.Abs(Rope.parent.lossyScale.x) : 1f;   // the rope sprite is 1 m long
                    var s = Rope.localScale; s.x = d.magnitude / Mathf.Max(1e-4f, ps); Rope.localScale = s;
                }
            }
            // footfalls: the near foot lands at phase 0.25, the far at 0.75
            if (Crossed(0.25f)) Footfall(true);
            if (Crossed(0.75f)) Footfall(false);
        }

        bool Crossed(float at) => lastPhase < at && phase >= at || (lastPhase > phase && (at > lastPhase || at <= phase));

        void Footfall(bool near)
        {
            if (alpha < 0.3f) return;
            if (Dust != null)
            {
                var ep = new ParticleSystem.EmitParams { position = Rig.Foot(near, 0.45f * StrideScale), applyShapeToPosition = true };
                Dust.Emit(ep, 14);
                if (Monolith != null) { ep.position = Monolith.position; Dust.Emit(ep, 6); }
            }
            var cam = Camera.main;
            bool onScreen = cam != null && Mathf.Abs(transform.position.x - cam.transform.position.x) < cam.orthographicSize * 3.2f;
            if (!onScreen) return;
            WindSway.Nudge(0.55f * alpha);
            CameraNudge.Kick(0.006f * alpha, 0.35f);
            if (Bank != null && Bank.Get(StepSound) != null)
            {
                var clip = Bank.Pick(StepSound, rng, out var c);
                // [AMBIENCE-FOCUS-MUTE] if (clip != null && AudioReady.Ready(clip)) src.PlayOneShot(clip, 0.32f * alpha * c.Volume * AudioBus.Gain(Bus.World));
            }
        }
    }
}
