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
            // Neutral: URP's gentle highlight roll-off with no hue shift (the AgX role in the brief; URP has Neutral and ACES)
            var tm = Comp<Tonemapping>(); tm.mode.Override(TonemappingMode.Neutral);
            // the shared colour script as a lookup table (tools/art/plane_painter.py lut): shadows toward indigo-violet,
            // highlights toward golden ochre, a soft S in the mids
            string lutPath = ProjectSetup.Root + "/Art/World/fx/grade_lut.png";
            var lti = AssetImporter.GetAtPath(lutPath) as TextureImporter;
            if (lti != null)
            {
                lti.textureType = TextureImporterType.Default; lti.sRGBTexture = false; lti.mipmapEnabled = false;
                lti.textureCompression = TextureImporterCompression.Uncompressed; lti.wrapMode = TextureWrapMode.Clamp;
                lti.filterMode = FilterMode.Bilinear; lti.npotScale = TextureImporterNPOTScale.None; lti.SaveAndReimport();
                var lut = Comp<ColorLookup>(); lut.texture.Override(AssetDatabase.LoadAssetAtPath<Texture2D>(lutPath)); lut.contribution.Override(0.65f);
            }
            var ca = Comp<ColorAdjustments>(); ca.postExposure.Override(0.12f); ca.contrast.Override(8f); ca.saturation.Override(4f);
            var sp = Comp<SplitToning>(); sp.shadows.Override(new Color(0.5f, 0.48f, 0.74f)); sp.highlights.Override(new Color(1f, 0.88f, 0.7f)); sp.balance.Override(-10f);
            var bl = Comp<Bloom>(); bl.threshold.Override(1.05f); bl.intensity.Override(0.22f); bl.scatter.Override(0.6f); bl.tint.Override(new Color(1f, 0.93f, 0.82f));
            var vg = Comp<Vignette>(); vg.intensity.Override(0.11f); vg.smoothness.Override(0.45f); vg.color.Override(new Color(0.1f, 0.12f, 0.24f));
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
