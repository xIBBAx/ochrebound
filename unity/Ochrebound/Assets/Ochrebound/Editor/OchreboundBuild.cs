using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    public static class OchreboundBuild
    {
        /// <summary>Writes Resources/build_info.txt ("Milestone 1 · abc1234 · 21 Nov 2026") from the git HEAD (read from
        /// .git directly, no git process needed), shown on the title, in the pause menu and in the crash log.</summary>
        static void StampBuild()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../.."));
            string hash = "unknown";
            try
            {
                string git = System.IO.Path.Combine(root, ".git"), head = System.IO.File.ReadAllText(System.IO.Path.Combine(git, "HEAD")).Trim();
                if (head.StartsWith("ref: "))
                {
                    string refName = head.Substring(5), loose = System.IO.Path.Combine(git, refName);
                    if (System.IO.File.Exists(loose)) hash = System.IO.File.ReadAllText(loose).Trim();
                    else foreach (var l in System.IO.File.ReadAllLines(System.IO.Path.Combine(git, "packed-refs"))) if (l.EndsWith(" " + refName)) hash = l.Split(' ')[0];
                }
                else hash = head;
            }
            catch (System.Exception e) { Debug.LogWarning("Ochrebound: build stamp without git: " + e.Message); }
            // a build made from a copy of the project (the web build copy) names the commit it was synced from
            var forced = System.Environment.GetEnvironmentVariable("OCHRE_BUILD_HASH");
            if (!string.IsNullOrEmpty(forced)) hash = forced;
            if (hash.Length > 7) hash = hash.Substring(0, 7);
            string dir = ProjectSetup.Root + "/Resources";
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(dir + "/build_info.txt", $"Milestone 1 \u00B7 {hash} \u00B7 {System.DateTime.UtcNow:d MMM yyyy}");
            AssetDatabase.ImportAsset(dir + "/build_info.txt");
        }

        public static void Windows()
        {
            StampBuild();
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                // only scenes that exist: the Sunlit Margin is built once its painted world art has been exported
                scenes = new[] { SelectSceneBuilder.ScenePath, WorldBuilder.ScenePath, GateRoomBuilder.ScenePath }
                    .Where(System.IO.File.Exists).ToArray(),
                locationPathName = "Builds/Windows/Ochrebound.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"Ochrebound build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalTime}");
            if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>The native playtest (owner, 24 Nov 2026: quality is judged on a native Windows build first, the web
        /// second). The living Old Quarter alone, as the website plays it, at full desktop texture quality (the painted
        /// planes block-compressed at their full 4096 px, nothing downscaled for a browser), in a borderless full-screen
        /// window at the display's own resolution by default; Alt+Enter gives a resizable window (the street frames itself
        /// for any aspect). Written outside the project, so it can be run at any time without touching the headless editor:
        /// D:\ochrebound-playtest\Ochrebound.exe (OCHRE_PLAYTEST_DIR overrides). build_result.txt beside it says how it went.</summary>
        public static void WindowsPlaytest()
        {
            StampBuild();
            EditorUserBuildSettings.overrideTextureCompression = default;      // NoOverride: every texture as its importer says
            EditorUserBuildSettings.overrideMaxTextureSize = 0;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            string dir = System.Environment.GetEnvironmentVariable("OCHRE_PLAYTEST_DIR");
            if (string.IsNullOrEmpty(dir)) dir = @"D:\ochrebound-playtest";
            System.IO.Directory.CreateDirectory(dir);
            // the title page first (28 Nov 2026): the Boot scene shows it at once and loads the street behind it
            MenuAssets.Ensure();
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MenuAssets.BootScenePath, HeroFrameBuilder.ScenePath },
                locationPathName = System.IO.Path.Combine(dir, "Ochrebound.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            // WANDER's opening teaser (the website's, the same file) beside the player, not in the repository twice nor in the
            // web build (the page plays its own copy)
            string film = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../../../web_cinematic/opening_cinematic.mp4"));
            string filmTo = System.IO.Path.Combine(dir, "Ochrebound_Data", "StreamingAssets", "film", "opening.mp4");
            if (r.summary.result == BuildResult.Succeeded)
            {
                if (System.IO.File.Exists(film)) { System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(filmTo)); System.IO.File.Copy(film, filmTo, true); }
                else Debug.LogError("Ochrebound Windows playtest build: the opening film is missing at " + film + " (WANDER would go straight to the street)");
            }
            string line = $"{r.summary.result} {r.summary.totalSize / (1024 * 1024)} MB {r.summary.totalTime} errors {r.summary.totalErrors} film {(System.IO.File.Exists(filmTo) ? "yes" : "NO")} at {System.DateTime.UtcNow:u}";
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "build_result.txt"), line + "\n");
            Debug.Log("Ochrebound Windows playtest build: " + line);
        }

        /// <summary>A development player beside the release one, for profiling only (-ochre-profile FILE); never shipped.</summary>
        public static void WindowsProfile()
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { SelectSceneBuilder.ScenePath, WorldBuilder.ScenePath, GateRoomBuilder.ScenePath }
                    .Where(System.IO.File.Exists).ToArray(),
                locationPathName = "Builds/WindowsProfile/Ochrebound.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            });
            Debug.Log($"Ochrebound profile build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalTime}");
            if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>The browser build (tools/web/webgl_site.py turns it into the hosted site). Gzip with the loader's own
        /// decompression, so any static host works; files named by hash, so the site can cache them for good.</summary>
        public static void WebGL()
        {
            StampBuild();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.maximumMemorySize = 4096;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { SelectSceneBuilder.ScenePath, WorldBuilder.ScenePath, GateRoomBuilder.ScenePath }
                    .Where(System.IO.File.Exists).ToArray(),
                locationPathName = "Builds/WebGL",
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            Debug.Log($"Ochrebound WebGL build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalTime}");
            if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>The living Old Quarter for the website (owner, 23 Nov): the Hero Frame world, Panels 1-3, alone; the page
        /// itself is the menu and plays the opening film over it while it loads. Gzip with Unity's own decompression, so
        /// any static host serves it without special headers.</summary>
        public static void WebGLLiving()
        {
            StampBuild();
            // every texture block-compressed (a build-wide "force uncompressed" override would leave the painted planes as
            // raw RGBA32, ~1 GB in a browser tab); the planes carry an explicit WebGL BC7 format from their importer
            Debug.Log($"Ochrebound web textures: override was {EditorUserBuildSettings.overrideTextureCompression}, max size override {EditorUserBuildSettings.overrideMaxTextureSize}");
            EditorUserBuildSettings.overrideTextureCompression = default;                    // NoOverride
            EditorUserBuildSettings.overrideMaxTextureSize = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Ochrebound/Art/HeroFrame" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (!System.Text.RegularExpressions.Regex.IsMatch(name, @"^L[0-5]$")) continue;
                WorldPainterly.WebFormat(AssetImporter.GetAtPath(path) as TextureImporter);
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Debug.Log($"Ochrebound web plane {path.Substring(path.IndexOf("HeroFrame"))}: {t.width}x{t.height} {t.format}");
            }
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.maximumMemorySize = 4096;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { HeroFrameBuilder.ScenePath },
                locationPathName = "Builds/WebGLLiving",
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });
            Debug.Log($"Ochrebound WebGL living build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalTime}");
            if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
