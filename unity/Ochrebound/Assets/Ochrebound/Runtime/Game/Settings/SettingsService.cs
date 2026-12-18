using System;
using Ochrebound.Core.Settings;
using Ochrebound.Game.Audio;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// Loads, applies and saves the player's settings (Core.Settings.GameSettings) in their own versioned file
    /// (persistentDataPath/settings.cfg, 28 Nov 2026; read once from the older PlayerPrefs key). Applying sets the audio buses and the
    /// listener volume, the window mode and resolution (not on the web), and the key bindings; the older preference keys
    /// (ochre.reduced_motion, ochre.sound_captions) stay mirrored, so the opening, the title and the place cards read them.
    /// </summary>
    public static class SettingsService
    {
        const string LegacyKey = "ochre.settings";
        const string FileName = "settings.cfg";
        static GameSettings current, saved, applied;
        public static GameSettings Current { get { if (current == null) Load(); return current; } }
        /// <summary>The settings changed: the domains whose values changed since they were last applied. Each listener acts on
        /// its own domains only (4 Dec 2026, owner: one option must never break, reset or rebuild an unrelated subsystem).</summary>
        public static event Action<SettingsDomain> Changed;
        /// <summary>The domains the last Apply acted on (None when nothing had changed); QA and the tests read it.</summary>
        public static SettingsDomain LastApplied { get; private set; }
        /// <summary>The settings were written (Options' SAVE, or a caller outside Options): the web page keeps this copy.</summary>
        public static event Action Saved;
        /// <summary>Options shows its changes at once, but keeps them only when the player saves (owner, 28 Nov 2026:
        /// "when someone changes some settings give them save option"): true while what plays differs from what is saved.</summary>
        public static bool Dirty { get { var c = Current; return saved != null && !c.SameAs(saved); } }
        /// <summary>What the last load found (QA and the tests read it).</summary>
        public static GameSettings.LoadOutcome LastOutcome { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { applied = null; Load(); Apply(); CrashLog.Install(); }

        /// <summary>The settings' own file (28 Nov 2026), apart from the story's progress: a damaged, unreadable or newer
        /// file, or a different graphics card, can never take the story with it (and the story never touches these).</summary>
        public static string FilePath => System.IO.Path.Combine(Application.persistentDataPath, FileName);

        public static void Load()
        {
            string text = null, source = "none";
            try { if (System.IO.File.Exists(FilePath)) { text = System.IO.File.ReadAllText(FilePath); source = FilePath; } }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("settings file read (" + FilePath + ")", e); text = "\u0000unreadable"; source = FilePath; }
            if (text == null && PlayerPrefs.HasKey(LegacyKey)) { text = PlayerPrefs.GetString(LegacyKey); source = "PlayerPrefs " + LegacyKey; }
            string gpu = Ochrebound.Game.Performance.HardwareProfiler.Profile.GpuName ?? "";
            current = GameSettings.Load(text, gpu, out var outcome);
            LastOutcome = outcome;
            if (outcome == GameSettings.LoadOutcome.Fresh)
            {   // the oldest preference keys (before the settings file) still carry these two choices
                current.ReducedMotion = PlayerPrefs.GetInt("ochre.reduced_motion", 0) == 1;
                current.SoundCaptions = PlayerPrefs.GetInt("ochre.sound_captions", 0) == 1;
            }
            saved = current.Clamped();
            switch (outcome)
            {
                case GameSettings.LoadOutcome.ResetUnreadable:
                    Debug.LogWarning($"[Ochrebound] settings in {source} could not be read: the recommended defaults are used and saved"); Save(); break;
                case GameSettings.LoadOutcome.ResetNewerVersion:
                    Debug.LogWarning($"[Ochrebound] settings in {source} come from a newer version of the game: the recommended defaults are used and saved"); Save(); break;
                case GameSettings.LoadOutcome.ResetPerformanceNewGpu:
                    Debug.LogWarning($"[Ochrebound] the graphics device changed (now \"{gpu}\"): performance choices are back to Auto (recommended); everything else is kept"); Save(); break;
                case GameSettings.LoadOutcome.Migrated:
                    Debug.Log($"[Ochrebound] settings from {source} moved to {FilePath} (schema {GameSettings.SchemaVersion})"); Save(); break;
            }
        }

        public static void Save()
        {
            string text = current.Serialize();
            saved = current.Clamped();
            try
            {   // written whole beside the file, then swapped in: a crash mid-write leaves the old file, never half of one
                string tmp = FilePath + ".tmp";
                System.IO.File.WriteAllText(tmp, text);
                if (System.IO.File.Exists(FilePath)) System.IO.File.Replace(tmp, FilePath, null);
                else System.IO.File.Move(tmp, FilePath);
            }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("settings file write (" + FilePath + ")", e); }
            PlayerPrefs.SetInt("ochre.reduced_motion", current.ReducedMotion ? 1 : 0);
            PlayerPrefs.SetInt("ochre.sound_captions", current.SoundCaptions ? 1 : 0);
            PlayerPrefs.Save();
            WebSync.Sync();
            Saved?.Invoke();
        }

        /// <summary>What changed since the last apply, and only that: the audio buses on an Audio change, the window on a
        /// Display change, the bindings on a Controls change (reloading them mid-walk could drop a held key), then the
        /// listeners, told which domains changed. Nothing changed: nothing is done.</summary>
        public static void Apply()
        {
            var s = Current;
            var d = s.DiffFrom(applied);
            LastApplied = d;
            if (d == SettingsDomain.None) return;
            bool first = applied == null;
            applied = s.Clamped();
            if ((d & SettingsDomain.Audio) != 0)
            {
                AudioBus.Set(Bus.Ambience, s.Ambience); AudioBus.Set(Bus.World, s.World); AudioBus.Set(Bus.Interface, s.Interface);
                AudioBus.Switches(s.MusicEnabled, !s.EffectsOff, first);
                AudioListener.volume = s.Master;
            }
            if ((d & SettingsDomain.Display) != 0 && !Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer)
            {
                var mode = s.Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                if (s.Width > 0) Screen.SetResolution(s.Width, s.Height, mode);
                else if (Screen.fullScreenMode != mode) Screen.fullScreenMode = mode;
            }
            if ((d & SettingsDomain.Controls) != 0) GameControls.LoadOverrides(s.Bindings);
            Changed?.Invoke(d);
        }

        /// <summary>Change, clamp, save and apply in one step (callers outside Options).</summary>
        public static void Set(Action<GameSettings> edit)
        {
            edit(Current);
            current = current.Clamped();
            Save(); Apply();
        }

        /// <summary>Options: change and apply at once, without saving (Save keeps it, Discard returns to the saved).</summary>
        public static void Preview(Action<GameSettings> edit)
        {
            edit(Current);
            current = current.Clamped();
            Apply();
        }

        /// <summary>Options' Save: what plays now is written to the settings file.</summary>
        public static void Commit() { if (current == null) Load(); Save(); Apply(); }

        /// <summary>Options' Discard: back to the saved settings, applied at once.</summary>
        public static void Revert()
        {
            if (current == null) Load();
            if (saved == null) return;
            current = saved.Clamped();
            Apply();
        }
    }
}
