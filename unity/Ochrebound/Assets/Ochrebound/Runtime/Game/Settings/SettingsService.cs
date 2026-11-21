using System;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Audio;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Loads, applies and saves the player's settings (Core.Settings.GameSettings). Applying sets the audio buses and the
    /// listener volume, the window mode and resolution (not on the web), and the key bindings; the older preference keys
    /// (ochre.reduced_motion, ochre.sound_captions) stay mirrored, so the opening, the title and the place cards read them.
    /// </summary>
    public static class SettingsService
    {
        const string Key = "ochre.settings";
        static GameSettings current;
        public static GameSettings Current { get { if (current == null) Load(); return current; } }
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { Load(); Apply(); CrashLog.Install(); }

        public static void Load()
        {
            if (PlayerPrefs.HasKey(Key)) current = GameSettings.Parse(PlayerPrefs.GetString(Key));
            else current = new GameSettings { ReducedMotion = PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1, SoundCaptions = PlayerPrefs.GetInt("ochre.sound_captions", 0) == 1 };
        }

        public static void Save()
        {
            PlayerPrefs.SetString(Key, current.Serialize());
            PlayerPrefs.SetInt("ochre.reduced_motion", current.ReducedMotion ? 1 : 0);
            PlayerPrefs.SetInt("ochre.sound_captions", current.SoundCaptions ? 1 : 0);
            PlayerPrefs.Save();
            WebSync.Sync();
        }

        public static void Apply()
        {
            var s = Current;
            AudioBus.Set(Bus.Ambience, s.Ambience); AudioBus.Set(Bus.World, s.World); AudioBus.Set(Bus.Interface, s.Interface);
            AudioListener.volume = s.Master;
            if (!Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer)
            {
                var mode = s.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (s.Width > 0) Screen.SetResolution(s.Width, s.Height, mode);
                else if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
            }
            GameControls.LoadOverrides(s.Bindings);
            Changed?.Invoke();
        }

        /// <summary>Change, clamp, save and apply in one step.</summary>
        public static void Set(Action<GameSettings> edit)
        {
            edit(Current);
            current = current.Clamped();
            Save(); Apply();
        }
    }
}
