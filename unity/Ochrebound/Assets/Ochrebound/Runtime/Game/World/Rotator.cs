using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>The water wheel turns with the stream: steady, never synced to anything else.</summary>
    public sealed class Rotator : MonoBehaviour
    {
        public float DegreesPerSecond = -18f;
        void Update() { transform.Rotate(0, 0, DegreesPerSecond * Time.deltaTime); }
    }
}
