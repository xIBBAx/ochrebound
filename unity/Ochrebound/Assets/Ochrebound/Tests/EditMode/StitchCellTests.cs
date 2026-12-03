using System.Collections.Generic;
using NUnit.Framework;
using Ochrebound.Game;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>(3 Dec 2026, owner: "rapid Q spam slices Ishia's top hair/head and bottom boots/hem straight off
    /// horizontally") The thimbles' cells: for every drawing of Ishia and of Kai, at the street's cell sizes, the cells span the
    /// whole drawing, top, bottom and both sides (the old five-point test dropped the partly covered edge rows).</summary>
    public class StitchCellTests
    {
        [Test]
        public void EveryDrawingOfBothChildrenIsWhollyCoveredByItsCells()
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
                        // what the renderer draws is the sprite's mesh: its outline sits up to a texel inside sprite.bounds
                        // (the rect keeps a transparent rim the mesh leaves out), so the mesh's own extent is the drawing
                        var verts = d.Sprite.vertices;
                        Vector2 lo = verts[0], hi = verts[0];
                        foreach (var v in verts) { lo = Vector2.Min(lo, v); hi = Vector2.Max(hi, v); }
                        foreach (float cell in new[] { 0.06f, 0.08f, 0.13f })
                        {
                            var r = StitchPixels.CellExtent(d.Sprite, cell);
                            const float e = 1e-4f;
                            Assert.That(r.yMax >= hi.y - e && r.yMin <= lo.y + e && r.xMin <= lo.x + e && r.xMax >= hi.x - e, Is.True,
                                $"{art.CharacterId} {clip.Name} {d.Sprite.name} at cell {cell}: cells {r} do not cover the drawing {lo}..{hi}");
                        }
                        drawings++;
                    }
            }
            Assert.That(drawings, Is.GreaterThan(100), "both children's drawings were checked");
        }
    }
}
