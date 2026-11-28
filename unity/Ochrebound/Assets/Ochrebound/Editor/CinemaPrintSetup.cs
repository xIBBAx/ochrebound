using Ochrebound.Game.Rendering;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Puts the film print (CinemaPrintFeature) on the 2D renderer, once, the way the renderer's own inspector adds a
    /// feature (sub-asset + the feature map). Idempotent: the Hero Frame build calls it with its grade. A feature whose
    /// script Unity cannot resolve would load as a missing script in a build (the print silently gone), so it refuses
    /// to add one and clears any broken entry it finds.
    /// </summary>
    public static class CinemaPrintSetup
    {
        public const string RendererPath = "Assets/Ochrebound/Settings/Renderer2D.asset";
        public const string ShaderPath = "Assets/Ochrebound/Shaders/CinemaPrint.shader";

        public static string Ensure()
        {
            var data = AssetDatabase.LoadAssetAtPath<Renderer2DData>(RendererPath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (data == null || shader == null) return "print: renderer or shader missing";
            string cleared = ClearBroken(data);
            foreach (var f in data.rendererFeatures)
                if (f is CinemaPrintFeature have)
                {
                    if (MonoScript.FromScriptableObject(have) == null) return "print: ERROR feature has no script" + cleared;
                    if (have.PrintShader != shader) { have.PrintShader = shader; EditorUtility.SetDirty(have); AssetDatabase.SaveAssets(); }
                    if (!have.isActive) { have.SetActive(true); EditorUtility.SetDirty(have); AssetDatabase.SaveAssets(); }
                    return "print: already on the renderer" + cleared;
                }
            var feature = ScriptableObject.CreateInstance<CinemaPrintFeature>();
            if (MonoScript.FromScriptableObject(feature) == null)
            { Object.DestroyImmediate(feature); return "print: ERROR CinemaPrintFeature has no script file of its own name" + cleared; }
            feature.name = "Cinema Print"; feature.PrintShader = shader;
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            so.Update();
            list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(data); EditorUtility.SetDirty(feature);
            AssetDatabase.SaveAssets();
            return "print: added to the 2D renderer" + cleared;
        }

        /// <summary>Drops feature entries that no longer resolve (a missing script) and their sub-assets.</summary>
        static string ClearBroken(Renderer2DData data)
        {
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            int removed = 0;
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                var o = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (o != null && (!(o is ScriptableRendererFeature) || MonoScript.FromScriptableObject((ScriptableObject)o) != null)) continue;
                list.DeleteArrayElementAtIndex(i);
                if (i < map.arraySize) map.DeleteArrayElementAtIndex(i);
                removed++;
            }
            if (removed == 0) return "";
            so.ApplyModifiedProperties();
            foreach (var sub in AssetDatabase.LoadAllAssetsAtPath(RendererPath))
                if (sub != null && sub != data && sub is ScriptableRendererFeature f && MonoScript.FromScriptableObject(f) == null)
                    AssetDatabase.RemoveObjectFromAsset(sub);
            EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
            return $" (cleared {removed} broken entr{(removed == 1 ? "y" : "ies")})";
        }
    }
}
