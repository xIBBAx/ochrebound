namespace Ochrebound.Game.World
{
    /// <summary>The one clock the living background reads (Hero Frame actors, ships, birds, flames): game time, or a pinned
    /// time for editor stills, so a capture at t = 0 s and t = 2 s shows exactly what play shows at those moments.</summary>
    public static class LiveClock
    {
        public static float Override = -1f;
        public static float Time => Override >= 0f ? Override : UnityEngine.Time.time;
    }
}
