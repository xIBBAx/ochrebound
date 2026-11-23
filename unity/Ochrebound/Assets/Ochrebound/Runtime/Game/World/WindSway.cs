using Ochrebound.Core;
using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Hanging lanterns, banners and plants swing about their pivot from the shared WindField and
    /// the player's wake: a damped spring per object, so each material answers at its own pace (no shared sine).</summary>
    public sealed class WindSway : MonoBehaviour
    {
        public float Stiffness = 14f, Damping = 2.2f, Gain = 2.4f, MaxAngle = 24f;
        float angle, vel;
        float baseAngle;
        static float kick, kickAt = -10f;

        /// <summary>A shove through the air every sway answers by its own weight (a colossus's footfall in the valley).</summary>
        public static void Nudge(float strength) { kick = strength; kickAt = Time.time; }

        void Start() { baseAngle = transform.localEulerAngles.z; }

        void FixedUpdate()
        {
            var w = WindService.Instance;
            float force = 0f;
            if (w != null)
            {
                var p = transform.position;
                Vec2 air = w.Field.Sample(new Vec2(p.x, p.y), w.SimTime);
                force = -air.X * Gain;   // wind toward +x swings the hanging end toward +x (negative z rotation)
            }
            float dt = Time.fixedDeltaTime;
            float since = Time.time - kickAt;
            if (since < 0.6f) force += kick * Gain * 6f * Mathf.Sin(since * 18f) * (1f - since / 0.6f);
            vel += (force - Stiffness * angle - Damping * vel) * dt;
            angle = Mathf.Clamp(angle + vel * dt, -MaxAngle, MaxAngle);
            transform.localRotation = Quaternion.Euler(0, 0, baseAngle + angle);
        }
    }
}
