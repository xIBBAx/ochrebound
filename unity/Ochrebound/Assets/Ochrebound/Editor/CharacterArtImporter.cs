using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ochrebound.Game;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>Turns tools/art/pack_unity.py output into sprites (with their normal maps attached as
    /// secondary textures for 2D lights) and a CharacterArt asset. Rerunning keeps the same sprite IDs.</summary>
    public static class CharacterArtImporter
    {
        [Serializable] class Page { public string color, normal; public int width, height; }
        [Serializable] class DrawingJ { public string name; public float hold, yaw, t; public int frame, page, planted; public float[] scarf, rect, pivot, feet; }
        [Serializable] class ClipJ { public string name; public bool loop; public float speed, stride_m; public string index; public DrawingJ[] drawings; }
        [Serializable] class ClassJ { public string name; public int id; public float[] rgb; }
        [Serializable] class AtlasJ { public string character; public float ppm; public Page[] pages; public ClipJ[] clips; public ClassJ[] classes; public string ink; }

        public const string Root = "Assets/Ochrebound/Art/Characters";

        public static void ImportAll()
        {
            foreach (var json in Directory.GetFiles(Root, "*_atlas.json", SearchOption.AllDirectories))
                Import(json.Replace('\\', '/'));
        }

        static void Import(string jsonPath)
        {
            var data = JsonUtility.FromJson<AtlasJ>(File.ReadAllText(jsonPath));
            string dir = Path.GetDirectoryName(jsonPath).Replace('\\', '/');
            for (int pi = 0; pi < data.pages.Length; pi++)
            {
                var page = data.pages[pi];
                string colPath = $"{dir}/{page.color}", nrmPath = $"{dir}/{page.normal}";
                var ni = (TextureImporter)AssetImporter.GetAtPath(nrmPath);
                ni.textureType = TextureImporterType.NormalMap;
                ni.mipmapEnabled = true;
                ni.wrapMode = TextureWrapMode.Clamp;
                ni.maxTextureSize = 4096;
                ni.textureCompression = TextureImporterCompression.CompressedHQ;
                ni.SaveAndReimport();
                var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
                // paint-class mask (runtime dyes): R = class id, G = ink coverage. Exact ids, so point filtered, no mips,
                // uncompressed RG16 (the shader takes four taps and filters the dye itself)
                string mskPath = colPath.Replace(".png", "_m.png");
                Texture2D maskTex = null;
                var mi = (TextureImporter)AssetImporter.GetAtPath(mskPath);
                if (mi != null)
                {
                    mi.textureType = TextureImporterType.Default; mi.sRGBTexture = false; mi.mipmapEnabled = false;
                    mi.alphaSource = TextureImporterAlphaSource.None; mi.npotScale = TextureImporterNPOTScale.None;
                    mi.filterMode = FilterMode.Point; mi.wrapMode = TextureWrapMode.Clamp; mi.maxTextureSize = 4096;
                    mi.textureCompression = TextureImporterCompression.Uncompressed;
                    mi.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    {
                        name = "Standalone", overridden = true, maxTextureSize = 4096,
                        format = TextureImporterFormat.RG16, textureCompression = TextureImporterCompression.Uncompressed,
                    });
                    // the website too: without its own override WebGL kept the page as RGB24 (48 MB each); the shader
                    // reads only .rg, so RG16 there is exactly lossless and a third smaller
                    mi.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    {
                        name = "WebGL", overridden = true, maxTextureSize = 4096,
                        format = TextureImporterFormat.RG16, textureCompression = TextureImporterCompression.Uncompressed,
                    });
                    mi.SaveAndReimport();
                    maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(mskPath);
                }

                var ci = (TextureImporter)AssetImporter.GetAtPath(colPath);
                ci.textureType = TextureImporterType.Sprite;
                ci.spriteImportMode = SpriteImportMode.Multiple;
                ci.spritePixelsPerUnit = data.ppm;
                ci.mipmapEnabled = true;
                ci.filterMode = FilterMode.Trilinear;
                ci.alphaIsTransparency = true;
                ci.wrapMode = TextureWrapMode.Clamp;
                ci.maxTextureSize = 4096;
                ci.textureCompression = TextureImporterCompression.CompressedHQ;
                var settings = new TextureImporterSettings();
                ci.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.Tight;
                settings.spriteGenerateFallbackPhysicsShape = false;
                ci.SetTextureSettings(settings);
                ci.SaveAndReimport();

                var factory = new SpriteDataProviderFactories();
                factory.Init();
                var dp = factory.GetSpriteEditorDataProviderFromObject(ci);
                dp.InitSpriteEditorDataProvider();
                var existing = dp.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);
                var rects = new List<SpriteRect>();
                foreach (var clip in data.clips)
                    foreach (var d in clip.drawings)
                    {
                        if (d.page != pi) continue;
                        rects.Add(new SpriteRect
                        {
                            name = d.name,
                            rect = new Rect(d.rect[0], d.rect[1], d.rect[2], d.rect[3]),
                            alignment = SpriteAlignment.Custom,
                            pivot = new Vector2(d.pivot[0], d.pivot[1]),
                            spriteID = existing.TryGetValue(d.name, out var id) ? id : GUID.Generate(),
                        });
                    }
                dp.SetSpriteRects(rects.ToArray());
                var names = dp.GetDataProvider<ISpriteNameFileIdDataProvider>();
                names?.SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToArray());
                var sec = dp.GetDataProvider<ISecondaryTextureDataProvider>();
                if (sec != null)
                    sec.textures = maskTex != null
                        ? new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normalTex }, new SecondarySpriteTexture { name = "_ClassTex", texture = maskTex } }
                        : new[] { new SecondarySpriteTexture { name = "_NormalMap", texture = normalTex } };
                dp.Apply();
                ci.SaveAndReimport();
            }

            string cid = data.character;
            string artPath = $"{dir}/{char.ToUpper(cid[0]) + cid.Substring(1)}Art.asset";
            var art = AssetDatabase.LoadAssetAtPath<CharacterArt>(artPath);
            if (art == null) { art = ScriptableObject.CreateInstance<CharacterArt>(); AssetDatabase.CreateAsset(art, artPath); }
            art.CharacterId = cid;
            art.PixelsPerMetre = data.ppm;
            art.Clips.Clear();
            var sprites = new Dictionary<string, Sprite>();
            foreach (var page in data.pages)
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath($"{dir}/{page.color}"))
                    if (o is Sprite s) sprites[s.name] = s;
            foreach (var c in data.clips)
            {
                var clip = new AnimClip { Name = c.name, Loop = c.loop, SpeedMps = c.speed, StrideM = c.stride_m,
                                          Index = string.IsNullOrEmpty(c.index) ? "time" : c.index };
                foreach (var d in c.drawings)
                {
                    if (!sprites.TryGetValue(d.name, out var sp)) throw new Exception("missing sprite " + d.name);
                    clip.Drawings.Add(new Drawing
                    {
                        Sprite = sp, Hold = d.hold, Yaw = d.yaw, T = d.t, Planted = d.planted,
                        ScarfKnot = new Vector2(d.scarf[0], d.scarf[1]),
                        Feet = d.feet != null && d.feet.Length == 4 ? new Vector4(d.feet[0], d.feet[1], d.feet[2], d.feet[3]) : Vector4.zero,
                    });
                }
                art.Clips.Add(clip);
            }
            if (!string.IsNullOrEmpty(data.ink) && ColorUtility.TryParseHtmlString(data.ink, out var inkColour)) art.Ink = inkColour;
            art.Classes.Clear();
            if (data.classes != null)
                foreach (var c in data.classes)
                    art.Classes.Add(new CharacterArt.PaintClass { Name = c.name, Id = c.id, Srgb = new Color(c.rgb[0], c.rgb[1], c.rgb[2]) });
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            Debug.Log($"Ochrebound: imported {cid}: {art.Clips.Count} clips, {sprites.Count} sprites");
        }
    }
}
