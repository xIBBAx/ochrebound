using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// The town's background inhabitants (owner's Painterly 2D Environment Revamp, "bringing the world alive"), built from
    /// the painted cutout rigs in Art/World/actors (tools/art/figure_painter.py): townsfolk on the Back-Active plane behind
    /// the traveller (merchants, shoppers, a pair talking, a carrier of sheets; the town grows quiet past the stair),
    /// hooded runners on the mid plane's aqueduct and roofs, and a colossus hauling a monolith across the valley on its
    /// own plane between the far citadel and the mid aqueduct. Rebuilt with the scene; nothing here is hand-placed.
    /// </summary>
    public static class WorldLife
    {
        const string Actors = ProjectSetup.Root + "/Art/World/actors";

        [Serializable] class PartJ { public string name, bone, file; public int order; public float[] pivot; }
        [Serializable] class SkinJ { public float ppm; public PartJ[] parts; }
        [Serializable] class BoneJ { public string parent; public float[] pivot; }

        static Dictionary<string, BoneJ> bones;
        static Dictionary<string, SkinJ> skins;
        static string monolithFile, ropeFile; static float[] monolithPivot; static float monolithPpm;

        static bool Load()
        {
            var p = Actors + "/actors.json";
            if (!File.Exists(p)) return false;
            var txt = File.ReadAllText(p);
            bones = new Dictionary<string, BoneJ>(); skins = new Dictionary<string, SkinJ>();
            foreach (var b in new[] { "hips", "torso", "head", "arm_far_up", "arm_far_lo", "arm_near_up", "arm_near_lo", "leg_far_up", "leg_far_lo", "leg_near_up", "leg_near_lo" })
                bones[b] = JsonUtility.FromJson<BoneJ>(Obj(txt, $"\"{b}\":", txt.IndexOf("\"bones\"", StringComparison.Ordinal)));
            int si = txt.IndexOf("\"skins\"", StringComparison.Ordinal);
            foreach (var s in new[] { "merchant_a", "merchant_b", "shopper_a", "shopper_b", "talker_a", "talker_b", "worker_a", "runner", "giant" })
            {
                var o = Obj(txt, $"\"{s}\":", si);
                if (o != null) skins[s] = JsonUtility.FromJson<SkinJ>(o);
            }
            var mono = Obj(txt, "\"monolith\":", si);
            if (mono != null)
            {
                var mj = JsonUtility.FromJson<MonoJ>(mono); monolithFile = mj.file; monolithPivot = mj.pivot; monolithPpm = mj.ppm;
            }
            int ri = txt.IndexOf("\"rope\":", si, StringComparison.Ordinal);
            if (ri > 0) { int a = txt.IndexOf('"', ri + 7) + 1; ropeFile = txt.Substring(a, txt.IndexOf('"', a) - a); }
            return true;
        }

        [Serializable] class MonoJ { public string file; public float[] pivot; public float ppm; }

        static string Obj(string txt, string key, int from)
        {
            int i = txt.IndexOf(key, Math.Max(0, from), StringComparison.Ordinal);
            if (i < 0) return null;
            int s = txt.IndexOf('{', i), depth = 0;
            for (int k = s; k < txt.Length; k++)
            {
                if (txt[k] == '{') depth++;
                else if (txt[k] == '}' && --depth == 0) return txt.Substring(s, k - s + 1);
            }
            return null;
        }

        static Sprite Part(string file, float ppm, Vector2 pivot)
        {
            string path = ProjectSetup.Root + "/Art/World/" + file;
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti == null) return null;
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.spritePixelsPerUnit = ppm;
            ti.mipmapEnabled = true; ti.alphaIsTransparency = true; ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.filterMode = FilterMode.Bilinear; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 512;
            var s = new TextureImporterSettings(); ti.ReadTextureSettings(s);
            s.spriteAlignment = (int)SpriteAlignment.Custom; s.spritePivot = pivot; s.spriteMeshType = SpriteMeshType.Tight;
            ti.SetTextureSettings(s); ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>One figure: bones placed at their pivots (each relative to its parent's), painted parts on them.</summary>
        public static CutoutRig Rig(string skin, string name, Transform parent, Vector3 local, float scale, Material mat, int sortBase, float stepped = 0f)
        {
            if (!skins.TryGetValue(skin, out var sk)) return null;
            var root = new GameObject(name); root.transform.SetParent(parent, false);
            root.transform.localPosition = local; root.transform.localScale = Vector3.one * scale;
            var rig = root.AddComponent<CutoutRig>(); rig.Stepped = stepped;
            var made = new Dictionary<string, Transform>();
            Transform Bone(string b)
            {
                if (made.TryGetValue(b, out var t)) return t;
                var bj = bones[b];
                var par = string.IsNullOrEmpty(bj.parent) ? root.transform : Bone(bj.parent);
                var go = new GameObject(b).transform; go.SetParent(par, false);
                var pp = string.IsNullOrEmpty(bj.parent) ? Vector2.zero : new Vector2(bones[bj.parent].pivot[0], bones[bj.parent].pivot[1]);
                go.localPosition = new Vector3(bj.pivot[0] - pp.x, bj.pivot[1] - pp.y, 0f);
                made[b] = go; return go;
            }
            foreach (var b in bones.Keys) Bone(b);
            foreach (var pj in sk.parts)
            {
                var sp = Part(pj.file, sk.ppm, new Vector2(pj.pivot[0], pj.pivot[1]));
                if (sp == null) continue;
                var go = new GameObject(pj.name); go.transform.SetParent(made[pj.bone], false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sharedMaterial = mat; sr.sortingOrder = sortBase + pj.order;
                if (pj.name == "prop") rig.Prop = go.transform;
            }
            rig.Hips = made["hips"]; rig.Torso = made["torso"]; rig.Head = made["head"];
            rig.ArmFarUp = made["arm_far_up"]; rig.ArmFarLo = made["arm_far_lo"]; rig.ArmNearUp = made["arm_near_up"]; rig.ArmNearLo = made["arm_near_lo"];
            rig.LegFarUp = made["leg_far_up"]; rig.LegFarLo = made["leg_far_lo"]; rig.LegNearUp = made["leg_near_up"]; rig.LegNearLo = made["leg_near_lo"];
            return rig;
        }

        public static void Add(Transform body, Dictionary<string, Transform> layers, Ochrebound.Game.Audio.SoundBank bank, string worldArtJson)
        {
            if (!Load()) { Debug.LogWarning("Ochrebound: actors not painted yet (tools/art/figure_painter.py)"); return; }
            var old = GameObject.Find("Townsfolk"); if (old != null) UnityEngine.Object.DestroyImmediate(old);
            var town = new GameObject("Townsfolk").transform;
            var lit = ProjectSetup.SpriteLit;
            var shadowSp = Part("actors/contact_shadow.png", 256f, new Vector2(0.5f, 0.5f));
            int band = -40;
            Townsfolk Folk(string skin, Townsfolk.Role role, float x, float ground, bool right, float minX = 0, float maxX = 0, int seed = 1)
            {
                var rig = Rig(skin, $"{role} ({skin})", town, new Vector3(x, ground, 0f), 1f, lit, band, 0f);
                band += 8;                                                  // each figure its own draw band: they never interleave
                if (rig == null) return null;
                rig.FacingRight = right;
                if (shadowSp != null)                                     // grounded: a soft contact shadow at the feet
                {
                    var sh = new GameObject("Contact shadow"); sh.transform.SetParent(rig.transform, false);
                    sh.transform.localPosition = new Vector3(0.02f, 0.01f, 0f); sh.transform.localScale = new Vector3(0.55f, 0.5f, 1f);
                    var ssr = sh.AddComponent<SpriteRenderer>(); ssr.sprite = shadowSp; ssr.sharedMaterial = ProjectSetup.SpriteUnlit; ssr.sortingOrder = band - 12;
                }
                var tf = rig.gameObject.AddComponent<Townsfolk>();
                tf.Kind = role; tf.Rig = rig; tf.MinX = minX; tf.MaxX = maxX; tf.Seed = seed;
                return tf;
            }
            // the Paper Market at its afternoon trade (clear of the dyer, the board and the Presshouse window)
            Folk("merchant_a", Townsfolk.Role.Merchant, 2.4f, 0f, true, seed: 11);
            Folk("shopper_b", Townsfolk.Role.Shopper, 1.2f, 0f, true, 0.6f, 3.9f, 12);
            Folk("shopper_a", Townsfolk.Role.Shopper, 17.5f, 0f, false, 16.6f, 22.6f, 13);
            var ta = Folk("talker_a", Townsfolk.Role.Talker, 19.9f, 0f, true, seed: 14);
            var tb = Folk("talker_b", Townsfolk.Role.Talker, 20.75f, 0f, false, seed: 15);
            if (ta != null && tb != null) { ta.Partner = tb.transform; tb.Partner = ta.transform; }
            Folk("merchant_b", Townsfolk.Role.Merchant, 23.1f, 0f, false, seed: 16);
            // Kargah Row: a carrier of sheets between the workshops (the chalk slot at 53.6 is left clear)
            Folk("worker_a", Townsfolk.Role.Carrier, 49.2f, 1.6f, true, 47.4f, 52.2f, 17);
            Folk("talker_a", Townsfolk.Role.Merchant, 57.3f, 1.6f, false, seed: 18);
            // the town grows quiet past the stair: nobody on the Pillar terrace

            AddRunners(layers, worldArtJson);
            AddGiant(layers, bank);
        }

        static void AddRunners(Dictionary<string, Transform> layers, string art)
        {
            if (!layers.TryGetValue("mid", out var mid)) return;
            int i = art.IndexOf("\"ledges\":", StringComparison.Ordinal);
            if (i < 0) return;
            int a = art.IndexOf('[', i), depth = 0, e = a;
            for (int k = a; k < art.Length; k++) { if (art[k] == '[') depth++; else if (art[k] == ']' && --depth == 0) { e = k; break; } }
            var nums = art.Substring(a, e - a + 1).Replace("[", " ").Replace("]", " ").Split(new[] { ',', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                          .Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var ledges = new List<Vector3>();
            for (int k = 0; k + 2 < nums.Length; k += 3) ledges.Add(new Vector3(nums[k], nums[k + 1], nums[k + 2]));
            if (ledges.Count == 0) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/WorldLit_mid.mat");
            var root = new GameObject("Rooftop runners").transform; root.SetParent(mid, false);
            for (int r = 0; r < 3; r++)
            {
                var rig = Rig("runner", $"Runner {r}", root, Vector3.zero, 1.15f, mat, -49, 10f);
                if (rig == null) return;
                var rr = rig.gameObject.AddComponent<RooftopRunner>();
                rr.Rig = rig; rr.Ledges = ledges.ToArray(); rr.Seed = 31 + r * 7; rr.Speed = 3.0f + r * 0.3f;
            }
        }

        static void AddGiant(Dictionary<string, Transform> layers, Ochrebound.Game.Audio.SoundBank bank)
        {
            if (!skins.ContainsKey("giant")) return;
            // its own plane, sandwiched between the far citadel (15 %) and the mid aqueduct (40 %): 25 % scroll
            var plane = new GameObject("Layer giants").AddComponent<ParallaxLayer>();
            plane.Factor = 0.75f;
            float hv = CameraRigBuilder.BaseOrtho * 2f, camX0 = -6f + hv, camX1 = 108f - hv;
            var (sc, off) = ParallaxLayer.Fit(0.75f, -7f, 108f, camX0, camX1, hv, 0f, 1.0f, WorldBuilder.CamYRef);
            plane.Scale = sc; plane.Offset = off;
            plane.transform.localScale = new Vector3(sc, sc, 1f);
            float giantScale = 5.0f / (1.7f * sc);                     // ~5 m on screen: hood, shoulders and rope clear the aqueduct; the Copyhouse stays taller
            var mat = Mat("GiantHaze_body", 0.24f, 0.35f, 0.3f, 0.5f);
            var rig = Rig("giant", "Colossus", plane.transform, new Vector3(-4f, 0f, 0f), giantScale, mat, -57, 0f);
            if (rig == null) return;
            rig.FacingRight = true;
            var gs = rig.gameObject.AddComponent<GiantStride>();
            gs.Rig = rig; gs.StrideScale = giantScale; gs.MinX = -8f; gs.MaxX = 112f; gs.Bank = bank; gs.Height = 1.7f;
            if (monolithFile != null)
            {
                var msp = Part(monolithFile, monolithPpm, new Vector2(monolithPivot[0], monolithPivot[1]));
                var mono = new GameObject("Monolith"); mono.transform.SetParent(plane.transform, false);
                mono.transform.localPosition = new Vector3(-4f - giantScale * 1.6f, 0f, 0f); mono.transform.localScale = Vector3.one * giantScale * 0.9f;
                var msr = mono.AddComponent<SpriteRenderer>(); msr.sprite = msp; msr.sharedMaterial = Mat("GiantHaze_block", 0.46f, 0.7f, 0.0f, 0.9f); msr.sortingOrder = -58;
                gs.Monolith = mono.transform; gs.RopeLength = 2.2f;
            }
            if (ropeFile != null)
            {
                var rsp = Part(ropeFile, 64f, new Vector2(0.5f, 0.5f));
                var rope = new GameObject("Rope"); rope.transform.SetParent(plane.transform, false);
                rope.transform.localScale = new Vector3(1f, 0.05f / (0.0625f * sc), 1f);
                var rsr = rope.AddComponent<SpriteRenderer>(); rsr.sprite = rsp; rsr.sharedMaterial = mat; rsr.sortingOrder = -56;
                gs.Rope = rope.transform;
            }
            // backlit dust: soft warm puffs where the feet and the block meet the valley floor
            var dgo = new GameObject("Giant dust"); dgo.transform.SetParent(plane.transform, false);
            var ps = dgo.AddComponent<ParticleSystem>();
            var r = dgo.GetComponent<ParticleSystemRenderer>();
            var add = AssetDatabase.LoadAssetAtPath<Material>(ProjectSetup.Materials + "/FxAdditive.mat");
            r.sharedMaterial = add; r.sortingOrder = -55;
            var m = ps.main; m.loop = false; m.playOnAwake = false; m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.45f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.3f); m.startColor = new Color(1f, 0.84f, 0.6f, 0.22f); m.maxParticles = 120;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.4f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.25f); vel.y = new ParticleSystem.MinMaxCurve(0.08f, 0.3f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.6f, 1, 1.8f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                                             new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0, 1) });
            col.color = g;
            gs.Dust = ps;
        }

        static Material Mat(string name, float haze, float mistTop, float rim, float mist)
        {
            string path = ProjectSetup.Materials + $"/{name}.mat";
            var sh = Shader.Find("Ochrebound/GiantHaze");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            m.shader = sh; m.SetFloat("_Haze", haze); m.SetFloat("_MistTop", mistTop); m.SetFloat("_Rim", rim); m.SetFloat("_Mist", mist);
            m.SetFloat("_RimWidth", 2.5f); m.SetFloat("_RimFrom", 0.55f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
