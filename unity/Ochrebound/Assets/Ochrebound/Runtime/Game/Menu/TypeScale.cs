using TMPro;
using UnityEngine;

namespace Ochrebound.Game.Menu
{
    /// <summary>One setting of the two existing Cormorant masters. All distances are in 1080p canvas units.</summary>
    public enum TypeRole { Display, Heading, Body, Secondary, Label }

    public static class TypeScale
    {
        public const float Unit = 4f, Gap = Unit * 2, Inset = Unit * 4, Space = Unit * 6, Margin = Unit * 12;
        public static float Size(TypeRole role) => role switch
        {
            TypeRole.Display => 56f,
            TypeRole.Heading => 36f,
            TypeRole.Body => 26f,
            _ => 22f
        };

        public static void Apply(TMP_Text t, TypeRole role)
        {
            t.fontSize = Size(role);
            t.fontWeight = FontWeight.Regular;  // the supplied SDF already carries the book's ink weight
            t.characterSpacing = role == TypeRole.Label ? 8f : role == TypeRole.Heading ? 4f : 0f;
            t.lineSpacing = 0f;
            t.enableAutoSizing = false;
        }

        // Scene type is in tenths of a metre. The older, serialised camera pages use a
        // different projection from the WebGL canvas, but the same four optical roles.
        public static void World(TextMeshPro t)
        {
            var style = MenuStyle.Load();
            if (style == null) return;
            bool italic = t.font != null && t.font.name.Contains("Italic");
            t.font = italic ? style.SerifItalic : style.Serif;
            float size = t.fontSize;
            t.fontSize = size >= 4f ? 5.2f : size >= 3f ? 3f : size >= 1.5f ? 1.7f : 1.16f;
            t.enableAutoSizing = false;
            t.fontWeight = FontWeight.Regular;
            // At small world sizes the thin parts of a serif can drop out after projection.
            // Expand the signed-distance contour by a fraction of a pixel on each side.
            if (t.fontSize < 3f)
            {
                var mat = t.fontMaterial;
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, t.fontSize < 1.5f ? .22f : .12f);
                ShaderUtilities.UpdateShaderRatios(mat);
                t.UpdateMeshPadding();
            }
        }

