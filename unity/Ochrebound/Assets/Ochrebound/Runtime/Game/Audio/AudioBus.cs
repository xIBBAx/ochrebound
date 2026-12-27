using UnityEngine;

namespace Ochrebound.Game.Audio
{
    public enum Bus { Ambience, World, Interface }

    /// <summary>The player's gain staging. The picture can ask for a fade without changing either audio preference.</summary>
    public static class AudioBus
    {
        const float Transition = 0.25f;
        const float WorldBloom = 1.33352f; // 2.5 dB
        const float DuckTarget = 0.70795f; // -3 dB
        static readonly float[] vol = { 0.8f, 1f, 0.8f };
        static float music = 1f, effects = 1f, bloom, duck, holdUntil, film = 1f;
        static float wantMusic = 1f, wantEffects = 1f;
        static int frame = -1;
        public static float CinematicFade = 1f;
        public static float FilmDuck = 1f;

        public static void Switches(bool playMusic, bool playEffects, bool snap = false)
        {
            Tick();
            wantMusic = playMusic ? 1f : 0f;
            wantEffects = playEffects ? 1f : 0f;
            if (!snap) return;
            music = wantMusic;
            effects = wantEffects;
            bloom = 1f - wantMusic;
        }

        public static void Set(Bus b, float v) => vol[(int)b] = Mathf.Clamp01(v);
        public static float Volume(Bus b) => vol[(int)b];

        public static float MusicSwitch { get { Tick(); return music; } }
        public static float Music { get { Tick(); return music * film * Mathf.Lerp(1f, DuckTarget, duck); } }
        public static float Effects { get { Tick(); return effects * film; } }
        public static float Bloom { get { Tick(); return Mathf.Lerp(1f, WorldBloom, bloom); } }
        public static float Gain(Bus b) => Volume(b) * Effects *
            (b == Bus.Interface ? 1f : CinematicFade) * (b == Bus.Ambience ? Bloom : 1f);

        public static void DuckMusic(float seconds)
        {
            holdUntil = Mathf.Max(holdUntil, Time.unscaledTime + Mathf.Max(0.18f, seconds));
        }

        static void Tick()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.06f);
            music = Mathf.MoveTowards(music, wantMusic, dt / Transition);
            effects = Mathf.MoveTowards(effects, wantEffects, dt / Transition);
            bloom = Mathf.MoveTowards(bloom, 1f - wantMusic, dt / 0.6f);
            film = Mathf.MoveTowards(film, FilmDuck, dt / Transition);
            bool down = Time.unscaledTime < holdUntil;
            duck = Mathf.MoveTowards(duck, down ? 1f : 0f, dt / (down ? 0.18f : 0.7f));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            wantMusic = wantEffects = music = effects = film = CinematicFade = FilmDuck = 1f;
            bloom = duck = holdUntil = 0f;
            frame = -1;
        }
    }
}
