using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    public static class OchreboundBuild
    {
        public static void Windows()
        {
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

        /// <summary>The browser build (tools/web/webgl_site.py turns it into the hosted site). Gzip with the loader's own
        /// decompression, so any static host works; files named by hash, so the site can cache them for good.</summary>
        public static void WebGL()
        {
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
    }
}
