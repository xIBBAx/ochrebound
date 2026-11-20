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
                scenes = new[] { SelectSceneBuilder.ScenePath, GateRoomBuilder.ScenePath },
                locationPathName = "Builds/Windows/Ochrebound.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            });
            Debug.Log($"Ochrebound build: {r.summary.result}, {r.summary.totalSize / (1024 * 1024)} MB, {r.summary.totalTime}");
            if (r.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
