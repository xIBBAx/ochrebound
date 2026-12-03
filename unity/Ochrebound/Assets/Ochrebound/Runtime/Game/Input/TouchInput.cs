namespace Ochrebound.Game
{
    /// <summary>What the on-screen touch controls are pressing this frame (TouchControls writes it, the player's input
    /// and the menus read it).</summary>
    public static class TouchInput
    {
        public static bool Active;
        public static float X;
        public static bool JumpHeld, JumpPressed, InteractPressed, PausePressed, StitchPressed;
        /// <summary>Where the last stitch tap touched the street (world x).</summary>
        public static float StitchX;
        public static void ClearPresses() { JumpPressed = false; InteractPressed = false; PausePressed = false; StitchPressed = false; }
    }
}
