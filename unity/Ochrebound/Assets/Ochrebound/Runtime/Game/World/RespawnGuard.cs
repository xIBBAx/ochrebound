using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>A fall into the gorge returns the player to the last checkpoint they passed: no death screen,
    /// no penalty, the town just puts you back on the path.</summary>
    public sealed class RespawnGuard : MonoBehaviour
    {
        public PlatformerController Body;
        public Vector2[] Checkpoints;
        public float KillY = -5.5f;
        public CameraFocus Focus;   // the camera settles on the checkpoint instead of sweeping across the level
        int reached;

        void FixedUpdate()
        {
            if (Body == null || Checkpoints == null || Checkpoints.Length == 0) return;
            var p = Body.Position;
            for (int i = reached + 1; i < Checkpoints.Length; i++) if (p.x >= Checkpoints[i].x && p.y >= Checkpoints[i].y - 0.2f) reached = i;
            if (p.y < KillY)
            {
                Body.Teleport(Checkpoints[reached] + new Vector2(0, 0.05f));
                if (Focus != null) Focus.Snap();
            }
        }
    }
}
