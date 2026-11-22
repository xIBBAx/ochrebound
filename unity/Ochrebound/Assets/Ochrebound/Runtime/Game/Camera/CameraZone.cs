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
        /// <summary>The authored shot's target. It leans toward the traveller (half their offset from the door, capped) and
        /// a little ahead of where they face, so the door, the face and the way on all stay in frame (OB-12: the fixed shot
        /// centred the door and left the traveller at the edge, under the notice).</summary>
        public Transform Target;
        public Vector2 FramePoint;
        public float Follow = 0.5f, MaxOffset = 1.3f, Lead = 0.4f;
        float lead;

        void Start() { if (Shot != null) Shot.SetActive(false); }

        void LateUpdate()
        {
            if (Body == null || Shot == null) return;
            var p = Body.Position;
            var r = Area;
            if (Inside) r = new Rect(r.x - ExitMargin, r.y - ExitMargin, r.width + 2 * ExitMargin, r.height + 2 * ExitMargin);
            bool now = r.Contains(p);
            if (now != Inside) { Inside = now; Shot.SetActive(now); }
            if (Target != null)
            {
                float facing = Body.Model != null ? Body.Model.Facing : 1;
                lead = Mathf.MoveTowards(lead, facing * Lead, Time.deltaTime * 0.8f);
                float dx = Mathf.Clamp((p.x - FramePoint.x) * Follow + lead, -MaxOffset, MaxOffset);
                Target.position = new Vector3(FramePoint.x + dx, FramePoint.y, 0f);
            }
        }
    }
}
