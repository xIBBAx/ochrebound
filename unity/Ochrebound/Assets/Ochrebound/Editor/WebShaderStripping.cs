using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The web release player's shader variants (4 Dec 2026, Unity's "Shader variant stripping" and IPreprocessShaders):
    /// for a non-development WebGL player only, strips the built-in render pipeline's own deferred, shadow-collector,
    /// depth-normals and 360-capture shaders (the 2D Renderer never draws with them; they ride in through Graphics' always
    /// included list), and every variant built for URP's Rendering Debugger (DEBUG_DISPLAY: no debugger in a release player).
    /// Each shader it changes is said in the build log, with its variant counts before and after.
    /// </summary>
    sealed class WebShaderStripping : IPreprocessShaders
    {
        public int callbackOrder => 0;

        static readonly HashSet<string> BuiltInOnly = new HashSet<string>
        {
            "Hidden/Internal-DeferredShading", "Hidden/Internal-DeferredReflections", "Hidden/Internal-ScreenSpaceShadows",
            "Hidden/Internal-DepthNormalsTexture", "Hidden/Internal-ODSWorldTexture",
        };

        static bool Active => EditorUserBuildSettings.activeBuildTarget == BuildTarget.WebGL && !EditorUserBuildSettings.development;

        public void OnProcessShader(Shader shader, ShaderSnippetData snippet, IList<ShaderCompilerData> data)
        {
            if (!Active || data.Count == 0) return;
            int before = data.Count;
            if (BuiltInOnly.Contains(shader.name)) data.Clear();
            else
            {
                var debug = new ShaderKeyword("DEBUG_DISPLAY");
                for (int i = data.Count - 1; i >= 0; i--)
                    if (data[i].shaderKeywordSet.IsEnabled(debug)) data.RemoveAt(i);
            }
            if (data.Count != before)
                Debug.Log($"Ochrebound web shaders: {shader.name} pass \"{snippet.passName}\" ({snippet.shaderType}): {before} -> {data.Count} variants");
        }
    }
}
