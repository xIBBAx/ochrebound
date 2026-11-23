using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Keeps a light at a fixed world offset from a target (the heroes' rim light stays on the sun's side
    /// whichever way she faces, which a child transform would mirror).</summary>
    public sealed class LightFollow : MonoBehaviour
    {
        public Transform Target;
        public Vector2 Offset;

        void LateUpdate()
        {
            if (Target == null) return;
            var p = Target.position;
            transform.position = new Vector3(p.x + Offset.x, p.y + Offset.y, transform.position.z);
        }
    }
}
