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
    }
}
