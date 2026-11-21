using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ochrebound.Game
{
    /// <summary>A tap or a mouse click this frame, in world space, for the menus, the Atelier and character select (a
    /// tap on an on-screen control is not a menu tap).</summary>
    public static class PointerUi
    {
        public static bool Pressed(Camera cam, out Vector2 world)
        {
            world = default;
            if (cam == null) return false;
            Vector2? screen = null;
            var ts = Touchscreen.current;
            if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) screen = ts.primaryTouch.position.ReadValue();
            var m = Mouse.current;
            if (screen == null && m != null && m.leftButton.wasPressedThisFrame) screen = m.position.ReadValue();
            if (screen == null) return false;
            world = cam.ScreenToWorldPoint(screen.Value);
            var tc = Object.FindAnyObjectByType<TouchControls>();
            return tc == null || !tc.Touches(world);
        }

        /// <summary>Index of the first active text whose drawn bounds contain the point (-1 if none).</summary>
        public static int Hit(IList<TextMeshPro> rows, Vector2 w, float pad = 0.08f)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var t = rows[i];
                if (t == null || !t.gameObject.activeInHierarchy || string.IsNullOrEmpty(t.text)) continue;
                var b = t.GetComponent<Renderer>().bounds; b.Expand(new Vector3(pad, pad, 10f));
                if (b.Contains(new Vector3(w.x, w.y, b.center.z))) return i;
            }
            return -1;
        }

        public static bool Inside(SpriteRenderer s, Vector2 w) => s != null && s.bounds.Contains(new Vector3(w.x, w.y, s.bounds.center.z));
    }
}
