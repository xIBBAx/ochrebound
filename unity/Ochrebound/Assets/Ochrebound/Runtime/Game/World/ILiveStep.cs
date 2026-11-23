namespace Ochrebound.Game.World
{
    /// <summary>A living-world component that can be stepped by hand: in play it steps itself from Update/FixedUpdate; an
    /// editor still or a rendered sequence (Editor/LiveCapture) calls LiveStep(t, dt) on every one, in a fixed order, so
    /// the frames show exactly what play shows at those times.</summary>
    public interface ILiveStep
    {
        void LiveStep(float t, float dt);
        /// <summary>Back to the rest state (before a sequence starts).</summary>
        void LiveReset();
    }
}
