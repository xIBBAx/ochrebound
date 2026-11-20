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

        public static Vector2 At(Vector2 p)
        {
            if (Instance == null) return Vector2.zero;
            var v = Instance.Field.Sample(new Vec2(p.x, p.y), Instance.SimTime);
            return new Vector2(v.X, v.Y);
        }
    }
}
