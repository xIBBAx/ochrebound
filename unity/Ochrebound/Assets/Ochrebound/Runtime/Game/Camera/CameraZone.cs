using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// An authored framing zone: while the player stands inside it, its CinemachineCamera is live and the
    /// CinemachineBrain blends to it (and back on exit). The only way the frame may change size or framing
    /// during play; ordinary movement never does. The body has no physics collider (it sweeps boxes), so the
    /// zone tests the body's position directly, with a little hysteresis so standing on the edge cannot
    /// flicker between shots.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class CameraZone : MonoBehaviour
    {
        public PlatformerController Body;
        public GameObject Shot;            // the authored CinemachineCamera (inactive until entered)
        public Rect Area;                  // world metres
        public float ExitMargin = 0.5f;
        public bool Inside { get; private set; }

        void Start() { if (Shot != null) Shot.SetActive(false); }

        void LateUpdate()
        {
            if (Body == null || Shot == null) return;
            var p = Body.Position;
            var r = Area;
            if (Inside) r = new Rect(r.x - ExitMargin, r.y - ExitMargin, r.width + 2 * ExitMargin, r.height + 2 * ExitMargin);
            bool now = r.Contains(p);
            if (now != Inside) { Inside = now; Shot.SetActive(now); }
        }
    }
}
