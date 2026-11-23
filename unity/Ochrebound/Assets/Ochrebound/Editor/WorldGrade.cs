using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// One shared finish over the Sunlit Margin (owner's art bible, "cohesive film finish"): Neutral tonemapping (rolls
    /// off the white town's highlights without darkening it the way ACES would), a split grade that warms the sunlit
    /// side and cools the shade toward violet-blue, a little contrast, restrained bloom on sunlit rims and lanterns, and a
    /// 12 % vignette. URP volume stack: Windows and WebGL alike; nothing here touches how Ishia and Kai are drawn.
    /// </summary>
    public static class WorldGrade
    {
        public static void Add(Camera cam)
        {
            var old = GameObject.Find("World grade"); if (old != null) Object.DestroyImmediate(old);
            string path = ProjectSetup.Materials + "/MeadowGrade.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            T Comp<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var c)) { c = profile.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, profile); }   // stored inside the profile asset
                c.active = true; return c;
            }
            var tm = Comp<Tonemapping>(); tm.mode.Override(TonemappingMode.Neutral);
            var ca = Comp<ColorAdjustments>(); ca.postExposure.Override(0.12f); ca.contrast.Override(8f); ca.saturation.Override(4f);
            var sp = Comp<SplitToning>(); sp.shadows.Override(new Color(0.44f, 0.47f, 0.78f)); sp.highlights.Override(new Color(1f, 0.86f, 0.66f)); sp.balance.Override(-15f);
            var bl = Comp<Bloom>(); bl.threshold.Override(1.05f); bl.intensity.Override(0.22f); bl.scatter.Override(0.6f); bl.tint.Override(new Color(1f, 0.93f, 0.82f));
            var vg = Comp<Vignette>(); vg.intensity.Override(0.12f); vg.smoothness.Override(0.45f); vg.color.Override(new Color(0.1f, 0.12f, 0.24f));
            EditorUtility.SetDirty(profile);
            foreach (var c in profile.components) EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            var go = new GameObject("World grade");
            var v = go.AddComponent<Volume>(); v.isGlobal = true; v.priority = 1f; v.sharedProfile = profile;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = true;
        }
    }
}
