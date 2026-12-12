using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ochrebound.Core.Progress;
using Ochrebound.Game;
using Ochrebound.Game.World;
using Ochrebound.Game.Menu;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Ochrebound.EditorTools
{
    /// <summary>
    /// Measures every piece of text the game draws, without rendering a frame (batch: tools/unity.sh typeaudit).
    /// Per text: the font file, em size in pixels at 1080p and 720p (world size through the scene's lens), the colour it
    /// is shown in and the colour actually painted behind it (sampled from the sprite under it, lit by the scene's
    /// global light), whether every character is in the font, whether it overflows its box, whether it sits inside the
    /// paper meant to hold it, and for camera-held type, whether it stays on screen at 4:3, 16:10, 16:9 and 21:9.
    /// Runtime-built text is laid out with its real content: the Atelier for both characters (fresh save), and every
    /// inspect line for both characters. Writes Logs/type_audit.json; tools/qa/type_check.py turns it into gates.
    /// </summary>
    public static class TypographyAudit
    {
        [Serializable] class Row
        {
            public string scene, path, font, text, backingFrom, role = "";
            public float fontSize, em1080, em720, alpha, overflow, lines, addedStrokeEm;
            public float[] color, backing;
            public bool anchored, decal, onPaper, fitsPaper = true;
            public string missing = "", note = "";
            public float[] safeMinMax;
            public float[] bounds;       // world x0, y0, x1, y1 of the drawn text   // worst viewport x0, x1, y0, y1 over the tested aspects (camera-held only)
        }
        [Serializable] class Capture
        {
            public string file, sha256;
            public int states;
        }
        [Serializable] class Report
        {
            public List<Row> rows = new List<Row>();
            public List<Capture> runtime = new List<Capture>();
        }

        // The live pages are constructed in Play Mode. Record exactly the per-glyph data the
        // editor measured, without materialising all of the character rectangles a second time.
        static Capture ReadCapture(string suite)
        {
            var name = suite + "-glyphs.jsonl";
            var path = Path.Combine(Application.dataPath, "../Logs", name);
            int states = File.ReadLines(path).Count();
            var result = File.ReadLines(Path.Combine(Application.dataPath, "../Logs", suite + "-checks.txt")).First();
            if (states == 0 || result != $"{states} measurements, 0 failures")
                throw new InvalidDataException($"Run TextNeverCollides first. {suite} recorded {result}");
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var data = File.OpenRead(path))
                return new Capture { file = name, states = states, sha256 = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant() };
        }

        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();

        public static void Run()
        {
            var rep = new Report();
            foreach (var suite in new[] { "desk", "pages", "calm", "extras", "keys" }) rep.runtime.Add(ReadCapture(suite));
            // Explicit allow-list. The historical build settings are not the WebGL player.
            foreach (var sc in new[] { HeroFrameBuilder.ScenePath, SelectSceneBuilder.ScenePath, GateRoomBuilder.ScenePath })
            {
                var scene = EditorSceneManager.OpenScene(sc, OpenSceneMode.Single);
                var cam = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                          .OrderByDescending(c => c.CompareTag("MainCamera")).FirstOrDefault();
                if (cam == null) continue;
                float ortho = cam.orthographicSize;
                var light = UnityEngine.Object.FindObjectsByType<Light2D>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                            .FirstOrDefault(l => l.lightType == Light2D.LightType.Global);
                Color lightMul = light != null ? light.color * light.intensity : Color.white;
                // everything visible for measuring (the scene is never saved)
                foreach (var go in scene.GetRootGameObjects()) foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
                // The three scene keys are disabled outside their reach. Force their
                // actual mesh here so the backing sample has a non-zero area.
                void ExposeKey(TextMeshPro key)
                {
                    if (key == null) return;
                    key.enabled = true;
                    TypeScale.StreetKey(key);
                }
                foreach (var stair in UnityEngine.Object.FindObjectsByType<DepthClimbPath>(FindObjectsInactive.Include))
                    ExposeKey(stair.Glyph);
                foreach (var arch in UnityEngine.Object.FindObjectsByType<HomeArch>(FindObjectsInactive.Include))
                {
                    ExposeKey(arch.GlyphW);
                    ExposeKey(arch.GlyphS);
                }
                if (sc == SelectSceneBuilder.ScenePath)
                    UnityEngine.Object.FindAnyObjectByType<CharacterSelect>().PrepareType();
                else if (sc == GateRoomBuilder.ScenePath)
                    foreach (var text in UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include))
                        TypeScale.World(text);
                var pauses = UnityEngine.Object.FindObjectsByType<PauseMenu>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var pm in pauses) pm.Show(PauseMenu.Page.Main);
                // runtime-built text, with its real content: Ishia's, then Kai's
                var atelierRows = UnityEngine.Object.FindObjectsByType<Atelier>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                var inspects = UnityEngine.Object.FindObjectsByType<InspectPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var who in new[] { "ishia", "kai" })
                {
                    var c = Catalog.Milestone1();
                    var p = new Progression(c);
                    foreach (var at in atelierRows) at.Render(c, p.State, who);
                    foreach (var ip in inspects) if (ip.Line != null) ip.Line.text = InspectPoint.LineFor(ip.Id, who);
                    var lane = UnityEngine.Object.FindObjectsByType<StoryLane>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
                    if (who == "ishia") Measure(rep, sc, cam, ortho, lightMul, "", t => t.GetComponentInParent<StoryLane>() == null);
                    else Measure(rep, sc, cam, ortho, lightMul, "kai",
                                 t => t.GetComponentInParent<Atelier>() != null || (t.name == "Line" && t.GetComponentInParent<InspectPoint>() != null));
                    // every inspect line as it is really read: in the story lane, slip fitted, footnote on the Pillars
                    if (lane != null)
                        foreach (var id in inspects.Select(i => i.Id).Distinct())
                        {
                            bool pillar = id.EndsWith("_door") || id.EndsWith("_shutter");
                            lane.Show(lane, InspectPoint.LineFor(id, who), pillar ? InspectPoint.IndependenceNote : null);
                            Measure(rep, sc, cam, ortho, lightMul, $"lane:{who}:{id}", t => t.GetComponentInParent<StoryLane>() != null);
                        }
                }
                foreach (var page in new[] { PauseMenu.Page.Settings, PauseMenu.Page.Controls })
                {
                    foreach (var pm in pauses) pm.Show(page);
                    Measure(rep, sc, cam, ortho, lightMul, "pause:" + page, t => t.GetComponentInParent<PauseMenu>() != null);
                }
            }
            var outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/type_audit.json"));
            File.WriteAllText(outPath, JsonUtility.ToJson(rep, true));
            Debug.Log($"Ochrebound type audit: {rep.rows.Count} scene texts and {rep.runtime.Sum(r => r.states)} runtime frames -> {outPath}");
        }

        static void Measure(Report rep, string scenePath, Camera cam, float ortho, Color lightMul, string tag, Func<TextMeshPro, bool> which)
        {
            var sprites = UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in UnityEngine.Object.FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (string.IsNullOrWhiteSpace(t.text) || t.font == null || !t.gameObject.activeInHierarchy || !which(t)) continue;
                t.ForceMeshUpdate(true, true);
                var row = new Row { scene = scenePath, path = PathOf(t.transform), font = FontFile(t.font), text = t.GetParsedText(), fontSize = t.fontSize };
                row.role = tag;
                // The enter cue retires before the exit cue appears inside the room.
                if (t.name == "S glyph" && t.GetComponentInParent<HomeArch>() != null) row.role = "inside";
                // PoseTitle fades the opening credits out before the candidate captions appear.
                // The runtime gate also measures both arrangements in all five aspect ratios.
                if (scenePath == SelectSceneBuilder.ScenePath && t.transform.parent == null &&
                    (t.name == "Version" || t.name == "Independence" || t.name == "Press any key"))
                    row.role = "opening";
                // TMP_SDF.shader shifts the threshold on both sides by
                // FaceDilate * ScaleRatioA * GradientScale / 2 atlas pixels.
                var mat = t.fontSharedMaterial;
                if (mat != null && mat.HasProperty(ShaderUtilities.ID_FaceDilate))
                    row.addedStrokeEm = mat.GetFloat(ShaderUtilities.ID_FaceDilate)
                        * mat.GetFloat(ShaderUtilities.ID_ScaleRatio_A) * mat.GetFloat(ShaderUtilities.ID_GradientScale)
                        / Mathf.Max(1, t.font.faceInfo.pointSize);
                float emWorld = t.fontSize * 0.1f * Mathf.Abs(t.transform.lossyScale.y);
                row.em1080 = emWorld * 1080f / (2f * ortho);
                row.em720 = emWorld * 720f / (2f * ortho);
                // labels that fade in (look prompts, inspect lines, footnotes, notices, place cards) all reach full
                // opacity: hierarchy is carried by ink colour (InkPalette), never by transparency
                row.alpha = t.color.a > 0.001f ? t.color.a : 1f;
                row.color = new[] { t.color.r, t.color.g, t.color.b };
                row.decal = t.name.IndexOf("stamp", StringComparison.OrdinalIgnoreCase) >= 0;
                row.lines = t.textInfo.lineCount;
                row.overflow = t.textWrappingMode == TextWrappingModes.NoWrap ? Mathf.Max(0f, t.preferredWidth - t.rectTransform.rect.width) : (t.isTextOverflowing ? 1f : 0f);
                // glyphs: in the font or its fallbacks
                if (!t.font.HasCharacters(row.text.Replace("\n", "").Replace("\u00AD", ""), out uint[] missing, true, false) && missing != null)
                    row.missing = string.Concat(missing.Distinct().Select(u => char.ConvertFromUtf32((int)u)));
                // world bounds of the drawn text
                var b = t.bounds; var corners = new[] { new Vector3(b.min.x, b.min.y), new Vector3(b.max.x, b.min.y), new Vector3(b.min.x, b.max.y), new Vector3(b.max.x, b.max.y) }
                    .Select(c => t.transform.TransformPoint(c)).ToArray();
                Vector3 wmin = new Vector3(corners.Min(c => c.x), corners.Min(c => c.y)), wmax = new Vector3(corners.Max(c => c.x), corners.Max(c => c.y));
                row.bounds = new[] { wmin.x, wmin.y, wmax.x, wmax.y };
                // what is painted behind it
                var back = Backing(t, sprites, (wmin + wmax) / 2f, wmin, wmax, lightMul, out string from, out SpriteRenderer under);
                row.backing = new[] { back.r, back.g, back.b };
                row.backingFrom = from ?? $"camera background";
                if (from == null) { var bg = cam.backgroundColor; row.backing = new[] { bg.r, bg.g, bg.b }; }
                row.onPaper = under != null && IsPaper(under);
                if (!row.onPaper)
                    foreach (var ps in sprites.Where(IsPaper))
                    {
                        var pb = ps.bounds;
                        if (pb.max.x < wmin.x || pb.min.x > wmax.x || pb.max.y < wmin.y || pb.min.y > wmax.y) continue;
                        row.note += $"paper {PathOf(ps.transform)} order {ps.sortingOrder} vs {t.sortingOrder} layer {ps.sortingLayerID}/{t.sortingLayerID} " +
                                    $"bounds {pb.min.x:0.00},{pb.min.y:0.00}..{pb.max.x:0.00},{pb.max.y:0.00} text {wmin.x:0.00},{wmin.y:0.00}..{wmax.x:0.00},{wmax.y:0.00} " +
                                    $"enabled {ps.enabled} sample {(Sample(ps, wmin, wmax).HasValue ? "ok" : "null")}; ";
                    }
                if (row.onPaper)
                {
                    var pb = under.bounds; const float m = 0.02f;
                    row.fitsPaper = wmin.x >= pb.min.x + m && wmax.x <= pb.max.x - m && wmin.y >= pb.min.y + m && wmax.y <= pb.max.y - m;
                    if (!row.fitsPaper) row.note += $"paper {pb.min.x:0.000},{pb.min.y:0.000}..{pb.max.x:0.000},{pb.max.y:0.000} text {wmin.x:0.000},{wmin.y:0.000}..{wmax.x:0.000},{wmax.y:0.000}; ";
                }
                // camera-held type: on screen at every common aspect
                var anchor = t.GetComponentInParent<ScreenAnchor>();
                if (anchor != null)
                {
                    row.anchored = true;
                    float x0 = 1, x1 = 0, y0 = 1, y1 = 0;
                    foreach (var aspect in new[] { 4f / 3f, 16f / 10f, 16f / 9f, 21f / 9f })
                    {
                        anchor.Place(ortho, aspect);
                        t.ForceMeshUpdate(true, true);
                        foreach (var c in new[] { new Vector3(t.bounds.min.x, t.bounds.min.y), new Vector3(t.bounds.max.x, t.bounds.max.y) })
                        {
                            var w = cam.transform.InverseTransformPoint(t.transform.TransformPoint(c));
                            float vx = w.x / (2f * ortho * aspect) + 0.5f, vy = w.y / (2f * ortho) + 0.5f;
                            x0 = Mathf.Min(x0, vx); x1 = Mathf.Max(x1, vx); y0 = Mathf.Min(y0, vy); y1 = Mathf.Max(y1, vy);
                        }
                    }
                    anchor.Place(ortho, 16f / 9f);
                    row.safeMinMax = new[] { x0, x1, y0, y1 };
                }
                rep.rows.Add(row);
            }
        }

        /// <summary>Place cards share one spot on screen but never show together: a card's text is judged on its own paper.</summary>
        static string CardOf(Transform t)
        {
            for (var x = t; x != null; x = x.parent) if (x.parent != null && x.parent.GetComponent<PlaceCards>() != null) return PathOf(x);
            return null;
        }

        static bool IsPaper(SpriteRenderer sr) => sr.sprite != null && sr.sprite.name == "slip";

        static Color Backing(TextMeshPro t, SpriteRenderer[] sprites, Vector3 centre, Vector3 wmin, Vector3 wmax, Color lightMul, out string from, out SpriteRenderer under)
        {
            from = null; under = null;
            int order = t.sortingOrder;
            string card = CardOf(t.transform);
            var cands = sprites.Where(s => s.sprite != null && s.enabled
                                           && (s.transform.parent == t.transform || s.transform.parent == null || !s.transform.parent.TryGetComponent<TextMeshPro>(out _)) && s.sortingOrder < order && s.sortingLayerID == t.sortingLayerID
                                           && (card == null || CardOf(s.transform) == null || CardOf(s.transform) == card)
                                           && (IsPaper(s) || s.color.a > 0.05f) && s.bounds.Contains(new Vector3(centre.x, centre.y, s.bounds.center.z)))
                               .OrderByDescending(s => s.sortingOrder).ToList();
            foreach (var s in cands)
            {
                var c = Sample(s, wmin, wmax);
                if (c == null) continue;           // transparent where the text is: look further back
                under = s;
                from = PathOf(s.transform);
                var col = c.Value * s.color;
                bool lit = s.sharedMaterial != null && s.sharedMaterial.shader != null && s.sharedMaterial.shader.name.Contains("Lit") && !s.sharedMaterial.shader.name.Contains("Unlit");
                if (lit) col *= lightMul;
                col.a = 1f;
                return col;
            }
            return Color.black;
        }

        /// <summary>Median colour of the sprite's opaque pixels under the text box (null if it is transparent there).</summary>
        static Color? Sample(SpriteRenderer s, Vector3 wmin, Vector3 wmax)
        {
            var tex = Readable(s.sprite.texture);
            if (tex == null) return null;
            var sp = s.sprite; var rect = sp.textureRect; float ppu = sp.pixelsPerUnit;
            var rs = new List<float>(); var gs = new List<float>(); var bs = new List<float>();
            for (int iy = 0; iy < 7; iy++)
                for (int ix = 0; ix < 13; ix++)
                {
                    var w = new Vector3(Mathf.Lerp(wmin.x, wmax.x, (ix + 0.5f) / 13f), Mathf.Lerp(wmin.y, wmax.y, (iy + 0.5f) / 7f), s.transform.position.z);
                    var l = s.transform.InverseTransformPoint(w);
                    if (s.flipX) l.x = -l.x;
                    float px = l.x * ppu + sp.pivot.x + rect.x, py = l.y * ppu + sp.pivot.y + rect.y;
                    if (px < rect.xMin || px >= rect.xMax || py < rect.yMin || py >= rect.yMax) continue;
                    float u = px / sp.texture.width, v = py / sp.texture.height;
                    var c = tex.GetPixelBilinear(u, v);
                    if (c.a < 0.5f) continue;
                    rs.Add(c.r); gs.Add(c.g); bs.Add(c.b);
                }
            if (rs.Count < 6) return null;
            float Med(List<float> a) { a.Sort(); return a[a.Count / 2]; }
            return new Color(Med(rs), Med(gs), Med(bs), 1f);
        }

        static Texture2D Readable(Texture2D src)
        {
            var path = AssetDatabase.GetAssetPath(src);
            if (string.IsNullOrEmpty(path) && src.isReadable) return src;
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return null;
            if (texCache.TryGetValue(path, out var t) && t != null) return t;
            var full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
            t = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);   // sRGB values, as authored
            t.hideFlags = HideFlags.HideAndDontSave;   // survives OpenScene's unload of unused assets
            if (!t.LoadImage(File.ReadAllBytes(full))) t = null;
            // a downscaled import keeps the same uv layout, so uv sampling on the full-size file is exact
            texCache[path] = t;
            return t;
        }

        static string FontFile(TMP_FontAsset f) => f.name.Replace(" SDF", "");

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (var x = t; x != null; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
