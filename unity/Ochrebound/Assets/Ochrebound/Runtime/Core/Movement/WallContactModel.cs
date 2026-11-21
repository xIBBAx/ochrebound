namespace Ochrebound.Core.Movement
{
    public enum WallState { None, Bump, Push, Release }

    /// <summary>
    /// What the body is doing against a wall, for the drawings (engine-free, unit-tested). Physics is untouched: the
    /// controller already stops the body at the wall on the first step. A hit at speed plays the bump (contact,
    /// absorb, brace) and settles into a sustained push while the player keeps pressing; slow arrivals go straight to
    /// the push; letting go or turning away plays the release. Only for walls that reach the chest: a low step is a
    /// thing to jump, not to brace against.
    /// </summary>
    public sealed class WallContactModel
    {
        public float BumpTime = 0.34f, ReleaseTime = 0.25f, BumpSpeed = 2.5f;
        public WallState State { get; private set; }
        public float Clock { get; private set; }
        float lastSpeed;

        /// <param name="towardWall">input along the wall's side: positive = pushing into it</param>
        public WallState Step(bool grounded, bool chestHighWall, float towardWall, float speed, float dt)
        {
            Clock += dt;
            bool pressing = grounded && chestHighWall && towardWall > 0.1f;
            switch (State)
            {
                case WallState.None:
                    if (pressing) Enter(lastSpeed > BumpSpeed ? WallState.Bump : WallState.Push);
                    break;
                case WallState.Bump:
                    if (!grounded) Enter(WallState.None);
                    else if (Clock >= BumpTime) Enter(pressing ? WallState.Push : WallState.Release);
                    break;
                case WallState.Push:
                    if (!pressing) Enter(grounded ? WallState.Release : WallState.None);
                    break;
                case WallState.Release:
                    if (pressing) Enter(WallState.Push);
                    else if (Clock >= ReleaseTime || !grounded || speed > 0.6f) Enter(WallState.None);
                    break;
            }
            lastSpeed = speed;
            return State;
        }

        void Enter(WallState s) { State = s; Clock = 0f; }
    }
}
