using UnityEngine;

namespace Ochrebound.Game.World
{
    /// <summary>
    /// Frozen in amber (owner, 28 Nov 2026): when the player pauses, the whole world stops on that instant and carries on
    /// from exactly there. The world already runs on game time (LiveClock, physics, particles, the directors), which the
    /// pause stops (MenuRoot: time scale 0). Two things did not: shaders reading Unity's _Time (which never stops) and the
    /// giants' VideoPlayers (their own clock). So:
    ///   * _OchreWorldTime is the world's shader clock (LiveClock.Time, pushed every frame by GlobalWindField); GiantLit and
    ///     GodRay read it instead of _Time.
    ///   * Every GiantActor holds its playing clip on its current frame while Paused and plays the same clip on from that
    ///     frame afterwards (no stop, no rewind, no new request).
    /// Only the pause pages, the Contextual Drift and the muffled music run in unscaled time.
    /// </summary>
    public static class WorldPauseClock
    {
        public static readonly int WorldTimeId = Shader.PropertyToID("_OchreWorldTime");
        /// <summary>The world is paused (the menu froze game time).</summary>
        public static bool Paused => Application.isPlaying && Time.timeScale <= 0f;
        public static void Push(float t) => Shader.SetGlobalFloat(WorldTimeId, t);
    }
}
