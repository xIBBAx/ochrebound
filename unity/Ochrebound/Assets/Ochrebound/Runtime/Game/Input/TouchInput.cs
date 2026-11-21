namespace Ochrebound.Game
{
    /// <summary>What the on-screen touch controls are pressing this frame (TouchControls writes it, the player's input
    /// and the menus read it).</summary>
    public static class TouchInput
    {
        public static bool Active;
        public static float X;
        public static bool JumpHeld, JumpPressed, Crouch, InteractPressed, PausePressed;
        public static void ClearPresses() { JumpPressed = false; InteractPressed = false; PausePressed = false; }
    }
}
