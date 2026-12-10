using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Ochrebound.Core.Settings;
using Ochrebound.Game;
using Ochrebound.Game.Menu;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;
using SettingsService = Ochrebound.Game.SettingsService;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The Cover Studio (Ochrebound > Soundtrack > Capture Real Scene Frames &amp; Rebuild Covers): films the live street for
    /// the soundtrack's jackets, then prints them again.
    ///
    /// One click: opens the street, presses Play, sets the hour, stands the children where the shot wants them, lets the
    /// light, the windows and the giants settle, and renders the street's own camera (its shaders, its film print) to a
    /// lossless 3840 x 2160 still in captures/soundtrack. Nothing is drawn over the picture. It then leaves Play, puts the
    /// settings back as they were and runs tools/audio/build_soundtrack_covers.py. Nothing in the scene is changed or saved.
    ///
    /// The stills are what each jacket's key art is painted from (art/soundtrack/README.md). To change a jacket's picture,
    /// put the new painting in art/soundtrack/key/key_NN.png and choose Rebuild Covers From Their Key Art.
    /// </summary>
    public static class SoundtrackCoverStudio
    {
        const string Scene = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";
        const string RunKey = "ochre.cover_studio", BuildKey = "ochre.cover_studio.build";
        public const int Width = 3840, Height = 2160;

        /// <summary>One still: its file, the hour, where the camera stands (NaN: the High Parapet) and where Ishia does.</summary>
        public readonly struct Shot
        {
            public readonly string Name; public readonly int Hour; public readonly float CameraX, IshiaX;
            public Shot(string name, int hour, float cameraX, float ishiaX) { Name = name; Hour = hour; CameraX = cameraX; IshiaX = ishiaX; }
            public bool Parapet => float.IsNaN(CameraX);
        }

        /// <summary>The shot list, street first and the parapet last (each place is visited once for every hour it needs).</summary>
        public static readonly Shot[] Shots =
        {
            new Shot("street_day", GameSettings.SunAfternoon, 27f, 27.4f),
            new Shot("arch_day", GameSettings.SunMorning, 33.2f, 33.4f),
            new Shot("square_day", GameSettings.SunAfternoon, 36.5f, 34.6f),
            new Shot("press_day", GameSettings.SunMorning, 6f, 8.2f),
            new Shot("door_day", GameSettings.SunMorning, 13.6f, 10.4f),
            new Shot("bench_day", GameSettings.SunOvercast, 50f, 48.2f),
            new Shot("square_dusk", GameSettings.SunDusk, 36.5f, 34.6f),
            new Shot("street_night", GameSettings.SunNight, 27f, 27.4f),
            new Shot("square_night", GameSettings.SunNight, 36.5f, 34.6f),
            new Shot("door_night", GameSettings.SunNight, 13.6f, 10.4f),
            new Shot("parapet_day", GameSettings.SunAfternoon, float.NaN, 0f),
            new Shot("parapet_dusk", GameSettings.SunDusk, float.NaN, 0f),
            new Shot("parapet_night", GameSettings.SunNight, float.NaN, 0f),
        };

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        public static string RawDir => Path.Combine(Root, "captures", "soundtrack");

        [MenuItem("Ochrebound/Soundtrack/Capture Real Scene Frames && Rebuild Covers")]
        public static void CaptureAndRebuild() => Begin(true);

        [MenuItem("Ochrebound/Soundtrack/Capture Real Scene Frames Only")]
        public static void CaptureOnly() => Begin(false);

        [MenuItem("Ochrebound/Soundtrack/Rebuild Covers From Their Key Art")]
        public static void RebuildOnly() => Rebuild();

        static void Begin(bool build)
        {
            if (EditorApplication.isPlaying) { Debug.LogWarning("[Ochrebound] cover studio: leave Play first"); return; }
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene);
            SessionState.SetBool(RunKey, true); SessionState.SetBool(BuildKey, build);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Listen() => EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(RunKey, false))
            {
                EditorApplication.update -= WaitForTheStreet; EditorApplication.update += WaitForTheStreet;
            }
            else if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(RunKey, false))
            {
                SessionState.EraseBool(RunKey);
                bool build = SessionState.GetBool(BuildKey, false); SessionState.EraseBool(BuildKey);
                if (build) EditorApplication.delayCall += Rebuild;
            }
        };

        static void WaitForTheStreet()
        {
            if (EditorApplication.isPlaying && MenuRoot.Instance == null) return;
            EditorApplication.update -= WaitForTheStreet;
            // an editor script cannot be a component in Play, so the camera operator works on the menu's own
            if (EditorApplication.isPlaying) MenuRoot.Instance.StartCoroutine(SoundtrackCoverCamera.Film());
        }

        /// <summary>Prints the jackets again from their key art, then imports them.</summary>
        static void Rebuild()
        {
            const string script = "tools/audio/build_soundtrack_covers.py";
            // on the owner's machine the art tools' Python lives in WSL; anywhere else, whatever `python` is on the path
            string wsl = Root.Length > 2 && Root[1] == ':' ? "/mnt/" + char.ToLowerInvariant(Root[0]) + Root.Substring(2).Replace('\\', '/') : Root;
            var tries = Application.platform == RuntimePlatform.WindowsEditor
                ? new[] { ("wsl.exe", $"-e bash -lc \"cd '{wsl}' && ~/.venvs/ochrebound/bin/python -I {script}\""), ("python", $"-I {script}") }
                : new[] { ("python3", $"-I {script}") };
            foreach (var (exe, args) in tries)
            {
                try
                {
                    var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args)
                    { WorkingDirectory = Root, UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
                    var err = p.StandardError.ReadToEndAsync(); string said = p.StandardOutput.ReadToEnd(); p.WaitForExit();
                    if (p.ExitCode != 0) { Debug.LogWarning($"[Ochrebound] cover studio: {exe} could not build the jackets ({p.ExitCode}): {err.Result}"); continue; }
                    AssetDatabase.Refresh(); SoundtrackImport.Ensure();
                    Debug.Log("[Ochrebound] cover studio: jackets rebuilt\n" + said);
                    return;
                }
                catch (System.ComponentModel.Win32Exception e) { Debug.LogWarning($"[Ochrebound] cover studio: {exe} is not here ({e.Message})"); }
            }
            Debug.LogError($"[Ochrebound] cover studio: the stills are in {RawDir}; print the jackets by hand: python -I {script}");
        }
    }

    /// <summary>The studio's camera operator, alive only while the studio is filming.</summary>
    static class SoundtrackCoverCamera
    {
        public static IEnumerator Film()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            if (MenuRoot.Instance != null) MenuRoot.Instance.PageMode("wander");        // the title lifts; the street plays
            yield return new WaitForSecondsRealtime(1.5f);
            Directory.CreateDirectory(SoundtrackCoverStudio.RawDir);
            var made = new List<string>();
            bool up = false;
            foreach (var s in SoundtrackCoverStudio.Shots)
            {
                SettingsService.Preview(x => { x.SunHour = s.Hour; x.HourFromClock = false; x.ReducedMotion = false; });
                if (s.Parapet && !up)
                {
                    var path = UnityEngine.Object.FindAnyObjectByType<DepthClimbPath>();
                    var vista = VistaOverlookZone.Instance;
                    if (path == null || vista == null) { Debug.LogWarning("[Ochrebound] cover studio: no High Parapet in the street"); break; }
                    // up the stair the way the children go: from its foot, both of them (the climb starts on W, which is not ours)
                    Session.Place(path.FootX + 0.4f);
                    yield return new WaitForSecondsRealtime(1.2f);
                    var climb = typeof(DepthClimbPath).GetMethod("BeginUp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (climb == null) { Debug.LogError("[Ochrebound] cover studio: the stair's climb has been renamed (DepthClimbPath.BeginUp)"); break; }
                    climb.Invoke(path, null); up = true;
                    for (float k = 0f; k < 24f && !(vista.OnParapet && vista.Settled); k += Time.unscaledDeltaTime) yield return null;
                }
                else if (!s.Parapet)
                {
                    Session.Place(s.IshiaX);
                    CameraFocus.XOverride = s.CameraX;
                }
                // the hour eases in, the windows light, the fog lies down, the giants finish what they were doing
                yield return new WaitForSecondsRealtime(s.Hour == GameSettings.SunNight ? 16f : 9f);
                yield return new WaitForEndOfFrame();
                string file = Path.Combine(SoundtrackCoverStudio.RawDir, s.Name + ".png");
                Still(file); made.Add(s.Name);
                if (!s.Parapet) CameraFocus.XOverride = null;
            }
            SettingsService.Revert();
            Debug.Log($"[Ochrebound] cover studio: {made.Count} stills in {SoundtrackCoverStudio.RawDir} ({string.Join(", ", made)})");
            EditorApplication.ExitPlaymode();
        }

        static void Still(string file)
        {
            var cam = Camera.main;
            if (cam == null) { Debug.LogError("[Ochrebound] cover studio: the street has no camera"); return; }
            var rt = new RenderTexture(SoundtrackCoverStudio.Width, SoundtrackCoverStudio.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = cam.targetTexture; var active = RenderTexture.active;
            Texture2D shot = null;
            try
            {
                cam.targetTexture = rt; cam.Render(); cam.Render();
                RenderTexture.active = rt;
                shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); shot.Apply();
                File.WriteAllBytes(file, shot.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = prev; RenderTexture.active = active;
                if (shot != null) UnityEngine.Object.DestroyImmediate(shot);
                rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
