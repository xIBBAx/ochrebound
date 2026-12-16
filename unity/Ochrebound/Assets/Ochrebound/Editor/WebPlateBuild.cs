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
                    BakeCover(renderer, path, 3584, 1408, true);
                if (path == ProjectSetup.Root + "/Art/HeroFrame/L2.png" && renderer.name == "L2")
                    BakeCover(renderer, path, 2240, 1344, false);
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
        static void BakeCover(SpriteRenderer plate, string path, int width, int height, bool ridge)
        {
            var art = plate.sprite;
            if (art.rect != new Rect(0, 0, 4096, 2048) || art.packed || art.pivot != Vector2.zero ||
                plate.sortingOrder < (ridge ? -93 : -83) || plate.sortingLayerID != 0 ||
                plate.sharedMaterial == null || plate.sharedMaterial.shader.name != "Ochrebound/WorldLit") return;
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!source.LoadImage(File.ReadAllBytes(path)) || source.width != 4096 || source.height != 2048) return;
                var pixels = source.GetPixels32();
                for (int y = 0; y < height; ++y)
                for (int x = 0; x < width; ++x)
                    if (pixels[y * source.width + x].a != 255) return;

                // Leave six full blocks on each side at mip 2 for filtering, block
                // compression, sample coverage, rounding and the sky's defocus.
                const int border = 96;
                float p = art.pixelsPerUnit;
                var area = Rect.MinMaxRect(border / p, border / p, (width - border) / p, (height - border) / p);
                plate.gameObject.AddComponent<PlateCover>().Bake(plate, area, ridge);
                Debug.Log($"[Ochrebound] Opaque interior: {path} {width}x{height} border={border}");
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
