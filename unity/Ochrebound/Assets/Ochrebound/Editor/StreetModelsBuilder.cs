using System.Collections.Generic;
using Ochrebound.Core.Performance;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Real objects for the painted street (2 Dec 2026, owner: "add more elements inside of this world ... downloading
    /// online ... smart work"). Fourteen CC0 models came from Poly Haven (Assets/Ochrebound/Models3D, CREDITS.json); this
    /// stands the chosen ones on the street, each where its trade is: brass by the forge (the fire lights it), a lidded
    /// basket and a potted plant by the alley stairs, lemons beside the scribe, the stoneware pot at the potter's stall, a
    /// spinning wheel by the dyer's rack, a clay planter, a jug and a leafy plant along the quiet wall. Ground props only
    /// (nothing balanced on a painted table), behind the children (order -20, z behind theirs), each with a soft contact
    /// shadow, each turning with the camera (StreetModel3D). Heavy meshes step out below Balanced.
    ///     Ochrebound.EditorTools.StreetModelsBuilder.Build()   (the Hero Frame scene open, not playing; saves it)
    /// </summary>
    public static class StreetModelsBuilder
    {
        const string ScenePath = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";
        const string Dir = "Assets/Ochrebound/Models3D";
        const string RootName = "Street models (Poly Haven CC0)";
        const int Order = -20;

        struct Place
        {
            public string Id, Name; public float X, Height, Yaw; public QualityTier Tier;
            public Place(string id, string name, float x, float height, float yaw, QualityTier tier = QualityTier.Eco)
            { Id = id; Name = name; X = x; Height = height; Yaw = yaw; Tier = tier; }
        }

        static readonly Place[] Street =
        {
            new Place("brass_pot_01", "Brass pot by the forge", 18.55f, 0.40f, 20f),
            new Place("brass_vase_03", "Brass vase by the forge", 18.9f, 0.52f, -10f),
            new Place("wicker_basket_02", "Lidded basket at the alley stairs", 25.05f, 0.46f, 12f),
            new Place("potted_plant_01", "Potted plant at the alley stairs", 25.85f, 1.05f, 30f, QualityTier.PainterlyHigh),
            // the lemons stood at 32.55 until the live build showed the well's puddle (StreetAtmosphere, order 8) washing
            // over them; the stoneware pot at 36.45 stood in the well's depth lane, where Kai, walking behind the well, was
            // drawn standing on it (2 Dec, live). Build() now refuses both kinds of spot.
            new Place("wicker_basket_01", "Basket of lemons before the scribe's table", 31.45f, 0.17f, -8f),
            new Place("spinning_wheel_01", "Spinning wheel by the dyer's rack", 40.15f, 1.0f, 75f, QualityTier.Balanced),
            new Place("planter_pot_clay", "Clay planter by the reader's wall", 51.85f, 0.42f, 0f),
            new Place("ceramic_vase_04", "Jug by the quiet wall", 56.45f, 0.52f, -35f),
            new Place("potted_plant_02", "Leafy plant before the walled-up arch", 57.40f, 0.92f, 10f, QualityTier.Balanced),
            new Place("painted_wooden_stool", "Pomegranates on a stool by the reader's wall", 52.5f, 0.50f, 15f),
        };

        public static string Build()
        {
            if (EditorApplication.isPlaying) return "refused: playing";
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "refused: open " + ScenePath;
            var l4 = GameObject.Find("Plane L4");
            if (l4 == null) return "refused: no Plane L4";
            var old = l4.transform.Find(RootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject(RootName).transform;
            root.SetParent(l4.transform, false);
            var shader = Shader.Find("Ochrebound/StreetModel");
            if (shader == null) return "refused: shader Ochrebound/StreetModel not compiled";
            var shadowSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Ochrebound/Art/World/actors/contact_shadow.png");
            Physics2D.SyncTransforms();
            var log = new System.Text.StringBuilder();
            foreach (var p in Street)
            {
                var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/{p.Id}/{p.Id}_1k.fbx");
                if (fbx == null) { log.Append($"MISSING {p.Id}\n"); continue; }
                var holder = new GameObject(p.Name);
                holder.transform.SetParent(root, false);
                var model = (GameObject)Object.Instantiate(fbx, holder.transform);
                model.name = p.Id;
                int tris = Dress(model, p.Id, shader);
                // measure as imported, holder at the origin, unturned
                holder.transform.localPosition = Vector3.zero; holder.transform.localRotation = Quaternion.identity; holder.transform.localScale = Vector3.one;
                var b = Bounds(model);                                          // the holder sits at the origin: world = local here
                model.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);   // foot centre on the holder
                float k = p.Height / Mathf.Max(1e-4f, b.size.y);
                if (p.Id == "wicker_basket_01") AddLemons(holder.transform, shader, b, k);
                if (p.Id == "painted_wooden_stool") AddPomegranates(holder.transform, shader, b, k);
                holder.transform.localScale = Vector3.one * k;
                float ground = Ground(p.X, out string hit);
                float reach = 0.5f * Mathf.Max(b.size.x, b.size.z) * k;                         // its footprint's radius once scaled
                string clash = Clash(p.X, reach);
                if (clash != null) { Object.DestroyImmediate(holder); log.Append($"REFUSED {p.Name} at x {p.X:F2}: {clash}\n"); continue; }
                // wholly behind the children's plane, also with its top tipped toward the eye (StreetModel3D.MaxPitch)
                holder.transform.position = new Vector3(p.X, ground, 0.05f + reach + p.Height * Mathf.Sin(10f * Mathf.Deg2Rad));
                var sm = holder.AddComponent<StreetModel3D>();
                sm.BaseYaw = p.Yaw; sm.MinTier = p.Tier;
                sm.Face(new Vector3(p.X, ground + 2f, -10f));
                if (shadowSprite != null) Shadow(holder.transform, root, shadowSprite, p.X, ground, 2f * reach * 1.25f);
                log.Append($"{p.Name}: x {p.X:F2} ground {ground:F3} ({hit}) height {p.Height} m (x{k:F3} of {b.size.y:F3}) footprint {2f * reach:F2} m, {tris} tris, tier {p.Tier}\n");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return log.ToString();
        }

        /// <summary>Every renderer on the street's order, each material slot on Ochrebound/StreetModel with its own colour
        /// map (leaves cut out and two-sided). Returns the triangle count.</summary>
        static int Dress(GameObject model, string id, Shader shader)
        {
            int tris = 0;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.sortingOrder = Order;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = Material(id, mats[i] != null ? mats[i].name : "", shader);
                r.sharedMaterials = mats;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
            }
            return tris;
        }

        static Material Material(string id, string slot, Shader shader)
        {
            bool leafSlot = slot.ToLowerInvariant().Contains("leaves") || slot.ToLowerInvariant().Contains("leaf");
            bool wild = id == "periwinkle_plant" || id == "shrub_01";            // all foliage: its alpha merged into the colour PNG
            bool leaves = leafSlot || wild;
            string part = wild ? "" : leafSlot ? "leaves" : (slot.ToLowerInvariant().Contains("pot") && id.StartsWith("potted_plant") ? "pot" : "");
            string tex = part == "" ? $"{Dir}/{id}/textures/{id}_diff_1k.jpg" : $"{Dir}/{id}/textures/{id}_{part}_diff_1k.png";
            string matPath = $"{Dir}/{id}/{id}{(part == "" ? "" : "_" + part)}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, matPath); }
            m.shader = shader;
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(tex) ?? AssetDatabase.LoadAssetAtPath<Texture2D>(tex.Replace(".jpg", ".png"));
            if (t == null) Debug.LogWarning($"[Ochrebound] street model {id}: no colour map at {tex}");
            m.SetTexture("_MainTex", t);
            m.SetFloat("_Cutoff", leaves ? 0.45f : 0f);
            // per object (2 Dec stills): Poly Haven's brass albedo is its pale specular colour, so it is laid in as gold with
            // a hard glint; the white jug a cream glaze (no stark white in a sunlit ochre street); the dark wood and wicker
            // raised to the street's key; wicker and the glazed pot kept near their own colour (saturation pushed them
            // to plastic yellow and olive)
            bool brass = id.StartsWith("brass"), wicker = id.StartsWith("wicker");
            m.SetFloat("_Spec", brass ? 1.1f : id.StartsWith("ceramic") ? 0.35f : 0f);
            m.SetFloat("_Gloss", brass ? 22f : 28f);
            m.SetColor("_Tint", brass ? new Color(1f, 0.80f, 0.42f)
                              : id == "ceramic_vase_04" ? new Color(0.93f, 0.80f, 0.60f)
                              : id == "wicker_basket_01" ? new Color(1.2f, 1.05f, 0.8f)
                              : id == "painted_wooden_stool" ? new Color(1.05f, 0.97f, 0.88f) : Color.white);
            m.SetFloat("_Exposure", brass ? 1.0f : id == "wicker_basket_01" || id == "spinning_wheel_01" ? 1.45f : 1.15f);
            m.SetFloat("_Saturation", wicker || id == "ceramic_pot" ? 1.1f : id == "painted_wooden_stool" || id == "carved_wooden_plate" ? 1.2f : 1.5f);
            m.SetFloat("_Cull", leaves ? 0f : 2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A basket filled to the top with lemons (the lemon model at a real 9 cm): a lower layer under the rim and
        /// a crown of three whose tops stand above it, as a market basket is heaped (a lemon resting on its floor is lost
        /// below the rim from the street's low eye).</summary>
        static void AddLemons(Transform holder, Shader shader, Bounds b, float k)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/lemon/lemon_1k.fbx");
            if (fbx == null) return;
            // (x, z) as fractions of the basket's width and depth, and the layer: 0 under the rim, 1 the crown
            var spots = new[] { new Vector3(-0.26f, 0f, 0.2f), new Vector3(0.24f, 0f, 0.18f), new Vector3(-0.22f, 0f, -0.2f), new Vector3(0.25f, 0f, -0.22f),
                                new Vector3(-0.12f, 1f, 0.05f), new Vector3(0.16f, 1f, -0.04f), new Vector3(0.02f, 1f, 0.22f) };
            float rim = b.size.y;                                                // the foot is on the holder: the rim is its height
            for (int i = 0; i < spots.Length; i++)
            {
                var lemon = (GameObject)Object.Instantiate(fbx, holder);
                lemon.name = "lemon";
                Dress(lemon, "lemon", shader);
                lemon.transform.localPosition = Vector3.zero; lemon.transform.localScale = Vector3.one;
                lemon.transform.localRotation = Quaternion.Euler(0f, 53f * i, 90f * (i % 2)) * fbx.transform.localRotation;   // turned before it is measured
                var lb = Bounds(lemon);
                float s = 0.09f / k / Mathf.Max(1e-4f, Mathf.Max(lb.size.x, Mathf.Max(lb.size.y, lb.size.z)));
                lemon.transform.localScale = Vector3.one * s;
                lb = Bounds(lemon);
                float h = lb.size.y;
                float bottom = spots[i].y > 0.5f ? rim - 0.4f * h : rim - 1.05f * h;
                var at = new Vector3(spots[i].x * b.size.x, bottom, spots[i].z * b.size.z);
                lemon.transform.localPosition += at - new Vector3(lb.center.x, lb.min.y, lb.center.z);
            }
        }

        /// <summary>A carved wooden plate on the stool's seat and five pomegranates on it (real sizes: a 30 cm plate,
        /// 9 cm fruit), a seller's stool left by the wall.</summary>
        static void AddPomegranates(Transform holder, Shader shader, Bounds b, float k)
        {
            var plate = Put(holder, "carved_wooden_plate", shader, k, 0.30f, true, new Vector3(0f, b.size.y, 0f), Quaternion.Euler(0f, 30f, 0f));
            if (plate == null) return;
            var pb = Bounds(plate);
            float rest = pb.min.y + 0.35f * pb.size.y;                           // in the dish, not on its rim
            float w = pb.size.x;
            var spots = new[] { new Vector3(-0.2f, 0f, 0.1f), new Vector3(0.18f, 0f, 0.14f), new Vector3(0.02f, 0f, -0.2f), new Vector3(-0.16f, 0f, -0.14f),
                                new Vector3(0.0f, 1f, 0.0f) };
            for (int i = 0; i < spots.Length; i++)
            {
                float y = spots[i].y > 0.5f ? rest + 0.06f / k : rest;           // the fifth rests on the four
                Put(holder, "food_pomegranate_01", shader, k, 0.09f, false, new Vector3(spots[i].x * w, y, spots[i].z * w), Quaternion.Euler(20f * (i % 3), 67f * i, 0f));
            }
        }

        /// <summary>Another model inside a holder at real size (metres once the holder takes its scale k): turned first,
        /// then measured, then its foot centre set on <paramref name="foot"/> (holder space, unscaled).</summary>
        static GameObject Put(Transform holder, string id, Shader shader, float k, float size, bool sizeIsWidth, Vector3 foot, Quaternion turn)
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/{id}/{id}_1k.fbx");
            if (fbx == null) { Debug.LogWarning($"[Ochrebound] street model {id}: no FBX"); return null; }
            var go = (GameObject)Object.Instantiate(fbx, holder);
            go.name = id;
            Dress(go, id, shader);
            // keep the file's own root turn (Unity's Z-up to Y-up correction): replacing it stood the plate on its edge
            go.transform.localPosition = Vector3.zero; go.transform.localScale = Vector3.one; go.transform.localRotation = turn * fbx.transform.localRotation;
            var gb = Bounds(go);
            float m = sizeIsWidth ? Mathf.Max(gb.size.x, gb.size.z) : gb.size.y;
            go.transform.localScale = Vector3.one * (size / k / Mathf.Max(1e-4f, m));
            gb = Bounds(go);
            go.transform.localPosition += foot - new Vector3(gb.center.x, gb.min.y, gb.center.z);
            return go;
        }

        static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>Why a prop cannot stand at x (null when it can). A model is drawn below the children by order and
        /// in front of them only by depth, so it must never stand where they walk behind things (StreetDepthLane: their
        /// body is drawn up the paving and would stand on it) or under a runtime overlay drawn above the paving (the
        /// well's puddle, StreetAtmosphere, order 8).</summary>
        static string Clash(float x, float reach)
        {
            var lane = Object.FindFirstObjectByType<StreetDepthLane>();
            if (lane != null && lane.Features != null)
                foreach (var f in lane.Features)
                    if (x + reach > f.X0 - f.Ramp && x - reach < f.X1 + f.Ramp)
                        return $"inside the depth lane '{f.Name}' ({f.X0 - f.Ramp:F2}..{f.X1 + f.Ramp:F2})";
            float half = StreetAtmosphere.PuddleWidth * 0.5f;
            if (x + reach > StreetAtmosphere.PuddlePos.x - half && x - reach < StreetAtmosphere.PuddlePos.x + half)
                return "under the well's puddle";
            return null;
        }

        /// <summary>The street's walking surface under x: the highest solid (non-trigger) collider top below the eaves.</summary>
        static float Ground(float x, out string what)
        {
            what = "none"; float best = float.NegativeInfinity;
            foreach (var h in Physics2D.RaycastAll(new Vector2(x, 4.2f), Vector2.down, 6f))
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                if (h.point.y > best) { best = h.point.y; what = h.collider.name; }
            }
            return float.IsNegativeInfinity(best) ? 1.85f : best;
        }

        static void Shadow(Transform holder, Transform root, Sprite sprite, float x, float ground, float width)
        {
            var go = new GameObject("Contact shadow");
            go.transform.SetParent(holder.parent, false);
            go.transform.SetSiblingIndex(holder.GetSiblingIndex());
            go.transform.position = new Vector3(x, ground + 0.01f, 0.02f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = Order - 1;
            sr.color = new Color(1f, 1f, 1f, 0.55f);
            var s = sprite.bounds.size;
            go.transform.localScale = new Vector3(width / s.x, width * 0.16f / s.y, 1f);
        }
    }
}
