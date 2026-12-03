using System.IO;
using NUnit.Framework;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>The painted recesses' data (tools/art/facade_relief.py, 3 Dec 2026): every crop the json lists exists, sits
    /// inside its plate, has the size the json says and imports as linear, uncompressed, mip-free data on every platform;
    /// every opening's back plane is the depth its spec gives; the street panels that both paint an opening agree on it
    /// across their overlap (one field, written into both); and the shaders that read it compile.</summary>
    public class FacadeReliefDataTests
    {
        const string Dir = "Assets/Ochrebound/Resources/Atmosphere/";

        static FacadeDepth.ReliefJ Data()
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Dir + "facade_relief.json");
            Assert.That(json, Is.Not.Null, "facade_relief.json is in Resources/Atmosphere");
            var d = JsonUtility.FromJson<FacadeDepth.ReliefJ>(json.text);
            Assert.That(d.plates, Is.Not.Null.And.Not.Empty); Assert.That(d.pockets, Is.Not.Null.And.Not.Empty);
            Assert.That(d.rmax, Is.GreaterThan(0.5f).And.LessThan(4f));
            return d;
        }

        /// <summary>The crop as shipped, read from the PNG itself (not the importer's copy): RGBA bytes, row 0 = the top.</summary>
        static (Color32[] px, int w, int h) Read(string file)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Assert.That(t.LoadImage(File.ReadAllBytes(Path.Combine(Application.dataPath, "..", Dir + file + ".png"))), Is.True, file);
            var px = t.GetPixels32(); int w = t.width, h = t.height;
            Object.DestroyImmediate(t);
            return (px, w, h);
        }

        [Test]
        public void EveryCropExistsSitsInsideItsPlateAndImportsAsData()
        {
            var d = Data();
            foreach (var p in d.plates)
            {
                var plate = AssetDatabase.LoadAssetAtPath<Texture2D>(p.texture);
                Assert.That(plate, Is.Not.Null, $"{p.file}: its plate {p.texture}");
                var path = Dir + p.file + ".png";
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.That(ti, Is.Not.Null, path);
                Assert.That(ti.sRGBTexture, Is.False, $"{p.file}: linear");
                Assert.That(ti.mipmapEnabled, Is.False, $"{p.file}: no mips");
                Assert.That(ti.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed), $"{p.file}: uncompressed");
                foreach (var platform in new[] { "Standalone", "WebGL" })
                {
                    var s = ti.GetPlatformTextureSettings(platform);
                    Assert.That(s.overridden && s.format == TextureImporterFormat.RGBA32, Is.True, $"{p.file}: RGBA32 on {platform}");
                }
                var (_, w, h) = Read(p.file);
                Assert.That(new[] { w, h }, Is.EqualTo(new[] { p.px[2], p.px[3] }), $"{p.file}: the size the json says");
                Assert.That(p.rect[0] >= 0f && p.rect[1] >= 0f && p.rect[2] <= 1f && p.rect[3] <= 1f && p.rect[2] > p.rect[0] && p.rect[3] > p.rect[1], Is.True, $"{p.file}: inside its plate");
                Assert.That(p.rect[2] - p.rect[0], Is.EqualTo(w / (float)plate.width).Within(1e-4f), $"{p.file}: rect width = crop / plate");
                Assert.That(string.IsNullOrEmpty(p.renderer) || string.IsNullOrEmpty(p.plane), Is.False, $"{p.file}: names its renderer and plane");
            }
        }

        [Test]
        public void EveryOpeningIsOneRigidBackPlaneAtItsOwnDepth()
        {
            var d = Data();
            foreach (var p in d.plates)
            {
                var (px, w, h) = Read(p.file);
                int inside = 0, wild = 0;
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i];
                    if (c.a == 0) { Assert.That(c.r, Is.EqualTo(0), $"{p.file}: depth only inside an outline"); continue; }
                    inside++;
                    if (c.r > c.a + 1) wild++;                        // nothing deeper than its own back plane
                }
                Assert.That(inside, Is.GreaterThan(500), $"{p.file}: has an opening");
                Assert.That(wild, Is.EqualTo(0), $"{p.file}: {wild} pixels deeper than their back plane");
            }
            foreach (var k in d.pockets)
            {
                Assert.That(k.depth, Is.InRange(0.2f, 1.2f), $"{k.name}: a door's reveal to an arch's passage");
                bool found = false;
                foreach (var p in d.plates)
                {
                    var (px, _, _) = Read(p.file);
                    byte want = (byte)Mathf.RoundToInt(k.depth / d.rmax * 255f);
                    foreach (var c in px) if (c.a == want || c.a == want - 1 || c.a == want + 1) { found = true; break; }
                    if (found) break;
                }
                Assert.That(found, Is.True, $"{k.name}: its back plane ({k.depth} m) is in a crop");
            }
        }

        /// <summary>Two street panels overlap where they meet (Panel 2 over Panel 1 from x 14.11 m): an opening both paint
        /// must have the same depth in both, or the part of the Door each one draws would slide by a different amount.</summary>
        [Test]
        public void OverlappingPanelsAgreeOnEveryRecess()
        {
            var d = Data();
            const float ppm = 4096f / (17.8197f + 0.8584f);
            var x0 = new System.Collections.Generic.Dictionary<string, float> { { "L4", -0.8584f }, { "L4 (panel 2)", 14.1116f }, { "L4 (panel 3)", 28.4635f }, { "L4 (panel 4)", 40.9528f } };
            int compared = 0;
            for (int a = 0; a < d.plates.Length; a++)
                for (int b = a + 1; b < d.plates.Length; b++)
                {
                    var A = d.plates[a]; var B = d.plates[b];
                    if (A.plane != "Plane L4" || B.plane != "Plane L4") continue;
                    var (pa, wa, ha) = Read(A.file); var (pb, wb, hb) = Read(B.file);
                    for (int y = 0; y < hb; y++)
                        for (int x = 0; x < wb; x++)
                        {
                            var cb = pb[(hb - 1 - y) * wb + x];            // GetPixels32 runs bottom-up
                            if (cb.a == 0) continue;
                            float wx = x0[B.renderer] + (B.px[0] + x + 0.5f) / ppm;
                            float fx = (wx - x0[A.renderer]) * ppm - 0.5f - A.px[0];
                            int ay = B.px[1] + y - A.px[1];
                            if (fx < 1 || fx >= wa - 2 || ay < 0 || ay >= ha) continue;
                            int ax = Mathf.RoundToInt(fx);
                            int best = 999;                                // the fields agree to within a pixel's rounding
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                var ca = pa[(ha - 1 - ay) * wa + ax + dx];
                                best = Mathf.Min(best, Mathf.Abs(ca.r - cb.r));
                            }
                            Assert.That(best, Is.LessThanOrEqualTo(2), $"{A.file} vs {B.file} at world x {wx:0.000}, row {ay}");
                            compared++;
                        }
                }
            Assert.That(compared, Is.GreaterThan(1000), "the Door is painted by two panels and was compared");
        }

        [Test]
        public void TheShadersThatReadTheReliefCompile()
        {
            foreach (var name in new[] { "Ochrebound/WorldLit", "Hidden/Ochrebound/BridgeDepth" })
            {
                var sh = Shader.Find(name);
                Assert.That(sh, Is.Not.Null, name);
                var msgs = ShaderUtil.GetShaderMessages(sh);
                foreach (var m in msgs) Assert.That(m.severity, Is.Not.EqualTo(UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error), $"{name}: {m.message} ({m.file}:{m.line})");
                Assert.That(ShaderUtil.ShaderHasError(sh), Is.False, $"{name} has a compile error");
            }
            var wl = Shader.Find("Ochrebound/WorldLit");
            Assert.That(wl.FindPropertyIndex("_ReliefTex"), Is.GreaterThanOrEqualTo(0), "WorldLit exposes _ReliefTex (default black: a wall)");
            Assert.That(wl.GetPropertyTextureDefaultName(wl.FindPropertyIndex("_ReliefTex")), Is.EqualTo("black"));
        }
    }
}
