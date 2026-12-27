using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Ochrebound.Game
{
    /// <summary>
    /// One set of Options on the web (28 Nov 2026). The page's title has its own Options ledger (it must know the quality
    /// before the engine starts, to size the canvas) and keeps the choices in localStorage ("ochre.options"); the game
    /// reads them once it is up and writes every change back, so the page's ledger and the pause ledger never disagree.
    /// The story's progress (chronicle notes read) is told to the page too, for its CONTINUE STORY. Desktop: nothing.
    /// </summary>
    public static class WebOptions
    {
        [Serializable]
        sealed class Opt
        {
            public int schema_version = Ochrebound.Core.Settings.GameSettings.SchemaVersion;
            public int quality = -1, fps_cap = -1, print = -1, motion = -1, cool_laptop, soundtrack, music_off, effects_off, reduced_motion;
            public int sun_hour = 0, wind_mood = 1, hour_clock = 0, shake = Ochrebound.Core.Settings.GameSettings.ShakeFull;
            public float render_scale, ui_scale = 1f, master = 1f;
            public string gpu = "";
            public string bindings = "";
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern string OchrePageOptionsGet();
        [DllImport("__Internal")] static extern void OchrePageOptionsSet(string json);
        [DllImport("__Internal")] static extern void OchreStoryProgress(int notes);
        static bool applying;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string json = null;
            try { json = OchrePageOptionsGet(); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page options read", e); }
            if (!string.IsNullOrEmpty(json)) FromPage(json);
            SettingsService.Saved -= Push; SettingsService.Saved += Push;     // the page keeps what is saved, never a preview
        }

        /// <summary>The page's choices (its ledger, or at boot) into the game's settings.</summary>
        public static void FromPage(string json, bool preview = false)
        {
            Opt o = null;
            try { o = JsonUtility.FromJson<Opt>(json); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page options parse", e); }
            if (o == null) return;
            applying = true;
            Action<Action<Ochrebound.Core.Settings.GameSettings>> apply = preview ? SettingsService.Preview : SettingsService.Set;
            apply(s =>
            {
                s.Quality = o.quality; s.FpsCap = o.fps_cap; s.RenderScale = o.render_scale; s.Print = o.print; s.Motion = o.motion;
                s.CoolLaptop = o.cool_laptop != 0; s.UiScale = o.ui_scale; s.Master = o.master;
                s.Soundtrack = o.soundtrack; s.MusicOff = o.music_off == 1; s.EffectsOff = o.effects_off == 1;
                s.ReducedMotion = o.reduced_motion != 0; s.Shake = o.shake;
                s.SunHour = o.sun_hour; s.WindMood = o.wind_mood; s.HourFromClock = o.hour_clock != 0;
                s.Bindings = o.bindings ?? "";
            });
            applying = false;
        }

        static void Push()
        {
            if (applying) return;
            var s = SettingsService.Current;
            var o = new Opt { quality = s.Quality, fps_cap = s.FpsCap, render_scale = s.RenderScale, print = s.Print, motion = s.Motion,
                              cool_laptop = s.CoolLaptop ? 1 : 0, ui_scale = s.UiScale, master = s.Master,
                              soundtrack = s.Soundtrack, music_off = s.MusicOff ? 1 : 0, effects_off = s.EffectsOff ? 1 : 0,
                              reduced_motion = s.ReducedMotion ? 1 : 0, shake = s.Shake,
                              sun_hour = s.SunHour, wind_mood = s.WindMood, hour_clock = s.HourFromClock ? 1 : 0, gpu = s.Gpu, bindings = s.Bindings ?? "" };
            try { OchrePageOptionsSet(JsonUtility.ToJson(o)); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page options write", e); }
        }

        public static void StoryProgress(int notes) { try { OchreStoryProgress(notes); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page story progress", e); } }

        /// <summary>The quality the page's Options hold (what the game will be told after its scene loads), or null when the
        /// page keeps none: read before the first scene loads, so the textures' budget follows the page's choice.</summary>
        public static int? PageQuality()
        {
            string json = null;
            try { json = OchrePageOptionsGet(); } catch (Exception e) { Ochrebound.Core.Diag.Fallback("page options read (texture budget)", e); }
            if (string.IsNullOrEmpty(json)) return null;
            try { var o = JsonUtility.FromJson<Opt>(json); return o != null ? o.quality : (int?)null; }
            catch (Exception e) { Ochrebound.Core.Diag.Fallback("page options parse (texture budget)", e); return null; }
        }
#else
        public static void FromPage(string json, bool preview = false) { }
        public static void StoryProgress(int notes) { }
        public static int? PageQuality() => null;
#endif
    }
}
