using System;
using System.Collections.Generic;
using System.IO;
using Ochrebound.Game;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The living painting (owner, 23 Nov: "nothing in the background may feel frozen"): everything the Hero Frame world
    /// adds on top of the painted planes and cut-outs. One air (GlobalWindField over the Core WindField), drifting cloud
    /// shadows, god rays through the canopy and arches, Verlet lanterns, ropes and cloth, gliding sky-ships, wisps of
    /// cloud, the far towers' pennants, tiny walkers on the high aqueduct, more ink birds both behind and before the
    /// arches, falling jasmine, the heat over the forge and the oven, sawdust at the carpenter's bench, the potter's
    /// wheel turning, lens pollen in front of everything, and the lo-fi music (the only sound).
    /// </summary>
    public static partial class HeroFrameBuilder
    {
        [Serializable] class FlagJ { public string file, plane; public int panel; public int[] rect_px; public int origin_x; }
        [Serializable] class LivingJ { public string[] petals, walkers; public FlagJ[] flags; }

        const string LivingDir = Dir + "/living";

        /// <summary>Range of plane-local x that any camera position on the street can show for a plane of this factor.</summary>
        static Vector2 VisibleLocal(float factor, float refX, float wmAll, float halfW)
        {
            float camMax = Mathf.Max(refX, wmAll - halfW);
            return new Vector2(refX - halfW, camMax + halfW - (camMax - refX) * factor);
        }

        /// <summary>A painted cut-out on a Verlet cloth grid, pinned along the top of each column (its line or pole).</summary>
        static VerletCloth2D Cloth(string name, string path, Transform host, Vector3 topCentre, Material mat, int order, float stiffness = 60f)
        {
            var read = new Texture2D(2, 2); read.LoadImage(File.ReadAllBytes(path));
            int TW = read.width, TH = read.height; var px = read.GetPixels32();
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default; ti.alphaIsTransparency = false; ti.mipmapEnabled = true; ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport();
            float cell = 10f;
            int cols = Mathf.Max(4, Mathf.RoundToInt(TW / cell)), rows = Mathf.Max(4, Mathf.RoundToInt(TH / cell));
            Vector3 L(float x, float y) => new Vector3((x - TW / 2f) / ppm, (-y) / ppm, 0f);         // origin: top centre
            bool Opaque(int i, int j)
            {
                if (i < 0 || j < 0 || i >= cols || j >= rows) return false;
                int x0 = TW * i / cols, x1 = Mathf.Min(TW, TW * (i + 1) / cols + 1), y0 = TH * j / rows, y1 = Mathf.Min(TH, TH * (j + 1) / rows + 1);
                for (int y = y0; y < y1; y += 2) for (int x = x0; x < x1; x += 2) if (px[(TH - 1 - y) * TW + x].a > 6) return true;
                return false;
            }
            var rest = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= cols; i++) { float x = TW * i / (float)cols, y = TH * j / (float)rows; rest.Add(L(x, y)); uv.Add(new Vector2(x / TW, 1f - y / TH)); }
            var op = new bool[cols, rows];
            for (int j = 0; j < rows; j++) for (int i = 0; i < cols; i++) { op[i, j] = Opaque(i, j); if (!op[i, j]) continue; int a = j * (cols + 1) + i, b = a + 1, c = a + cols + 1, d = c + 1; tris.AddRange(new[] { a, c, b, b, c, d }); }
            // each vertex column's pin: the first painted row touching it (the line, the pole), and one row below it
            var hang = new float[rest.Count];
            for (int i = 0; i <= cols; i++)
            {
                int first = -1;
                for (int j = 0; j < rows && first < 0; j++) if ((i > 0 && op[i - 1, j]) || (i < cols && op[i, j])) first = j;
                for (int j = 0; j <= rows; j++)
                {
                    int v = j * (cols + 1) + i;
                    hang[v] = first < 0 || j <= first + 1 ? 0f : (j - first - 1) * (TH / (float)rows) / ppm;
                }
            }
            var go = new GameObject($"Plate {name} (verlet cloth)"); go.transform.SetParent(host, false); go.transform.localPosition = topCentre;
            go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.sortingOrder = order;
            var vc = go.AddComponent<VerletCloth2D>();
            vc.Rest = rest.ToArray(); vc.Uv = uv.ToArray(); vc.Triangles = tris.ToArray(); vc.Cols = cols; vc.Rows = rows; vc.Hang = hang;
            vc.Texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path); vc.Stiffness = stiffness;
            vc.enabled = false; vc.enabled = true;
            return vc;
        }

        static VerletChain2D Chain(GameObject go, float length, float mass)
        {
            var w = go.GetComponent<WindSway>(); if (w != null) UnityEngine.Object.DestroyImmediate(w);
            var c = go.AddComponent<VerletChain2D>(); c.Length = length; c.Mass = mass; c.Segments = 3; c.Drag = 0.02f; c.MaxAngle = 18f;
            return c;
        }

        static Sprite LoadSprite(string path, Vector2 pivot, float ppu, bool premul = false)
            => File.Exists(path) ? WorldPainterly.Import(path, ppu, pivot, 2048, true, null, 512, premul) : null;

        static ParticleSystem Particles(string n, Vector2 at, Transform parent, int order, Material mat)
        {
            var go = new GameObject(n); go.transform.SetParent(parent, false); go.transform.position = new Vector3(at.x, at.y, 0f);
            var ps = go.AddComponent<ParticleSystem>(); var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.sortingOrder = order;
            var mm = ps.main; mm.loop = true; mm.prewarm = true; mm.simulationSpace = ParticleSystemSimulationSpace.World; return ps;
        }

        static Material TexMat(string name, string shader, string tex)
        {
            var m = Mat(name, shader);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
            if (t != null) m.mainTexture = t;
            EditorUtility.SetDirty(m); return m;
        }

        /// <summary>Everything that makes the frame live, added after the planes, cut-outs and lights are in place.</summary>
        [System.Serializable] class CloudItem { public string file; public int[] at_px; public int[] size_px; }
        [System.Serializable] class CloudList { public CloudItem[] items; }

        static void AddLiving(Dictionary<string, Transform> planes, Dictionary<string, int> planeOrder, Vector2 refCam, float Wm, float WmAll, float Hm,
                              Transform ishia, Transform kai, Material lit, Material litS, Material skyMat, Vector2 doorC, string maskR)
        {
            float halfW = Hm / 2f * 16f / 9f;
            // Panel 1's mid-town block (L3) belongs to Panel 1 only: Panels 2 and 3 have no plane at that depth, so it
            // fades out once the walk is well past its seam, where the nearer houses already hide most of it
            if (WmAll > Wm && planes.TryGetValue("L3", out var l3root))
            {
                var l3 = l3root.Find("L3");
                if (l3 != null)
                {
                    var cf = l3.gameObject.AddComponent<CameraFade>();
                    cf.From = Wm + 2.8f; cf.To = Wm + 8.8f;                 // camera x: Panel 1 ends at Wm (15.2 m)
                }
            }
            var living = File.Exists(LivingDir + "/living.json") ? JsonUtility.FromJson<LivingJ>(File.ReadAllText(LivingDir + "/living.json")) : new LivingJ();

            // the one air, published to every shader; the cloud shadows that drift over the stone
            var noisePath = LivingDir + "/fx/cloud_noise.png";
            if (AssetImporter.GetAtPath(noisePath) is TextureImporter nti)
            {
                nti.textureType = TextureImporterType.Default; nti.sRGBTexture = false; nti.wrapMode = TextureWrapMode.Repeat; nti.mipmapEnabled = true;
                nti.textureCompression = TextureImporterCompression.Uncompressed; nti.SaveAndReimport();
            }
            var gw = new GameObject("Global wind field").AddComponent<GlobalWindField>();
            gw.Ishia = ishia; gw.Kai = kai; gw.WorldX0 = -2f; gw.WorldWidth = WmAll + 4f;
            gw.CloudNoise = AssetDatabase.LoadAssetAtPath<Texture2D>(noisePath);
            lit.SetFloat("_CloudShadow", 0.075f); litS.SetFloat("_CloudShadow", 0.075f); skyMat.SetFloat("_CloudShadow", 0f);
            foreach (var m in new[] { "HeroFrame_Cutout", "HeroFrame_Wind", "HeroFrame_LeafWind" })
            {
                var mm = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + $"/{m}.mat");
                if (mm != null && mm.HasProperty("_CloudShadow")) mm.SetFloat("_CloudShadow", 0.075f);
            }

            // god rays: the low sun from the upper left through the canopy, the arch and the lanes, onto the Door
            var shaftSp = WorldPainterly.Import(ProjectSetup.Root + "/Art/World/fx/shaft.png", 100f, new Vector2(0.5f, 1f), 1024, true, null);
            var shaftMat = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/FxShaft.mat");
            if (shaftSp != null && shaftMat != null)
            {
                var rays = new[] { (doorC + new Vector2(-2.2f, 3.9f), 5.2f, 1.25f, 0.13f), (new Vector2(3.6f, 7.4f), 4.6f, 1.0f, 0.10f),
                                   (new Vector2(16.4f, 6.6f), 4.2f, 0.9f, 0.11f), (new Vector2(20.6f, 7.4f), 5.0f, 1.1f, 0.09f),
                                   (new Vector2(33.8f, 6.8f), 4.4f, 0.95f, 0.10f), (new Vector2(38.4f, 7.4f), 4.8f, 1.0f, 0.09f) };
                int k = 0;
                foreach (var (top, len, width, alpha) in rays)
                {
                    if (top.x > WmAll + 1f) continue;
                    var go = new GameObject($"God ray {k}"); go.transform.position = new Vector3(top.x, top.y, 0f);
                    go.transform.rotation = Quaternion.Euler(0, 0, 35f);            // the sun stands upper left: the beams fall to the right
                    go.transform.localScale = new Vector3(width / shaftSp.bounds.size.x, len / shaftSp.bounds.size.y, 1f);
                    var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = shaftSp; sr.sharedMaterial = shaftMat; sr.sortingOrder = -19;
                    var ls = go.AddComponent<LightShaft>(); ls.Alpha = alpha; ls.Period = 9f + 2.3f * k; ls.Phase = 0.17f * k;
                    ls.SkyFade = new Vector2(5.4f, 7.0f);   // whole in the street's air, gone against the open sky above the roofs
                    k++;
                }
            }

            // the cloud deck drifting on the wind (owner, 24 Nov: "the clouds should be moving; this is an actual earth"):
            // the far panorama's own painted clouds (tools/art/sky_clouds.py strip_clouds), each at its own height, size,
            // facing and pace, in front of the sky and its distant mountains, behind the hills; they wrap where no camera
            // of any width can see (the sky plane shows plane-local x -1.2 .. 17.6 m at 4:3-21:9)
            {
                var cj = ProjectSetup.Root + "/Art/HeroFrame/living/clouds/clouds.json";
                if (File.Exists(cj))
                {
                    var items = JsonUtility.FromJson<CloudList>("{\"items\":" + File.ReadAllText(cj) + "}").items;
                    var L0p = planes["L0"];
                    var rng = new System.Random(24112026);
                    int ci = 0;
                    for (int rep = 0; rep < 2; rep++)
                        foreach (var it in items)
                        {
                            var s = LoadSprite(ProjectSetup.Root + $"/Art/HeroFrame/living/clouds/{it.file}", new Vector2(0.5f, 0.5f), ppm);
                            if (s == null) continue;
                            float x = -6f + (ci + 0.5f) * (31f / (items.Length * 2)) + (float)(rng.NextDouble() - 0.5) * 1.2f;
                            // the band the clouds were painted in (canvas rows 190-700), a little varied
                            float yPx = it.at_px[1] + it.size_px[1] * 0.5f + (float)(rng.NextDouble() - 0.5) * 120f;
                            yPx = Mathf.Clamp(yPx, 240f, 640f);
                            var go = new GameObject($"Cloud {ci}"); go.transform.SetParent(L0p, false);
                            go.transform.localPosition = new Vector3(x, (plateH - (yPx - pad)) / ppm, 0f);
                            float sc = rep == 0 ? 1f : 0.72f + (float)rng.NextDouble() * 0.25f;
                            go.transform.localScale = new Vector3(rep == 0 ? sc : -sc, sc, 1f);       // the second set mirrored
                            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingOrder = planeOrder["L0"] + 1; sr.sharedMaterial = skyMat;
                            var d = go.AddComponent<SkyDrift>();
                            d.Speed = -(0.022f + 0.03f * (float)rng.NextDouble()) * (rep == 0 ? 1f : 0.8f);   // the wind blows east to west
                            d.MinX = -8f; d.MaxX = 25f; d.Bob = 0.015f; d.BobPeriod = 23f + 7f * (float)rng.NextDouble();
                            d.Roll = 0f; d.FadeEdge = 0f; d.Seed = 40 + ci;
                            ci++;
                        }
                }
            }

            // wisps of cloud crossing the sky (CC0 cloud paintings, faint), each wrapping round the whole sky
            var L0 = planes["L0"]; var r0 = VisibleLocal(L0.GetComponent<ParallaxLayer>().Factor, refCam.x, WmAll, halfW);
            var wisps = new[] { ("cloud_02", 2.6f, 6.75f, 3.4f, 0.04f), ("cloud_05", 9.2f, 7.05f, 2.8f, 0.03f), ("cloud_07", 14.6f, 6.35f, 3.1f, 0.05f) };
            int wn = 0;
            foreach (var (file, x, y, w, sp) in wisps)
            {
                var s = LoadSprite(ProjectSetup.Root + $"/Art/World/fx/clouds/{file}.png", new Vector2(0.5f, 0.5f), 200f);
                if (s == null) continue;
                var go = new GameObject($"Cloud wisp {wn}"); go.transform.SetParent(L0, false); go.transform.localPosition = new Vector3(x, y, 0f);
                go.transform.localScale = Vector3.one * (w / s.bounds.size.x);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sortingOrder = planeOrder["L0"] + 3; sr.sharedMaterial = ProjectSetup.SpriteUnlit;   // high wisps over the sky plane
                sr.color = new Color(1f, 0.98f, 0.95f, 0.32f);
                var d = go.AddComponent<SkyDrift>(); d.Speed = sp; d.MinX = r0.x - 4f; d.MaxX = r0.y + 4f; d.Bob = 0.02f; d.BobPeriod = 17f; d.Roll = 0f; d.FadeEdge = 2.5f; d.Seed = wn + 3;
                wn++;
            }

            // the far towers' pennants (cut from the planes and painted out of them), fluttering from their poles
            var flagMat = Mat("HeroFrame_Ripple_flag", "Ochrebound/SpriteLitRipple");
            flagMat.SetFloat("_Premul", 0f); flagMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            flagMat.SetFloat("_Amp", 0.05f); flagMat.SetFloat("_Freq", 2.6f); flagMat.SetFloat("_Speed", 1.9f); flagMat.SetFloat("_BandFrom", 0.05f); flagMat.SetFloat("_BandTo", 0.95f);
            flagMat.SetFloat("_Rise", 0f); flagMat.SetFloat("_BandAxis", 1f); flagMat.SetTexture("_MaskTex", AssetDatabase.LoadAssetAtPath<Texture2D>(maskR));
            foreach (var f in living.flags ?? Array.Empty<FlagJ>())
            {
                var s = LoadSprite(LivingDir + "/" + f.file, new Vector2(0f, 0.5f), ppm);
                if (s == null || !planes.ContainsKey(f.plane)) continue;
                var at = W(f.rect_px[0] + f.origin_x, (f.rect_px[1] + f.rect_px[3]) / 2f);
                var go = new GameObject($"Pennant (panel {f.panel})"); go.transform.SetParent(planes[f.plane], false); go.transform.localPosition = new Vector3(at.x, at.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sharedMaterial = flagMat; sr.sortingOrder = planeOrder[f.plane] + 3;
            }

            // tiny walkers on the lower grand aqueduct's deck (Upper City life, far above the old quarter)
            var L2 = planes["L2"];
            var deckA = W(1990f + pad, 765f + pad); var deckB = W(2870f + pad, 765f + pad);
            int wk = 0;
            foreach (var file in living.walkers ?? Array.Empty<string>())
            {
                var s = LoadSprite(LivingDir + "/far/" + file, new Vector2(0.5f, 0f), ppm);
                if (s == null) continue;
                var go = new GameObject($"Far walker {wk}"); go.transform.SetParent(L2, false); go.transform.localPosition = new Vector3(deckA.x, deckA.y, 0f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = s; sr.sharedMaterial = litS; sr.sortingOrder = planeOrder["L2"] + 2;
                var pw = go.AddComponent<PathWalker>(); pw.A = deckA; pw.B = deckB; pw.Speed = 0.11f + 0.025f * wk; pw.Pause = 3f + wk; pw.Offset = 0.31f * wk; pw.BobHeight = 0.004f;
                wk++;
            }

            // more of the painting's ink birds: a flock wheeling before the arches, one behind them, over the later panels
            var birdFrames = new List<Sprite>();
            for (int b = 0; b < 8; b++) { var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{Dir}/B_bird_{b}.png"); if (s != null) birdFrames.Add(s); }
            if (birdFrames.Count > 1)
            {
                birdFrames.Sort((a, b) => (b.rect.height / b.rect.width).CompareTo(a.rect.height / a.rect.width));
                var cyc = new List<Sprite>(birdFrames); for (int b = birdFrames.Count - 2; b > 0; b--) cyc.Add(birdFrames[b]);
                var r2 = VisibleLocal(L2.GetComponent<ParallaxLayer>().Factor, refCam.x, WmAll, halfW);
                float mid = (r2.x + r2.y) * 0.5f + 2.5f;
                var flocks = new[] { (new[] { new Vector2(mid - 4f, 4.4f), new Vector2(mid - 1f, 4.0f), new Vector2(mid + 2.5f, 4.25f), new Vector2(mid + 5f, 4.9f), new Vector2(mid + 2f, 5.5f), new Vector2(mid - 2.5f, 5.2f) }, planeOrder["L2"] + 4, 4, 1.0f),
                                     (new[] { new Vector2(mid + 3f, 5.2f), new Vector2(mid + 6.5f, 4.7f), new Vector2(mid + 9f, 5.0f), new Vector2(mid + 7f, 5.8f), new Vector2(mid + 4f, 5.9f) }, planeOrder["L2"] - 3, 3, 0.8f) };   // behind every L2 panel (they take L2 - 2 .. L2)
                int fl = 0;
                foreach (var (path, order, count, scale) in flocks)
                {
                    for (int n = 0; n < count; n++)
                    {
                        var go = new GameObject($"Bird (flock {fl}) {n}"); go.transform.SetParent(L2, false);
                        var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = cyc[0]; sr.sortingOrder = order; sr.sharedMaterial = litS;
                        go.transform.localScale = Vector3.one * scale * (0.85f + 0.08f * n);
                        var bf = go.AddComponent<BirdFlight>(); bf.Frames = cyc.ToArray(); bf.Path = path; bf.Speed = 0.5f + 0.05f * n; bf.Fps = 8f + n; bf.Offset = n * 0.13f + fl * 0.4f; bf.Seed = 11 + n + fl * 7;
                        go.transform.localPosition = path[n % path.Length];
                    }
                    fl++;
                }
            }

            // jasmine petals let go of the vines and drift down the street on the wind
            var petalMat = TexMat("HeroFrame_Petal", "Universal Render Pipeline/2D/Sprite-Unlit-Default", LivingDir + "/fx/petal_0.png");
            foreach (var vineName in new[] { "Plate vines", "Plate vines (panel 2)" })
            {
                var vine = GameObject.Find(vineName); if (vine == null) continue;
                var ps = Particles("Jasmine petals", (Vector2)vine.transform.position + new Vector2(0f, -0.4f), null, -24, petalMat);
                var mm = ps.main; mm.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f); mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.06f);
                mm.gravityModifier = 0.012f; mm.maxParticles = 30; mm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                var e = ps.emission; e.rateOverTime = 0.55f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.7f, 0.9f, 0.1f);
                var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);
                var no = ps.noise; no.enabled = true; no.strength = 0.08f; no.frequency = 0.35f;
                var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.08f), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) }); col.color = g;
                ps.gameObject.AddComponent<SmokeWind>().Gain = 0.22f;
            }

            // lens pollen: soft golden discs drifting in front of everything, on the foreground plane's parallax
            var bokehMat = TexMat("HeroFrame_Bokeh", "Ochrebound/SpriteAdditive", LivingDir + "/fx/bokeh.png");
            if (bokehMat.shader == null || bokehMat.shader.name != "Ochrebound/SpriteAdditive") bokehMat = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/FxAdditive.mat");
            {
                var ps = Particles("Lens pollen (bokeh)", new Vector2(WmAll * 0.5f, Hm * 0.5f), planes["L5"], 450, bokehMat);
                ps.transform.position = new Vector3(WmAll * 0.5f, Hm * 0.5f, 0f);
                var mm = ps.main; mm.simulationSpace = ParticleSystemSimulationSpace.Local; mm.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f); mm.startSpeed = 0f;
                mm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.24f); mm.startColor = new Color(1f, 0.88f, 0.62f, 0.16f); mm.maxParticles = Mathf.RoundToInt(40 * WmAll / Wm);
                var e = ps.emission; e.rateOverTime = 3f * WmAll / Wm; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(WmAll * 1.25f, Hm, 0.1f);
                var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.Local; v.x = new ParticleSystem.MinMaxCurve(0.03f, 0.09f); v.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.03f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.35f), new GradientAlphaKey(1, 0.65f), new GradientAlphaKey(0, 1) }); col.color = g;
            }

            // every smoke plume leans with the passing gusts
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps.name.Contains("smoke") && ps.GetComponent<SmokeWind>() == null) ps.gameObject.AddComponent<SmokeWind>();

            // the potter's wheel turning: a highlight sweeping round the thrown pot (Panel 3)
            var glowSp = WorldPainterly.Import(Dir + "/glow.png", 128f, new Vector2(0.5f, 0.5f), 256, false, null);
            if (glowSp != null && WmAll > 38f)
            {
                var pot = W(8937f + pad, 1040f + pad);
                var go = new GameObject("Potter's wheel glint"); go.transform.position = new Vector3(pot.x, pot.y, 0f); go.transform.localScale = new Vector3(0.022f, 0.07f, 1f);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = glowSp; sr.sortingOrder = -20; sr.color = new Color(1f, 0.9f, 0.75f, 0.14f);
                sr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/FxAdditive.mat");
                var d = go.AddComponent<SkyDrift>(); d.Speed = 0.22f; d.MinX = pot.x - 0.09f; d.MaxX = pot.x + 0.09f; d.Bob = 0f; d.Roll = 0f; d.FadeEdge = 0.05f;
            }

            // the sky-ships glide the whole horizon, starting where the painting put them, a faint wake of air behind each
            foreach (var n in new[] { "Plate ship_big", "Plate ship_small" })
            {
                var go = GameObject.Find(n); if (go == null) continue;
                var pl = go.GetComponent<PlateLife>(); if (pl != null) UnityEngine.Object.DestroyImmediate(pl);
                var rr = VisibleLocal(go.transform.parent.GetComponent<ParallaxLayer>().Factor, refCam.x, WmAll, halfW);
                bool big = n.EndsWith("big");
                var d = go.AddComponent<SkyDrift>(); d.Speed = big ? 0.16f : 0.11f; d.MinX = rr.x - 3.5f; d.MaxX = rr.y + 3.5f;
                d.Bob = big ? 0.035f : 0.028f; d.BobPeriod = big ? 6.5f : 5.1f; d.Roll = 0.7f; d.FadeEdge = 0f; d.Seed = n.Length;
                var ssr = go.GetComponent<SpriteRenderer>();
                if (glowSp != null && ssr != null)
                {
                    var wake = new GameObject("Wake"); wake.transform.SetParent(go.transform, false);
                    var b = ssr.sprite.bounds;
                    wake.transform.localPosition = new Vector3(b.min.x - b.size.x * 0.15f, b.min.y + b.size.y * 0.25f, 0f);
                    wake.transform.localScale = new Vector3(b.size.x * 1.4f / glowSp.bounds.size.x, b.size.y * 0.22f / glowSp.bounds.size.y, 1f);
                    var wsr = wake.AddComponent<SpriteRenderer>(); wsr.sprite = glowSp; wsr.sortingOrder = ssr.sortingOrder - 1; wsr.color = new Color(1f, 0.97f, 0.9f, 0.07f);
                    wsr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/FxAdditive.mat");
                }
            }

            // the pigeons watch the children (a sprint below sends them off on the painting's own flap cycle)
            if (birdFrames.Count > 1)
            {
                var cyc = new List<Sprite>(birdFrames); for (int b = birdFrames.Count - 2; b > 0; b--) cyc.Add(birdFrames[b]);
                foreach (var pb in UnityEngine.Object.FindObjectsByType<PerchedBird>(FindObjectsSortMode.None)) { pb.Watch = new[] { ishia, kai }; pb.FlapFrames = cyc.ToArray(); pb.FlapScale = 1.6f; }
            }
            foreach (var pf in UnityEngine.Object.FindObjectsByType<PigeonFlock>(FindObjectsSortMode.None)) pf.Watch = new[] { ishia, kai };

            // the lo-fi music: the only sound in the living world (owner, 23 Nov)
            var music = AssetDatabase.FindAssets("t:AudioClip", new[] { ProjectSetup.Root + "/Audio/Music" });
            if (music.Length > 0)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(music[0]));
                var mgo = new GameObject("Lo-fi music"); var src = mgo.AddComponent<AudioSource>();
                src.clip = clip; src.loop = true; src.playOnAwake = false; src.spatialBlend = 0f; src.volume = 0.7f; src.priority = 0;
                mgo.AddComponent<Ochrebound.Game.Audio.WebMusic>();       // plays at once; on the web, carries on the page's copy
            }
        }

        /// <summary>Hot air over a fire: a WorldLit patch of the plane's own texture with the heat warp on.</summary>
        static void Haze(string name, string planeDir, string json, float plateX0, float plateY0, float plateX1, float plateY1, Transform plane, int order, string maskR)
        {
            string tp = $"{planeDir}/L4.png", np = $"{planeDir}/L4_n.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp); if (tex == null) return;
            int ox = 0;
            if (json != null) { var pj = JsonUtility.FromJson<Panel2J>(File.ReadAllText(json)); ox = pj.origin_px[0]; }
            var read = new Texture2D(2, 2); read.LoadImage(File.ReadAllBytes(tp));
            float TW = read.width, TH = read.height; UnityEngine.Object.DestroyImmediate(read);
            // plate px -> this plane image's px (its canvas: pad round the plate, origin ox)
            float ix0 = plateX0 - ox + pad, ix1 = plateX1 - ox + pad, iy0 = plateY0 + pad, iy1 = plateY1 + pad;
            var go = new GameObject(name); go.transform.SetParent(plane, false);
            var bl = W(plateX0 + pad, plateY1 + pad); go.transform.localPosition = new Vector3(bl.x, bl.y, 0f);
            go.AddComponent<MeshFilter>(); var mr = go.AddComponent<MeshRenderer>(); mr.sortingOrder = order;
            mr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/HeroFrame_Plate.mat");
            var hp = go.AddComponent<HazePatch>(); hp.Plane = tex; hp.Normal = AssetDatabase.LoadAssetAtPath<Texture2D>(np); hp.Mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskR);
            hp.Size = new Vector2((plateX1 - plateX0) / ppm, (plateY1 - plateY0) / ppm);
            // rows counted up from the bottom: a plane may be padded at the top to GPU-compressible sizes (tools/art/pad4.py)
            float CH = plateH + 2f * pad, ps = PlaneScale();              // plane px -> texture px (tools/art/pad4.py)
            hp.Uv = Rect.MinMaxRect(ix0 * ps / TW, (CH - iy1) * ps / TH, ix1 * ps / TW, (CH - iy0) * ps / TH);
            hp.Strength = 0.0045f;
            hp.enabled = false; hp.enabled = true;
        }
    }
}
