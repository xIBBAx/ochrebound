using UnityEditor;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The facade relief crops (tools/art/facade_relief.py -> Resources/Atmosphere/relief_*.png) are data, not paint: depth,
    /// place, thin foreground and back plane in four channels. Linear (an sRGB curve would bend the depths), uncompressed
    /// (a block format would smear the arris and mix the channels), no mips (the march reads level 0 only), clamped and
    /// bilinear, the same on every platform. Set on every import, so a re-run of the tool can never ship them as colour.
    /// </summary>
    public sealed class FacadeReliefImport : AssetPostprocessor
    {
        public const string Prefix = "Assets/Ochrebound/Resources/Atmosphere/relief_";

        public static bool IsRelief(string path) => path.StartsWith(Prefix) && path.EndsWith(".png");

        void OnPreprocessTexture()
        {
            if (!IsRelief(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.maxTextureSize = 2048;
            foreach (var platform in new[] { "Standalone", "WebGL" })
            {
                var s = ti.GetPlatformTextureSettings(platform);
                s.overridden = true; s.format = TextureImporterFormat.RGBA32; s.maxTextureSize = 2048;
                ti.SetPlatformTextureSettings(s);
            }
        }
    }
}
