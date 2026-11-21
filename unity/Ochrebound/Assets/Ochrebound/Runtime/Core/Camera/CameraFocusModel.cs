namespace Ochrebound.Core.Camera
{
    /// <summary>
    /// Where the gameplay camera should look, vertically (engine-free, unit-tested).
    ///
    /// Platform snapping (Itay Keren, "Scroll Back: The Theory and Practice of Cameras in Side-Scrollers"):
    /// the vertical anchor is the height of the ground the player last stood on. It only moves when they land
    /// at a new height, drop more than <see cref="FallThreshold"/> below it (so the landing below comes into
    /// view), or rise more than <see cref="RiseThreshold"/> above it. A jump on flat ground (apex 2.35 m) stays
    /// inside both thresholds, so it cannot move the camera at all: no pumping, no bob, and the lens never
    /// changes size during play (the owner's "zoom on jump" report).
    /// </summary>
    public sealed class CameraFocusModel
    {
        public float FallThreshold = 1.4f;   // m below the anchor before the camera follows a drop
        public float RiseThreshold = 3.1f;   // m above the anchor before it follows upward (above a full jump)
        public float Anchor { get; private set; }
        bool init;

        public void Reset(float groundY) { Anchor = groundY; init = true; }

        /// <summary>Feed the body's feet height each frame; returns the anchor (a ground height).</summary>
        public float Step(float feetY, bool grounded)
        {
            if (!init) Reset(feetY);
            if (grounded) Anchor = feetY;
            else if (feetY < Anchor - FallThreshold) Anchor = feetY + FallThreshold;
            else if (feetY > Anchor + RiseThreshold) Anchor = feetY - RiseThreshold;
            return Anchor;
        }
    }
}
