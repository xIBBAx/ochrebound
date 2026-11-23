using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// One sun for the whole frame (owner's Painterly 2D Environment Revamp, "shared scene lighting controller"): the
    /// lighting bible's numbers (art/spec/world/lighting_bible.json, copied in by the scene builder) drive the Global
    /// ambient light (blend style 0), the Global sun light (blend style 2, Multiply with Mask R: the painted world reads
    /// its sun term from its mask, Ishia and Kai have no mask and stand fully in the sun), the heroes' warm rim light,
    /// and the shader globals the sun shafts and the giants' haze read. Ishia and Kai are baked sprites, so URP's 2D
    /// lights already reach them: no camera stacking is needed to keep the heroes and the world under one light.
    /// Applies once (and again when a value changes in the inspector); nothing runs per frame.
    /// </summary>
    [ExecuteAlways]
    public sealed class SceneLighting : MonoBehaviour
    {
        public Light2D Ambient, Sun, Rim;
        public Color AmbientColor = new Color(0.50f, 0.52f, 0.76f);
        public Color SunColor = new Color(0.60f, 0.47f, 0.20f);
        public Color RimColor = new Color(1f, 0.80f, 0.52f);
        public Color HazeColor = new Color(0.95f, 0.87f, 0.76f);
        public Vector3 SunDirection = new Vector3(-0.655f, 0.459f, 0.6f);   // toward the sun: x right, y up, z to camera
        [Range(0, 2)] public float SunStrength = 1f, AmbientStrength = 1f;
        [Range(0, 2)] public float RimStrength = 0.55f;

        static readonly int SunId = Shader.PropertyToID("_OchreSunColor");
        static readonly int SunDirId = Shader.PropertyToID("_OchreSunDir");
        static readonly int HazeId = Shader.PropertyToID("_OchreHazeColor");
        static readonly int RimId = Shader.PropertyToID("_OchreRimColor");

        public static SceneLighting Instance { get; private set; }

        void OnEnable() { Instance = this; Apply(); }
        void OnValidate() { Apply(); }
        void OnDisable() { if (Instance == this) Instance = null; }

        /// <summary>Screen-space direction the light travels in (down and to the right): for the sun shafts.</summary>
        public Vector2 ShaftDirection => new Vector2(-SunDirection.x, -SunDirection.y).normalized;

        public void Apply()
        {
            if (Ambient != null) { Ambient.color = AmbientColor; Ambient.intensity = AmbientStrength; }
            if (Sun != null) { Sun.color = SunColor; Sun.intensity = SunStrength; }
            if (Rim != null) { Rim.color = RimColor; Rim.intensity = RimStrength; }
            var d = SunDirection.normalized;
            Shader.SetGlobalVector(SunDirId, new Vector4(d.x, d.y, d.z, 0f));
            Shader.SetGlobalColor(SunId, SunColor * SunStrength);
            Shader.SetGlobalColor(HazeId, HazeColor);
            Shader.SetGlobalColor(RimId, RimColor);
        }
    }
}
