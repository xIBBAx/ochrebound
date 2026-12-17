using Ochrebound.Core.Performance;
using Ochrebound.Game.Performance;
using Ochrebound.Game.Rendering;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// A real object standing in the painted street (2 Dec 2026; a CC0 model from Poly Haven, see Models3D/CREDITS.json,
    /// drawn by Ochrebound/StreetModel). The street camera is orthographic, so on its own a model would show one face
    /// whatever the children did. Here it turns as a real object does past a moving eye: an object right of the eye shows
    /// its left side, one below the eye shows its top. The turn is the angle the eye would see it at from EyeDistance, so
    /// the painting's own near-side-on view is kept at the centre and the parallax is real at the edges of the frame.
    /// Heavy models (MinTier) step out on the tiers that cannot afford them, and come back when the tier rises.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StreetModel3D : MonoBehaviour
    {
        [Tooltip("The model's own turn (deg) at the centre of the frame")] public float BaseYaw;
        [Tooltip("How far the eye stands from the street (m): the farther, the gentler the turn")] public float EyeDistance = 14f;
        [Tooltip("The eye's height over the model's foot (m): how much of its top shows")] public float EyeHeight = 1.6f;
        [Tooltip("Largest turn either way (deg)")] public float MaxYaw = 26f;
        [Tooltip("Largest look down onto its top (deg)")] public float MaxPitch = 10f;
        [Tooltip("Lowest tier that draws it (polycount)")] public QualityTier MinTier = QualityTier.Eco;
        [Tooltip("Its rotation as imported (the file's own axes)")] public Quaternion Import = Quaternion.identity;

        Renderer[] parts;
        bool shown = true;

#if UNITY_WEBGL && !UNITY_EDITOR
        // The first model enters view only after the children leave the presshouse.
        // Link the street's three-light pass under the opening drawing, once per player.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void WarmStreetLighting()
        {
            var shader = Shader.Find("Ochrebound/StreetModel");
            if (shader == null || !shader.isSupported) return;

            var programs = new ShaderVariantCollection();
            programs.Add(new ShaderVariantCollection.ShaderVariant(shader,
                UnityEngine.Rendering.PassType.ScriptableRenderPipeline,
                "USE_SHAPE_LIGHT_TYPE_0", "USE_SHAPE_LIGHT_TYPE_2", "USE_SHAPE_LIGHT_TYPE_3"));
            programs.WarmUp();
            Destroy(programs);
        }
#endif

        void Awake() { parts = GetComponentsInChildren<Renderer>(true); }

        void OnEnable() { PerformanceGovernor.Changed += ApplyTier; ApplyTier(); }
        void OnDisable() { PerformanceGovernor.Changed -= ApplyTier; }
        void OnDestroy() { if (parts != null) foreach (var r in parts) RenderHolds.Set(this, r, false); }

        void ApplyTier()
        {
            bool want = PerformanceGovernor.ActiveTier >= MinTier;
            if (want == shown) return;
            shown = want;
            // a hold of its own (Rendering.RenderHolds): the High Parapet holds the street's renderers too, and the model is
            // drawn only when neither does, whichever lets go first
            foreach (var r in parts) RenderHolds.Set(this, r, !want);
        }

        void LateUpdate()
        {
            if (!shown) return;
            var cam = Camera.main;
            if (cam != null) Face(cam.transform.position);
        }

        /// <summary>Turn to the angle an eye at <paramref name="e"/> sees it from (also for edit-mode stills).</summary>
        public void Face(Vector3 e)
        {
            Vector3 p = transform.position;
            float yaw = Mathf.Clamp(-Mathf.Atan2(p.x - e.x, EyeDistance) * Mathf.Rad2Deg, -MaxYaw, MaxYaw);
            float pitch = Mathf.Clamp(Mathf.Atan2(EyeHeight, EyeDistance) * Mathf.Rad2Deg, 0f, MaxPitch);
            // turned about its own upright first, then tipped about the street's axis toward the eye (a negative turn about
            // x brings the top toward the camera; Euler(pitch, yaw) tipped it away, and in the model's frame, so a turned
            // model leaned sideways: 2 Dec stills, the lemons hidden under the basket's front rim)
            transform.localRotation = Quaternion.Euler(-pitch, 0f, 0f) * Quaternion.Euler(0f, BaseYaw + yaw, 0f) * Import;
        }
    }
}
