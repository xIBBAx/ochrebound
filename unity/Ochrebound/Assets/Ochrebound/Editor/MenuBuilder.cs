using Ochrebound.Game;
using TMPro;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>Builds the camera-held menus every scene shares: the pause slip (all scenes) and the touch tabs (scenes
    /// you play in).</summary>
    public static class MenuBuilder
    {
        static SpriteRenderer Paper(string name, Transform parent, Vector3 pos, float w, float h, int order)
        {
            var sp = ProjectSetup.PaperSprite;
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = sp; sr.sortingOrder = order; sr.sharedMaterial = ProjectSetup.SpriteUnlit;
            go.transform.localScale = new Vector3(w / sp.bounds.size.x, h / sp.bounds.size.y, 1f);
            return sr;
        }

        static ScreenAnchor Anchor(string name, GameObject camGo, Vector2 viewport, float baseOrtho)
        {
            var a = new GameObject(name).AddComponent<ScreenAnchor>();
            a.transform.SetParent(camGo.transform, false);
            a.Viewport = viewport; a.BaseOrtho = baseOrtho; a.Place(baseOrtho, 16f / 9f);
            return a;
        }

        public static PauseMenu Pause(GameObject camGo, Camera cam, float baseOrtho, bool titleScene)
        {
            var a = Anchor("Pause menu", camGo, new Vector2(0.5f, 0.5f), baseOrtho);
            a.Depth = 9f;
            var panel = new GameObject("Panel").transform; panel.SetParent(a.transform, false);
            var pm = a.gameObject.AddComponent<PauseMenu>();
            pm.Display = TypeBuilder.Get(TypeBuilder.Role.Display); pm.Text = TypeBuilder.Get(TypeBuilder.Role.Text); pm.UI = TypeBuilder.Get(TypeBuilder.Role.UI);
            pm.Panel = panel; pm.Cam = cam; pm.InTitleScene = titleScene; pm.Width = 5.0f;
            pm.Paper = Paper("Paper", panel, new Vector3(0, -0.15f, 0.05f), 5.6f, 5.15f, pm.SortingOrder - 1);
            panel.gameObject.SetActive(false);
            return pm;
        }

        static TouchControls.Pad Tab(string label, Transform parent, Vector3 pos, float w, TMP_FontAsset ui)
        {
            var tab = Paper(label + " tab", parent, pos, w, 0.62f, 440);
            var go = new GameObject(label); go.transform.SetParent(parent, false); go.transform.localPosition = pos;
            var t = go.AddComponent<TextMeshPro>();
            t.font = ui; t.text = label; t.fontSize = 1.35f; t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(w, 0.5f); t.color = InkPalette.Ink; t.sortingOrder = 441;
            return new TouchControls.Pad { Tab = tab, Label = t };
        }

        public static TouchControls Touch(GameObject camGo, Camera cam, float baseOrtho)
        {
            var ui = TypeBuilder.Get(TypeBuilder.Role.UI);
            var root = new GameObject("Touch controls").AddComponent<TouchControls>();
            root.transform.SetParent(camGo.transform, false);
            root.Cam = cam;
            var bl = Anchor("Touch: walk", camGo, new Vector2(0.075f, 0.11f), baseOrtho);
            var br = Anchor("Touch: act", camGo, new Vector2(0.925f, 0.11f), baseOrtho);
            var tr = Anchor("Touch: pause", camGo, new Vector2(0.955f, 0.93f), baseOrtho);
            root.Left = Tab("←", bl.transform, new Vector3(0, 0, 0), 0.95f, ui);
            root.Right = Tab("→", bl.transform, new Vector3(1.15f, 0, 0), 0.95f, ui);
            root.Jump = Tab("Jump", br.transform, new Vector3(0, 0, 0), 1.05f, ui);
            root.Crouch = Tab("Tuck", br.transform, new Vector3(-1.25f, 0, 0), 1.05f, ui);
            root.Look = Tab("Look", br.transform, new Vector3(0, 0.82f, 0), 1.05f, ui);
            root.Pause = Tab("Pause", tr.transform, new Vector3(-0.2f, 0, 0), 1.05f, ui);
            return root;
        }
    }
}
