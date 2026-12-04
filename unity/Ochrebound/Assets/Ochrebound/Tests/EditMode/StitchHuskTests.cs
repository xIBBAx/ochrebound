using System.Collections.Generic;
using NUnit.Framework;
using Ochrebound.Game;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>The stitch's husk (4 Dec 2026, World.StitchInk) is drawn from the drawing the player saw, mapped through the
    /// drawing's own measured local -> uv map. For every drawing of Ishia and of Kai: the map is exact on every vertex of the
    /// drawing's mesh, and every one of those uvs lies inside the rectangle of the drawing's own pixels on its own sheet
    /// page (the husk never samples outside it, so a neighbouring drawing never bleeds in), and the measured box holds the
    /// whole mesh (the husk quad covers the drawing: nothing of it is cut). And the arrival's stretch stays within its keys
    /// and comes to rest.</summary>
    public class StitchHuskTests
    {
        [Test]
        public void EveryDrawingOfBothChildrenMapsExactlyOntoItsOwnPixels()
        {
            int drawings = 0;
            foreach (var path in new[] { "Assets/Ochrebound/Art/Characters/Ishia/IshiaArt.asset", "Assets/Ochrebound/Art/Characters/Kai/KaiArt.asset" })
            {
                var art = AssetDatabase.LoadAssetAtPath<CharacterArt>(path);
                Assert.That(art, Is.Not.Null, path);
                var seen = new HashSet<Sprite>();
                foreach (var clip in art.Clips)
                    foreach (var d in clip.Drawings)
                    {
                        if (d == null || d.Sprite == null || !seen.Add(d.Sprite)) continue;
                        var sp = d.Sprite;
                        var m = StitchInk.MeasureOf(sp);
                        Assert.That(m, Is.Not.Null, $"{art.CharacterId} {clip.Name} {sp.name} is measured");
                        var v = sp.vertices; var uv = sp.uv;
                        float tw = sp.texture.width, th = sp.texture.height;
                        // half a texel of slack: the rectangle is the drawing's own pixels, half a texel in
                        float sx = 0.5001f / tw, sy = 0.5001f / th;
                        for (int i = 0; i < v.Length; i++)
                        {
                            float u = m.U.x * v[i].x + m.U.y * v[i].y + m.U.z, w = m.V.x * v[i].x + m.V.y * v[i].y + m.V.z;
                            Assert.That(Mathf.Abs(u - uv[i].x) < 1e-5f && Mathf.Abs(w - uv[i].y) < 1e-5f, Is.True,
                                $"{sp.name}: the map is exact at vertex {i} ({u:0.000000},{w:0.000000} vs {uv[i].x:0.000000},{uv[i].y:0.000000})");
                            Assert.That(uv[i].x >= m.Uv.xMin - sx && uv[i].x <= m.Uv.xMax + sx && uv[i].y >= m.Uv.yMin - sy && uv[i].y <= m.Uv.yMax + sy, Is.True,
                                $"{sp.name}: vertex {i}'s uv {uv[i]} lies in the drawing's own pixels {m.Uv}");
                            Assert.That(m.Box.Contains(v[i]) || (Mathf.Abs(v[i].x - m.Box.xMax) < 1e-6f || Mathf.Abs(v[i].y - m.Box.yMax) < 1e-6f), Is.True,
                                $"{sp.name}: the measured box {m.Box} holds vertex {v[i]}");
                        }
                        drawings++;
                    }
            }
            Assert.That(drawings, Is.GreaterThan(1000), "both children's drawings were checked");
        }

        [Test]
        public void TheArrivalStretchesSquashesOnceAndComesToRest()
        {
            Assert.That(StitchInk.StretchAt(0f), Is.EqualTo(0.20f).Within(1e-4f), "stretched along the stitch as it lands");
            Assert.That(StitchInk.StretchAt(StitchInk.ArriveLife), Is.EqualTo(0f).Within(1e-4f), "at rest at the end");
            float min = 1f, max = -1f; int crossings = 0; float prev = StitchInk.StretchAt(0f);
            for (int i = 1; i <= 200; i++)
            {
                float s = StitchInk.StretchAt(StitchInk.ArriveLife * i / 200f);
                min = Mathf.Min(min, s); max = Mathf.Max(max, s);
                if (Mathf.Sign(s) != Mathf.Sign(prev) && Mathf.Abs(s) > 1e-4f) crossings++;
                prev = s;
            }
            Assert.That(max, Is.LessThanOrEqualTo(0.2001f), "never stretched past its key");
            Assert.That(min, Is.InRange(-0.13f, -0.08f), "one real squash");
            Assert.That(crossings, Is.LessThanOrEqualTo(3), "it settles, it does not wobble");
        }
    }
}
