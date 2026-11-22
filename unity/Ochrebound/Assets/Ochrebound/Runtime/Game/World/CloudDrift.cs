using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>Clouds crossing the sky on the wind, slowly, and coming round again past the far end of the town.</summary>
    public sealed class CloudDrift : MonoBehaviour
    {
        public float Speed = 0.12f, MinX = -20f, MaxX = 130f;
        void Update()
        {
            var p = transform.localPosition; p.x += Speed * Time.deltaTime;
            if (p.x > MaxX) p.x = MinX;
            transform.localPosition = p;
        }
    }
}
