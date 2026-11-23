using System.Collections.Generic;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Meadow Light air and light for the Sunlit Margin: warm sun shafts across the market, the Presshouse and the
    /// bridge (additive, breathing), sunlit motes drifting in front of the camera, a few curving wind ribbons, and white
    /// birds gliding across the cobalt sky. Rebuilt in place (old "World FX" removed) so it can run on the open scene.
    /// </summary>
    public static class WorldFx
    {
        const string Fx = ProjectSetup.Root + "/Art/World/fx";

        static Texture2D Tex(string file, bool clamp = true)
        {
            string path = $"{Fx}/{file}";
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti != null && (ti.textureType != TextureImporterType.Sprite || !ti.alphaIsTransparency))
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false; ti.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; ti.spritePixelsPerUnit = 128;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Mat(string name, string shader, Texture tex, float intensity)
        {
            string path = ProjectSetup.Materials + $"/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find(shader); m.mainTexture = tex; if (m.HasProperty("_Intensity")) m.SetFloat("_Intensity", intensity);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static void Add(Camera cam)
        {
            var old = GameObject.Find("World FX"); if (old != null) Object.DestroyImmediate(old);
            foreach (var n in new[] { "Sunlit motes", "Wind ribbons", "Birds" })
                for (var t = cam.transform.Find(n); t != null; t = cam.transform.Find(n)) Object.DestroyImmediate(t.gameObject);
            var root = new GameObject("World FX").transform;
            var shaftSp = AssetDatabase.LoadAssetAtPath<Sprite>($"{Fx}/shaft.png"); Tex("shaft.png");
            shaftSp = AssetDatabase.LoadAssetAtPath<Sprite>($"{Fx}/shaft.png");
            var add = Mat("FxAdditive", "Ochrebound/SpriteAdditive", Tex("mote.png"), 1f);
            var shaftMat = Mat("FxShaft", "Ochrebound/GodRay", shaftSp.texture, 1f);

            // crepuscular rays (Painterly revamp): tilted additive quads of scrolling stripy noise along the lighting bible's
            // sun, ~35 degrees above the horizon from the upper left, three or four in any view, never across open sky
            var bib = WorldPainterly.Bible();
            float tilt = 55f;
            if (bib != null && bib.sun_dir != null) tilt = Mathf.Atan2(-bib.sun_dir[0], bib.sun_dir[1]) * Mathf.Rad2Deg;
            var shafts = new (float x, float w, float a)[] { (1.0f, 2.2f, 0.16f), (5.6f, 3.0f, 0.13f), (10.4f, 2.4f, 0.15f), (16.8f, 3.2f, 0.12f), (22.0f, 2.2f, 0.14f),
                (31.5f, 3.0f, 0.16f), (37.0f, 2.4f, 0.13f), (43.0f, 2.8f, 0.15f), (50.5f, 3.0f, 0.14f), (56.5f, 2.4f, 0.12f), (62.5f, 2.6f, 0.13f),
                (70.5f, 3.0f, 0.12f), (78.0f, 2.6f, 0.11f), (86.0f, 3.0f, 0.12f), (94.0f, 2.6f, 0.11f), (101.0f, 2.8f, 0.1f) };
            var sroot = new GameObject("Sun shafts").transform; sroot.SetParent(root, false);
            for (int i = 0; i < shafts.Length; i++)
            {
                var (x, w, a) = shafts[i];
                var go = new GameObject($"Shaft {i}"); go.transform.SetParent(sroot, false);
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = shaftSp; sr.sharedMaterial = shaftMat; sr.sortingOrder = -38;   // in the air over the lower town, behind the street
                var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", new Color(1f, 0.88f, 0.66f, a)); sr.SetPropertyBlock(mpb);
                float gy = x < 24f ? 0f : x < 46f ? 1.6f : x < 64f ? 1.6f : 3.2f;
                go.transform.position = new Vector3(x, gy + 2.6f, 0); go.transform.localRotation = Quaternion.Euler(0, 0, tilt);
                go.transform.localScale = new Vector3(w / 1.5f, 8.5f / 6f, 1f);           // 1.5 m x 6 m sprite -> w x 8.5 m
                var ls = go.AddComponent<LightShaft>(); ls.Alpha = a; ls.Phase = i * 0.37f; ls.Period = 9f + i % 3 * 2.5f;
            }

            // clouds: CC0 "Clouds with Transparency" (WickedInsignia, OpenGameArt), re-toned sunlit white with periwinkle
            // undersides; a slow layer between the sky and the far town, drifting on the wind
            var croot = new GameObject("Clouds").AddComponent<ParallaxLayer>(); croot.transform.SetParent(root, false); croot.Factor = 0.9f; croot.VerticalFactor = 0.9f;
            var cloudFiles = new[] { "cloud_01", "cloud_02", "cloud_04", "cloud_05", "cloud_07", "cloud_09", "cloud_10" };
            var rng = new System.Random(11);
            for (int i = 0; i < 16; i++)
            {
                string f = cloudFiles[i % cloudFiles.Length];
                Tex($"clouds/{f}.png");
                var csp = AssetDatabase.LoadAssetAtPath<Sprite>($"{Fx}/clouds/{f}.png");
                var cgo = new GameObject($"Cloud {i}"); cgo.transform.SetParent(croot.transform, false);
                var csr = cgo.AddComponent<SpriteRenderer>(); csr.sprite = csp; csr.sharedMaterial = ProjectSetup.SpriteUnlit; csr.sortingOrder = -90;
                csr.color = new Color(1f, 0.93f, 0.83f, 0.78f);   // afternoon cumulus: warm cream lit sides (lighting bible)
                float s = 0.9f + (float)rng.NextDouble() * 1.1f;
                cgo.transform.localPosition = new Vector3(-12f + i * 9.5f + (float)rng.NextDouble() * 4f, 1.6f + (float)rng.NextDouble() * 2.6f, 0f);
                cgo.transform.localScale = new Vector3(s * (rng.NextDouble() < 0.5 ? -1f : 1f), s * 0.62f, 1f);
                var cd = cgo.AddComponent<CloudDrift>(); cd.Speed = 0.06f + (float)rng.NextDouble() * 0.08f; cd.MinX = -30f; cd.MaxX = 130f;
            }

            ParticleSystem Ps(string name, Transform parent, Material mat, int order)
            {
                var go = new GameObject(name); go.transform.SetParent(parent, false);
                var ps = go.AddComponent<ParticleSystem>();
                var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.sortingOrder = order; r.renderMode = ParticleSystemRenderMode.Billboard;
                var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = true; main.loop = true; main.prewarm = true;
                return ps;
            }

            // sunlit motes passing in front of everything (they follow the camera; the air stays put)
            var motes = Ps("Sunlit motes", cam.transform, add, 45);
            motes.transform.localPosition = new Vector3(0, 0, 9f);
            { var m = motes.main; m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f); m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f); m.startColor = new Color(1f, 0.86f, 0.6f, 0.65f); m.maxParticles = 160; }
            { var e = motes.emission; e.rateOverTime = 9f; }
            { var s = motes.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(20f, 9.5f, 0.1f); }
            { var v = motes.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.12f, 0.35f); v.y = new ParticleSystem.MinMaxCurve(-0.05f, 0.06f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); }
            { var n = motes.noise; n.enabled = true; n.strength = 0.18f; n.frequency = 0.25f; n.scrollSpeed = 0.1f; }
            { var c = motes.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.25f), new GradientAlphaKey(1, 0.75f), new GradientAlphaKey(0, 1) }); c.color = g; }

            // wind ribbons: a few long curving threads of moving air, very faint
            var ribbons = Ps("Wind ribbons", cam.transform, add, 44);
            ribbons.transform.localPosition = new Vector3(-10f, 1f, 9f);
            { var m = ribbons.main; m.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f); m.startSpeed = 0f; m.startSize = 0.02f; m.startColor = new Color(1f, 1f, 1f, 0.22f); m.maxParticles = 6; }
            { var e = ribbons.emission; e.rateOverTime = 0.35f; }
            { var s = ribbons.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(2f, 6f, 0.1f); }
            { var v = ribbons.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(3.2f, 4.4f); v.y = new ParticleSystem.MinMaxCurve(-0.2f, 0.3f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); }
            { var n = ribbons.noise; n.enabled = true; n.strength = 0.9f; n.frequency = 0.35f; n.scrollSpeed = 0.2f; n.damping = true; }
            { var t = ribbons.trails; t.enabled = true; t.lifetime = 0.55f; t.minVertexDistance = 0.08f; t.widthOverTrail = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.2f, 1, 1f)); t.dieWithParticles = true;
              var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0, 1) }); t.colorOverTrail = g; }
            ribbons.GetComponent<ParticleSystemRenderer>().trailMaterial = add;
            { var c = ribbons.colorOverLifetime; c.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) }); c.color = g; }

            // birds: small white flocks gliding high across the cobalt sky, behind the town (between far and mid)
            var birdTex = Tex("bird.png");
            var birdMat = Mat("FxBird", "Universal Render Pipeline/2D/Sprite-Unlit-Default", birdTex, 1f);
            var birds = Ps("Birds", cam.transform, birdMat, -55);
            birds.transform.localPosition = new Vector3(-13f, 2.6f, 20f);
            // dark against the bright afternoon air: the human-scale yardstick the giants are read against
            { var m = birds.main; m.startLifetime = 30f; m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.26f); m.startColor = new Color(0.24f, 0.21f, 0.3f, 0.85f); m.maxParticles = 24; }
            { var e = birds.emission; e.rateOverTime = 0f; e.SetBursts(new[] { new ParticleSystem.Burst(0f, 3, 5, 3, 21f) }); }
            { var s = birds.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(1.4f, 0.9f, 0.1f); }
            { var v = birds.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0.9f, 1.15f); v.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.05f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f); }
            { var n = birds.noise; n.enabled = true; n.strength = 0.08f; n.frequency = 0.15f; }
            { var ts = birds.textureSheetAnimation; ts.enabled = true; ts.numTilesX = 2; ts.numTilesY = 1; ts.cycleCount = 22; ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, 1)); }
            birds.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.World;
        }
    }
}