        // The face and the cut edge stay the same width on a single letter or a long binding.
        // Share a single nine-sliced sprite between world-space keys and the film canvas.
        static Sprite keyStock;
        static Material stockMaterial;
        public static Sprite KeyStock
        {
            get
            {
                if (keyStock != null) return keyStock;
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, true)
                {
                    name = "Presshouse key", hideFlags = HideFlags.HideAndDontSave,
                    wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear
                };
                var pixels = new Color32[n * n];
                for (int y = 0; y < n; ++y)
                for (int x = 0; x < n; ++x)
                {
                    float dx = Mathf.Abs(x + .5f - n / 2), dy = Mathf.Abs(y + .5f - n / 2);
                    float edge = Mathf.Min(60f - Mathf.Max(dx, dy), (104f - dx - dy) * .7071f);
                    // The top catches the light. A narrow ink edge holds against pale stone.
                    Color face = Color.Lerp(Ink.Night, Ink.Black, y / 128f);
                    Color rim = Color.Lerp(Ink.Black, Ink.Vellum, .6f + .4f * y / 128f);
                    Color key = Color.Lerp(Ink.Night, rim, Mathf.Clamp01(edge - 2f));
                    key = Color.Lerp(key, face, Mathf.Clamp01(edge - 7f));
                    pixels[y * n + x] = Ink.A(key, Mathf.Clamp01(edge + .5f));
                }
                tex.SetPixels32(pixels);
                tex.Apply(true, true);
                keyStock = Sprite.Create(tex, new Rect(0, 0, n, n), Vector2.one * .5f, n,
                    0, SpriteMeshType.FullRect, Vector4.one * 32f);
                keyStock.hideFlags = HideFlags.HideAndDontSave;
                keyStock.name = tex.name;
                return keyStock;
            }
        }

        public static string KeyName(string action)
        {
            string label = InputGlyphs.Token(action);
            if (string.IsNullOrEmpty(label)) return GameControls.KeyShort(action);
            if (label != "D-pad") return label;
            return action == "climb" ? "D-pad up" : action == "descend" ? "D-pad down" : label;
        }

        public static float KeyFade(float alpha, bool visible, float dt)
        {
            if (SettingsService.Current.ReducedMotion) return visible ? 1f : 0f;
            return Mathf.MoveTowards(alpha, visible ? 1f : 0f, dt / (visible ? .22f : .16f));
        }

        public static SpriteRenderer StreetKey(TextMeshPro t, bool atLandmark = false)
        {
            if (t == null) return null;
            if (!atLandmark)
            {
                Vector3 at = t.transform.position;
                t.transform.position = new Vector3(at.x, 4.35f, at.z);
            }
            t.sortingOrder = 12;
            t.fontSize = 3f;
            t.alignment = TextAlignmentOptions.Midline;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            World(t);
            t.color = Ink.Vellum;
            var mat = t.fontMaterial;
            mat.SetFloat(ShaderUtilities.ID_FaceDilate, .13f);
            ShaderUtilities.UpdateShaderRatios(mat);
            t.UpdateMeshPadding();
            var back = new GameObject("Key slip").AddComponent<SpriteRenderer>();
            back.transform.SetParent(t.transform, false);
            back.sprite = KeyStock;
            back.drawMode = SpriteDrawMode.Sliced;
            // The ink is unlit. The paper must not pick up the copper firelight or
            // the dark ambient pass independently of the letter at night.
            if (stockMaterial == null)
            {
                var unlit = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (unlit != null)
                    stockMaterial = new Material(unlit) { name = "Key face", hideFlags = HideFlags.HideAndDontSave };
            }
            if (stockMaterial != null) back.sharedMaterial = stockMaterial;
            back.sortingLayerID = t.sortingLayerID;
            back.sortingOrder = t.sortingOrder - 1;
            back.color = Color.white;
            back.enabled = t.enabled;
            FitKey(t, back);
            return back;
        }

        public static void FitKey(TextMeshPro t, SpriteRenderer back)
        {
            if (t == null || back == null) return;
            var size = t.GetPreferredValues(t.text, Mathf.Infinity, Mathf.Infinity);
            const float height = .48f;
            back.transform.localScale = new Vector3(height, height, 1f);
            back.size = new Vector2(Mathf.Max(1f, (size.x + .20f) / height), 1f);
        }

        public static void ShowKey(TextMeshPro t, SpriteRenderer back, float opacity)
        {
            if (t == null) return;
            // a key belongs to the walk: it goes out in the first moments of a menu's turn and comes back with the street
            opacity = Mathf.SmoothStep(0f, 1f, opacity * Mathf.InverseLerp(0.82f, 1f, Ochrebound.Game.Menu.World.PresshouseUIChoreographer.Home));
            t.enabled = opacity > .001f;
            t.color = Ink.A(Ink.Vellum, opacity);
            if (back == null) return;
            back.enabled = t.enabled;
            back.color = Ink.A(Color.white, opacity);
        }

        // Always measure the same width and spacing that will be typeset. Zero is a constrained TMP height.
        public static float Height(TMP_Text t, float width)
        {
            if (string.IsNullOrEmpty(t.text)) return 0;
            float h = t.GetPreferredValues(t.text, width, Mathf.Infinity).y;
            return Unit * Mathf.Ceil(h / Unit);
        }

        public static float Stack(TMP_Text t, float left, float top, float width, float gap = Gap)
        {
            float h = Height(t, width);
            MenuUi.At(t.rectTransform, Vector2.up, new Vector2(left, -top), new Vector2(width, h));
            return top + h + (h > 0 ? gap : 0);
        }
    }
}
