using System;
using System.Collections.Generic;
using System.IO;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The scene builder's half of the owner's Painterly 2D Environment Revamp: the one-sentence lighting bible
    /// (art/spec/world/lighting_bible.json) turned into the scene's lights (SceneLighting), each depth plane's WorldLit
    /// value band (art/spec/world/plane_looks.json), and the painted tiles imported with their sun mask (_MaskTex,
    /// single channel R, so the rim style's G never touches the world) and normal map. Everything here is rebuilt
    /// from those files, so rebuilding the scene never loses the look.
    /// </summary>
    public static class WorldPainterly
    {
        [Serializable] class PlanesJ { public PlaneJ sky, far, giants, mid, near, play, fore; }
        [Serializable] class PlaneJ { public float scroll; public float[] value; public float ppm; }
        [Serializable] public class BibleJ
        {
            public float[] sun_dir, sun_color, ambient_color, rim_color, haze_color;
        }
        [Serializable] class LookJ
        {
            public float saturation = 1, contrast = 1, lift = 0, brightness = 1, haze = 0, mist = 0, mist_top = 2, mist_bottom = 0;
            public float[] haze_color, mist_color;
        }

        static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

        public static BibleJ Bible()
        {
            var p = Path.Combine(Root, "art/spec/world/lighting_bible.json");
            return File.Exists(p) ? JsonUtility.FromJson<BibleJ>(File.ReadAllText(p)) : null;
        }

        static Color C(float[] v, Color fallback) => v != null && v.Length >= 3 ? new Color(v[0], v[1], v[2]) : fallback;

        /// <summary>The global ambient (style 0), the global sun (style 2: Multiply with Mask R) and the heroes' rim
        /// (style 3: Multiply with Mask G, a point light that follows the traveller on the sun's side).</summary>
        public static SceneLighting Lights(Transform body)
        {
            var b = Bible();
            var go = new GameObject("Scene lighting (one sun)");
            var sl = go.AddComponent<SceneLighting>();
            var amb = new GameObject("Ambient (indigo-violet sky)").AddComponent<Light2D>();
            amb.transform.SetParent(go.transform, false);
            amb.lightType = Light2D.LightType.Global; amb.blendStyleIndex = 0;
            var sun = new GameObject("Sun (golden-ochre, masked)").AddComponent<Light2D>();
            sun.transform.SetParent(go.transform, false);
            sun.lightType = Light2D.LightType.Global; sun.blendStyleIndex = 2;
            Light2D rim = null;
            if (body != null)
            {
                rim = new GameObject("Hero rim (sun side)").AddComponent<Light2D>();
                rim.transform.SetParent(go.transform, false);
                rim.lightType = Light2D.LightType.Point; rim.blendStyleIndex = 3;
                rim.pointLightOuterRadius = 2.4f; rim.pointLightInnerRadius = 0.6f; rim.falloffIntensity = 0.6f;
                var rso = new SerializedObject(rim);                        // read-only in the API: set the serialized fields
                rso.FindProperty("m_NormalMapQuality").intValue = (int)Light2D.NormalMapQuality.Accurate;
                rso.FindProperty("m_NormalMapDistance").floatValue = 0.45f;
                rso.ApplyModifiedPropertiesWithoutUndo();
                var f = rim.gameObject.AddComponent<LightFollow>(); f.Target = body; f.Offset = new Vector2(-0.95f, 1.75f);
            }
            sl.Ambient = amb; sl.Sun = sun; sl.Rim = rim;
            if (b != null)
            {
                sl.AmbientColor = C(b.ambient_color, sl.AmbientColor); sl.SunColor = C(b.sun_color, sl.SunColor);
                sl.RimColor = C(b.rim_color, sl.RimColor); sl.HazeColor = C(b.haze_color, sl.HazeColor);
                if (b.sun_dir != null && b.sun_dir.Length >= 3) sl.SunDirection = new Vector3(b.sun_dir[0], b.sun_dir[1], b.sun_dir[2]);
            }
            sl.Apply();
            return sl;
        }

        static Dictionary<string, LookJ> looks;
        static LookJ Look(string plane)
        {
            if (looks == null)
            {
                looks = new Dictionary<string, LookJ>();
                var p = Path.Combine(Root, "art/spec/world/plane_looks.json");
                if (File.Exists(p))
                {
                    var txt = File.ReadAllText(p);
                    foreach (var name in new[] { "far", "mid", "near", "play", "fore", "props" })
                    {
                        int i = txt.IndexOf($"\"{name}\":", StringComparison.Ordinal);
                        if (i < 0) continue;
                        int s = txt.IndexOf('{', i), e = txt.IndexOf('}', s);
                        looks[name] = JsonUtility.FromJson<LookJ>(txt.Substring(s, e - s + 1));
                    }
                }
            }
            return looks.TryGetValue(plane, out var l) ? l : new LookJ();
        }

        /// <summary>The plane's WorldLit material (one per plane, so the SRP batcher draws a plane in few batches).</summary>
        public static Material PlaneMaterial(string plane, Color haze)
        {
            looks = null;
            string path = ProjectSetup.Materials + $"/WorldLit_{plane}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find("Ochrebound/WorldLit");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh;
            var l = Look(plane);
            m.SetFloat("_Saturation", l.saturation); m.SetFloat("_Contrast", l.contrast); m.SetFloat("_Lift", l.lift);
            m.SetFloat("_Brightness", l.brightness); m.SetFloat("_Haze", l.haze); m.SetFloat("_Mist", l.mist);
            m.SetFloat("_MistTop", l.mist_top); m.SetFloat("_MistBottom", l.mist_bottom);
            m.SetColor("_HazeColor", C(l.haze_color, haze)); m.SetColor("_MistColor", C(l.mist_color, haze));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Import a painted world sprite with its sun mask and (if painted) normal map as secondary textures.</summary>
        /// <summary>A painted plane on the website: BC7 (the browser's block format with no banding on painted skies and
        /// washes; same memory as DXT5), at full size. Only for sides in multiples of 4 (tools/art/pad4.py).</summary>
        public static void WebFormat(TextureImporter ti)
        {
            if (ti == null) return;
            var w = ti.GetPlatformTextureSettings("WebGL");
            if (w.overridden && w.format == TextureImporterFormat.BC7 && w.maxTextureSize == ti.maxTextureSize) return;
            w.overridden = true; w.format = TextureImporterFormat.BC7; w.maxTextureSize = ti.maxTextureSize; w.compressionQuality = 100;
            ti.SetPlatformTextureSettings(w); ti.SaveAndReimport();
        }

        public static Sprite Import(string path, float ppu, Vector2 pivot, int maxSize, bool mips, string maskPath = null, int normalMax = 512, bool premultiplied = false)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return null;
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = ppu; ti.mipmapEnabled = mips; ti.alphaIsTransparency = !premultiplied;   // a premultiplied cut-out is already edge-bled: Unity must not refill its empty pixels
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.maxTextureSize = maxSize;
            ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
            var s = new TextureImporterSettings(); ti.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Custom; s.spritePivot = pivot; s.spriteMeshType = SpriteMeshType.FullRect;
            ti.SetTextureSettings(s);
            ti.SaveAndReimport();
            if (maxSize >= 4096 && System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(path), @"^L[0-5]$")) WebFormat(ti);
            var sec = new List<SecondarySpriteTexture>();
            maskPath ??= path.Replace(".png", "_m.png");
            if (File.Exists(maskPath))
            {
                var mi = (TextureImporter)AssetImporter.GetAtPath(maskPath);
                if (mi != null)
                {
                    mi.textureType = TextureImporterType.SingleChannel;
                    var ms = new TextureImporterSettings(); mi.ReadTextureSettings(ms);
                    ms.singleChannelComponent = TextureImporterSingleChannelComponent.Red; mi.SetTextureSettings(ms);
                    mi.sRGBTexture = false; mi.mipmapEnabled = mips; mi.alphaSource = TextureImporterAlphaSource.None;
                    mi.textureCompression = TextureImporterCompression.Compressed; mi.maxTextureSize = Mathf.Min(maxSize, 512);   // the sun term is soft: half size loses nothing, a quarter of the memory
                    mi.wrapMode = TextureWrapMode.Clamp;
                    mi.SaveAndReimport();
                    sec.Add(new SecondarySpriteTexture { name = "_MaskTex", texture = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath) });
                }
            }
            string npath = path.Replace(".png", "_n.png");
            if (File.Exists(npath))
            {
                var ni = (TextureImporter)AssetImporter.GetAtPath(npath);
                ni.textureType = TextureImporterType.NormalMap; ni.mipmapEnabled = false;
                ni.textureCompression = TextureImporterCompression.CompressedHQ; ni.maxTextureSize = Mathf.Min(maxSize, normalMax);
                ni.SaveAndReimport();
                sec.Add(new SecondarySpriteTexture { name = "_NormalMap", texture = AssetDatabase.LoadAssetAtPath<Texture2D>(npath) });
            }
            var f = new SpriteDataProviderFactories(); f.Init();
            var dp = f.GetSpriteEditorDataProviderFromObject(ti); dp.InitSpriteEditorDataProvider();
            var sp = dp.GetDataProvider<ISecondaryTextureDataProvider>();
            if (sp != null) sp.textures = sec.ToArray();
            dp.Apply(); ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
