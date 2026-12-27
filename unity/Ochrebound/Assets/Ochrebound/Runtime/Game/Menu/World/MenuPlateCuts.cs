using System;
using System.Collections.Generic;
using Ochrebound.Game.Rendering;
using UnityEngine;

namespace Ochrebound.Game.Menu.World
{
    /// <summary>
    /// A plane of the street is one sheet, and between a third and two thirds of most sheets is empty. The card works out every
    /// empty pixel far enough to know that it is empty, and turned, five sheets deep over the same sky, that is more than a whole
    /// screen of them. So while the turned view is drawn each sheet is cut to the parts that hold paint, and as soon as the frame
    /// has been drawn it is whole again (MenuCameraRig.Turn, PutBack): nothing else in the game ever meets a cut one.
    ///
    /// The cut follows a grid of 128 pixel cells of the painting: every cell with any paint in it or within 96 pixels of it, so that
    /// none of the painting's smaller sizes reaches past the cut. The cells share their corners, so no seam can open between them.
    /// Paint one of these plates again and the table has to be made again.
    /// </summary>
    sealed class MenuPlateCuts
    {
        // the name of the plate, cells across, cells down, one bit for each cell from the top left on (agents/speed/work/tight.py)
        static readonly (string Path, int Wide, int High, string Cells)[] Table =
        {
            ("Plane L1/L1", 32, 16, "AA/8AP///AD///w8/////P////z////8/////P////z////8/////P////z////8/////P///////////////w=="),
            ("Plane L1/L1 (panel 2)", 32, 16, "AA4AABwOAAD8DgAA/A4AAP+OAAD//wAA//8AAP//AAD//wAA//8AAP//AAD//wAA//8AAP///////////////w=="),
            ("Plane L2/L2", 32, 16, "AAAAAAAAAGDx/sH4/////P////z////8/////P////z////8/////P////z////8/////P///////////////w=="),
            ("Plane L2/L2 (panel 2)", 32, 16, "AAAAAAAAAADn7gAA//4AAP///4D////8/////P////z////8/////P////z////8/////P///////////////w=="),
            ("Plane L3/L3", 32, 16, "AMAHAADAB4AA4AeA/+ADgP/wAcD//AHA//4AAP//4AD////8/////P////z////8/////AP///wD///8A////A=="),
            ("Plane L4/L4", 32, 16, "/8AH8P/gB/D/4Afw/+AD8P/gA/D/3Afw//wH4P/8B+D/8A/w//A/8P/5//D////w////8P////D////w////4A=="),
            ("Plane L4/L4 (panel 2)", 32, 16, "//gAAP/4AOD//wPg///H4P////D////w////8P///+D////g////4P///8D////A////wP///8D////A////wA=="),
            ("Plane L4/L4 (panel 3)", 32, 16, "AAAPgPAAH/j8AH/4/gP/+P8H//j////4////+P////z////8/////P////z////8////AP///gD///4A///+AA=="),
            ("Plane L4/L4 (panel 4)", 64, 16, "f/gAAPgAAAB/+AAH+AAAAH/8AP/4AAAA//wP//gAAAD/////+AAAAP/////4AAAA//////gAAAD/////+AAAAP/////4AAAA//////gAAAD/////+AAAAP/////4AAAA//////gAAAD/////+AAAAP/////4AAAA//////gAAAA="),
        };
        /// <summary>Sheets that hold no paint at all (the web's build has none of them, WebPlateBuild).</summary>
        static readonly string[] Bare = { "Plane L0/L0 (panel 2)", "Plane L0/L0 (panel 3)", "Plane L0/L0 (panel 4)", "Plane L1/L1 (panel 3)", "Plane L1/L1 (panel 4)", "Plane L2/L2 (panel 3)", "Plane L2/L2 (panel 4)" };

        readonly List<(SpriteRenderer Plate, Sprite Whole, Sprite Cut)> cuts = new List<(SpriteRenderer, Sprite, Sprite)>(Table.Length); readonly List<Renderer> bare = new List<Renderer>(Bare.Length); bool made, cut;
        /// <summary>Tests and measurements: leave the sheets whole.</summary>
        public static bool Off;

        static SpriteRenderer Find(string path) { var go = GameObject.Find(path); var r = go != null ? go.GetComponent<SpriteRenderer>() : null; return r != null && r.sprite != null && r.sprite.texture != null ? r : null; }

        public void Make()
        {
            if (made) return; made = true;
            foreach (var b in Bare) { var r = Find(b); if (r != null) bare.Add(r); }
            foreach (var t in Table)
            {
                var r = Find(t.Path); if (r == null || r.drawMode != SpriteDrawMode.Simple) continue; Sprite s = r.sprite; Rect rect = s.rect;
                if (s.packed || Mathf.Abs(rect.width / rect.height - t.Wide / (float)t.High) > 0.01f) continue;                     // not the painting that was measured
                byte[] bits = Convert.FromBase64String(t.Cells); int across = t.Wide + 1; var at = new Dictionary<int, ushort>(across * (t.High + 1)); var v = new List<Vector2>(); var tri = new List<ushort>(); float w = rect.width / t.Wide, h = rect.height / t.High;
                ushort Corner(int x, int y)
                {
                    int key = y * across + x; if (at.TryGetValue(key, out ushort i)) return i;
                    i = (ushort)v.Count; at.Add(key, i); v.Add(new Vector2(Mathf.Min(x * w, rect.width), Mathf.Clamp(rect.height - y * h, 0f, rect.height))); return i;
                }
                for (int y = 0; y < t.High; y++) for (int x = 0; x < t.Wide; x++)
                {
                    int i = y * t.Wide + x; if ((bits[i >> 3] & (0x80 >> (i & 7))) == 0) continue;
                    ushort a = Corner(x, y + 1), b = Corner(x, y), c = Corner(x + 1, y), d = Corner(x + 1, y + 1); tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(a); tri.Add(c); tri.Add(d);
                }
                if (tri.Count == 0) continue;
                var others = new SecondarySpriteTexture[s.GetSecondaryTextureCount()]; s.GetSecondaryTextures(others);
                var part = Sprite.Create(s.texture, rect, new Vector2(s.pivot.x / rect.width, s.pivot.y / rect.height), s.pixelsPerUnit, 0, SpriteMeshType.FullRect, s.border, false, others);
                part.name = s.name; part.hideFlags = HideFlags.DontSave; part.OverrideGeometry(v.ToArray(), tri.ToArray()); cuts.Add((r, s, part));
            }
        }

        /// <summary>Lift-off and landing: the empty sheets are not drawn at all.</summary>
        public void Show(bool on) { foreach (var r in bare) if (r != null) RenderHolds.Set(this, r, on && !Off); }

        /// <summary>For the one frame that is drawn turned; <see cref="Whole"/> undoes it.</summary>
        public void Cut() { if (cut || Off) return; cut = true; foreach (var c in cuts) if (c.Plate != null && c.Plate.sprite == c.Whole) c.Plate.sprite = c.Cut; }
        public void Whole() { if (!cut) return; cut = false; foreach (var c in cuts) if (c.Plate != null && c.Plate.sprite == c.Cut) c.Plate.sprite = c.Whole; }

        /// <summary>A sheet as it is while the turned view is drawn: the part of it that holds paint.</summary>
        public Sprite Of(SpriteRenderer plate) { foreach (var c in cuts) if (c.Plate == plate) return c.Cut; return plate.sprite; }

        public void Dispose() { Whole(); Show(false); foreach (var c in cuts) if (c.Cut != null) UnityEngine.Object.Destroy(c.Cut); cuts.Clear(); bare.Clear(); }
    }
}
