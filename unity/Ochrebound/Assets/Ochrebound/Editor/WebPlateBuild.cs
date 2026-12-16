using System.Collections.Generic;
using System.IO;
using Ochrebound.Game.Rendering;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Ochrebound.EditorTools
{
    // The layout tool exports empty distance layers to keep adjacent panels registered.
    // Release only their references on the build copy. Keep the authored transforms,
    // render order and material slots, including the mirrored edge copies.
    sealed class WebPlateBuild : IProcessSceneWithReport
    {
        public int callbackOrder => 0;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || report.summary.platform != BuildTarget.WebGL ||
                scene.path != HeroFrameBuilder.ScenePath) return;

            var blank = new Dictionary<string, bool>();
            int removed = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (renderer.sprite == null) continue;
                string path = AssetDatabase.GetAssetPath(renderer.sprite);
                if (path == ProjectSetup.Root + "/Art/HeroFrame/L1.png" && renderer.name == "L1")
                    BakeCover(renderer, path, new RectInt(0, 0, 3712, 1424), PlateCover.Plane.Ridge);
                if (path == ProjectSetup.Root + "/Art/HeroFrame/L2.png" && renderer.name == "L2")
                    BakeCover(renderer, path, new RectInt(0, 0, 2464, 1360), PlateCover.Plane.Town);
                if (path == ProjectSetup.Root + "/Art/HeroFrame/L4.png" && renderer.name == "L4")
                    BakeCover(renderer, path, new RectInt(192, 384, 912, 1456), PlateCover.Plane.Press);
                if (!path.StartsWith(ProjectSetup.Root + "/Art/HeroFrame/Panel", System.StringComparison.Ordinal)) continue;
                string layer = Path.GetFileNameWithoutExtension(path);
                if (layer != "L0" && layer != "L1" && layer != "L2") continue;
                if (renderer.transform.parent == null || renderer.transform.parent.name != "Plane " + layer) continue;
                if (!blank.TryGetValue(path, out bool empty))
                {
                    empty = IsEmpty(path);
                    blank.Add(path, empty);
                    if (empty) Debug.Log("[Ochrebound] Empty WebGL plate: " + path);
                }
                if (!empty) continue;
                renderer.sprite = null;
                removed++;
            }
            Debug.Log($"[Ochrebound] WebGL skipped {removed} empty sprite references");
        }

        // Source rectangles in bottom-left pixel coordinates, before filtering. If the
        // picture changes, a single translucent texel disables this entire optimization.
        static void BakeCover(SpriteRenderer plate, string path, RectInt box, PlateCover.Plane plane)
        {
            var art = plate.sprite;
            if (art.rect != new Rect(0, 0, 4096, 2048) || art.packed || art.pivot != Vector2.zero ||
                (int)PlateCover.InFrontOf(plate.sortingOrder) >= (int)plane || plate.sortingLayerID != 0 ||
                plate.sharedMaterial == null || plate.sharedMaterial.shader.name != "Ochrebound/WorldLit") return;
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(path)) || source.width != 4096 || source.height != 2048) return;
                if (!PlateCover.IsOpaque(source.GetPixels32(), source.width, box)) return;

                // Leave six full blocks on each side at mip 2 for filtering, block
                // compression, sample coverage, rounding and the sky's defocus.
                const int border = 96;
                float p = art.pixelsPerUnit;
                var area = Rect.MinMaxRect((box.xMin + border) / p, (box.yMin + border) / p,
                    (box.xMax - border) / p, (box.yMax - border) / p);
                var uv = Rect.MinMaxRect(box.xMin / art.rect.width, box.yMin / art.rect.height,
                    box.xMax / art.rect.width, box.yMax / art.rect.height);
                plate.gameObject.AddComponent<PlateCover>().Bake(plate, area, plane, uv);
                Debug.Log($"[Ochrebound] Opaque interior: {path} {box} border={border}");
            }
            finally { Object.DestroyImmediate(source); }
        }

        // Check the source before block compression. Even one faint painted pixel must
        // keep its entire plate. A failed decode or an opaque RGB image stays in the build.
        internal static bool IsEmpty(string path)
        {
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(path))) return false;
                foreach (var pixel in source.GetPixels32())
                    if (pixel.a != 0) return false;
                return true;
            }
            finally { Object.DestroyImmediate(source); }
        }
    }
}
