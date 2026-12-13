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
            WebTextures();
            // The release player (4 Dec 2026, Unity's "Deploy a Web application" and "Optimize your Web build"; measured on
            // the host first): no decompression fallback (the loader then never decompresses on the main thread, and the
            // engine's code is compiled by the page with WebAssembly.compileStreaming and handed over by instantiateWasm).
            // The files come out uncompressed and tools/web/webgl_site.py packs them for the host: Cloudflare's edge encodes
            // the engine's code itself (zstd for Chrome, brotli otherwise; measured: it double-encodes any file that was
            // already compressed, whatever Content-Encoding _headers sets), and the data goes up as gzip parts the page
            // inflates with the browser's own DecompressionStream (which offers no brotli in Chrome 158). Disk Size with LTO,
            // the IL2CPP size code generation, High managed stripping (the game's assemblies kept whole by link.xml: the page
            // calls them by name), engine code stripped, no debug symbols, WebAssembly 2023 (native exceptions, no
            // overhead; Chrome 91+, Firefox 89+, Safari 16.4+). The page keeps the build in Cache Storage itself, so the
            // loader's own IndexedDB cache is off.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = false;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.wasm2023 = true;
            PlayerSettings.stripEngineCode = true;
            var web = UnityEditor.Build.NamedBuildTarget.WebGL;
            PlayerSettings.SetManagedStrippingLevel(web, ManagedStrippingLevel.High);
            PlayerSettings.SetIl2CppCodeGeneration(web, UnityEditor.Build.Il2CppCodeGeneration.OptimizeSize);
            // QA only (13 Dec 2026): OCHRE_WEB_DEV=1 builds a Development player (the Profiler and the per-frame GC counters
            // work there: GcProbe -ochre-gc-profile); every release build is as before
            bool dev = System.Environment.GetEnvironmentVariable("OCHRE_WEB_DEV") == "1";
            WebCodeOptimization(dev ? "RuntimeSpeed" : "DiskSizeLTO");
            EditorUserBuildSettings.development = dev;
            PlayerSettings.WebGL.initialMemorySize = 256;
            PlayerSettings.WebGL.maximumMemorySize = 4096;
            PlayerSettings.WebGL.memoryGrowthMode = WebGLMemoryGrowthMode.Geometric;
            PlayerSettings.WebGL.template = "APPLICATION:Minimal";
            Debug.Log($"Ochrebound web player: compression {PlayerSettings.WebGL.compressionFormat}, fallback {PlayerSettings.WebGL.decompressionFallback}, " +
                      $"stripping {PlayerSettings.GetManagedStrippingLevel(web)}, il2cpp {PlayerSettings.GetIl2CppCodeGeneration(web)}, wasm2023 {PlayerSettings.WebGL.wasm2023}, " +
                      $"symbols {PlayerSettings.WebGL.debugSymbolMode}, exceptions {PlayerSettings.WebGL.exceptionSupport}");
            SoundtrackImport.Ensure();
            BuildReport r;
            using (new SoundtrackImport.WebHold())                     // the recordings the page can fetch later stay out of the first download
                r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { HeroFrameBuilder.ScenePath },
                    locationPathName = "Builds/WebGLLiving",
                    target = BuildTarget.WebGL,
                    options = dev ? BuildOptions.Development : BuildOptions.None,
                });
            Debug.Log($"Ochrebound WebGL living build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalTime}");
            if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        /// <summary>The web player's code optimization (UnityEditor.WebGL.UserBuildSettings.codeOptimization, in the WebGL
        /// platform's own editor assembly): set by name, so this file compiles whatever platform the editor targets.</summary>
        static void WebCodeOptimization(string level)
        {
            var t = System.Type.GetType("UnityEditor.WebGL.UserBuildSettings, UnityEditor.WebGL.Extensions");
            var p = t?.GetProperty("codeOptimization", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (p == null) { Debug.LogError("Ochrebound web player: UserBuildSettings.codeOptimization not found (is the WebGL platform installed?)"); EditorApplication.Exit(1); return; }
            p.SetValue(null, System.Enum.Parse(p.PropertyType, level));
            Debug.Log($"Ochrebound web player: code optimization {p.GetValue(null)}");
        }

        /// <summary>The street's painted sprites that the web build would upload uncompressed (RGBA32 — including NPOT sprites
        /// where DefaultTexturePlatform is CompressedHQ + Automatic, which Unity's automatic importer leaves raw RGBA32 unless
        /// WebGL explicitly requests a block format) are block-compressed with BC7 at best quality, as the painted planes already
        /// are (WorldPainterly.WebFormat): a quarter of the memory and upload. Only where a block format can go on the web (both
        /// sides a multiple of 4); never a texture read as data (masks, dye classes, normal or flow fields, relief and depth maps).
        /// Hero character sheets (Ishia and Kai) also opt out of globalTextureMipmapLimit so Eco/Laptop Cool slash background
        /// VRAM without softening the children's ink linework.</summary>
        static void WebTextures()
        {
            var deps = AssetDatabase.GetDependencies(HeroFrameBuilder.ScenePath, true);
            int changed = 0, left = 0, heroes = 0;
            long bytesBefore = 0, bytesAfter = 0;
            foreach (var path in deps)
            {
                if (!path.StartsWith("Assets/Ochrebound/Art/") && !path.StartsWith("Assets/Ochrebound/Resources/Atmosphere/")) continue;
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                if (ti.textureType != TextureImporterType.Sprite && ti.textureType != TextureImporterType.Default) continue;
                string name = System.IO.Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool isData = System.Text.RegularExpressions.Regex.IsMatch(name, @"(^|_)(m|n)$|mask|flow|motion|relief|depth|normal|noise|class");
                // Keep hero character sheets sharp under Eco/Laptop Cool's globalTextureMipmapLimit = 1 (small VRAM cost, crisp faces/ink)
                if ((path.StartsWith("Assets/Ochrebound/Art/Characters/Ishia/") || path.StartsWith("Assets/Ochrebound/Art/Characters/Kai/"))
                    && !name.EndsWith("_m"))
                {
                    if (!ti.ignoreMipmapLimit)
                    {
                        ti.ignoreMipmapLimit = true;
                        ti.SaveAndReimport();
                        heroes++;
                    }
                    continue;
                }
                if (isData) continue;
                var w = ti.GetPlatformTextureSettings("WebGL");
                // Skip explicit non-BC7 WebGL overrides (e.g. DXT5Crunched, RG16, RGBA32 data maps)
                if (w.overridden && w.format != TextureImporterFormat.BC7) continue;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                if (tex == null) continue;
                bool raw = tex.format == TextureFormat.RGBA32 || tex.format == TextureFormat.ARGB32
                    || tex.format == TextureFormat.RGB24 || tex.format == TextureFormat.BGRA32
                    || ti.textureCompression == TextureImporterCompression.Uncompressed;
                if (!raw) continue;
                ti.GetSourceTextureWidthAndHeight(out int tw, out int th);
                if (tw * th < 256 * 256) continue;
                if (tw % 4 != 0 || th % 4 != 0)
                {
                    left++;
                    Debug.Log($"Ochrebound web textures: {path} {tw}x{th} ({tex.format}) stays uncompressed (a block format needs both sides a multiple of 4)");
                    continue;
                }
                long before = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
                var def = ti.GetDefaultPlatformTextureSettings();
                bool isPot = (tw & (tw - 1)) == 0 && (th & (th - 1)) == 0;
                // Unity WebGL refuses to block-compress mipmapped NPOT textures (lower mips leave multiples of 4) and silently
                // falls back to RGBA32 (5.3x larger). These 2D painted sprites render near 1:1, so disabling mipmaps on NPOT
                // multiple-of-4 textures unlocks real hardware BC7 without altering aspect ratio or dimensions.
                if (!isPot && ti.mipmapEnabled) ti.mipmapEnabled = false;
                w.overridden = true;
                w.format = TextureImporterFormat.BC7;
                w.compressionQuality = 100;
                w.maxTextureSize = Mathf.Max(def.maxTextureSize, ti.maxTextureSize);
                ti.SetPlatformTextureSettings(w);
                ti.SaveAndReimport();
                var afterTex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                long after = afterTex != null ? UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(afterTex) : before / 4;
                bytesBefore += before; bytesAfter += after;
                changed++;
                Debug.Log($"Ochrebound web textures: {path} {tw}x{th} {tex.format} -> {(afterTex != null ? afterTex.format.ToString() : "BC7")} ({before / 1048576.0:F1} -> {after / 1048576.0:F1} MB)");
            }
            Debug.Log($"Ochrebound web textures: {changed} painted sprites block-compressed for the web ({bytesBefore / 1048576.0:F1} -> {bytesAfter / 1048576.0:F1} MB, saved {(bytesBefore - bytesAfter) / 1048576.0:F1} MB), {left} left uncompressed (non-multiple-of-4 sizes), {heroes} hero character sheets exempt from mip limit");
        }
    }
}
