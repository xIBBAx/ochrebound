using Ochrebound.Core;
using Ochrebound.Core.Wind;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>The scene's single WindField. Everything that moves in the air asks it.</summary>
    [DefaultExecutionOrder(-100)]
    public sealed class WindService : MonoBehaviour
    {
        public static WindService Instance { get; private set; }
        public WindSettings Settings = new WindSettings();
        public WindField Field { get; private set; }
        public double SimTime { get; private set; }

        void Awake()
        {
            Instance = this;
            Field = new WindField(Settings);
        }

        void FixedUpdate()
        {
            SimTime += Time.fixedDeltaTime;
        }

        static readonly int WindId = Shader.PropertyToID("_OchreWind");

        /// <summary>The wind for the GPU sway (Shaders/SpriteLitWind): the field's strength where the camera looks,
        /// relative to the calm base, its direction, and the clock, as one global vector every frame.</summary>
        void Update()
        {
            if (Ochrebound.Game.World.GlobalWindField.Instance != null) return;   // GlobalWindField publishes the unified wind
            var cam = Camera.main;
            var at = cam != null ? (Vector2)cam.transform.position : Vector2.zero;
            var v = Field.Sample(new Vec2(at.x, at.y), SimTime);
            float strength = Mathf.Clamp(v.Length / Mathf.Max(0.1f, Field.S.BaseStrength), 0.2f, 2.2f);
            Shader.SetGlobalVector(WindId, new Vector4(strength, v.X >= 0 ? 1f : -1f, (float)SimTime, 0f));
        }

        public static Vector2 At(Vector2 p)
        {
            if (Ochrebound.Game.World.GlobalWindField.Instance != null) return Ochrebound.Game.World.GlobalWindField.AirAt(p);
            if (Instance == null) return Vector2.zero;
            var v = Instance.Field.Sample(new Vec2(p.x, p.y), Instance.SimTime);
            return new Vector2(v.X, v.Y);
        }
    }
}
