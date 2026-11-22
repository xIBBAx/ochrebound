using UnityEngine;

namespace Ochrebound.Game.Audio
{
    public enum Bus { Ambience, World, Interface }

    /// <summary>
    /// Three volume buses the Settings menu drives: the town's beds and places (Ambience), footsteps, props and doors
    /// (World), menus (Interface). Master is the listener volume. A cinematic fades only the sound of the world
    /// (CinematicFade), never the menus, and never the player's own volume choice.
    /// </summary>
    public static class AudioBus
    {
        static readonly float[] vol = { 0.8f, 1f, 0.8f };
        public static float CinematicFade = 1f;
        /// <summary>0 while a film plays (FilmPlayer): the game's own sound eases out under it and back after. Pausing the
        /// listener instead left the Windows player silent after a film (22 Nov), so films never touch AudioListener.</summary>
        public static float FilmDuck = 1f;
        public static void Set(Bus b, float v) => vol[(int)b] = Mathf.Clamp01(v);
        public static float Volume(Bus b) => vol[(int)b];
        public static float Gain(Bus b) => vol[(int)b] * (b == Bus.Interface ? 1f : CinematicFade) * FilmDuck;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { CinematicFade = 1f; FilmDuck = 1f; }
    }
}
