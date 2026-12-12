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
