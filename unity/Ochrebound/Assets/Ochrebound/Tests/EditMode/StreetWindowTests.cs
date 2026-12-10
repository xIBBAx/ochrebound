using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using Ochrebound.Game.World;
using UnityEditor;
using UnityEngine;

namespace Ochrebound.Tests
{
    /// <summary>
    /// The street's lit windows at night (10 Dec 2026): each light in StreetWindows is on a window of its panel painting
    /// (the panel read from the scene itself: where it sits on its plane and which painting it draws), its box holds the
    /// window's dark opening that the NightPane shader lights, the baked list agrees with the table, and the shader is
    /// there to load.
    /// </summary>
    public class StreetWindowTests
    {
        const string Scene = "Assets/Ochrebound/Scenes/HeroFrame_OldQuarter.unity";
        const string Lights = "../../../art/spec/world/night_lights.json";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [Test]
        public void TheTableIsWhole()
        {
            var names = new HashSet<string>();
            int embers = 0, l3 = 0;
            foreach (var l in StreetWindows.All)
            {
                Assert.IsTrue(names.Add(l.Name), $"{l.Name} is listed once");
                Assert.That(l.Plane == "Plane L4" || l.Plane == "Plane L3", $"{l.Name} is on a street plane ({l.Plane})");
                Assert.That(l.W > 0.05f && l.W < 1.2f && l.H > 0.15f && l.H < 1.2f, $"{l.Name} has a window's size ({l.W} x {l.H} m)");
                if (l.Kind == StreetWindows.Kind.Embers) { embers++; continue; }
                Assert.That(l.Lo >= 0f && l.Lo < l.Hi && l.Hi <= 1f, $"{l.Name}: its opening's brightness ramp runs up ({l.Lo} .. {l.Hi})");
                if (l.Plane == "Plane L3") l3++;
            }
            Assert.AreEqual(20, StreetWindows.All.Length, "twenty lights: the fourteen baked and six the bake missed");
            Assert.AreEqual(1, embers, "one banked oven");
            Assert.GreaterOrEqual(l3, 10, "the far terrace is lit too, not only the near street");
        }

        /// <summary>The quarter's night (TownNight): every lit window but the banked oven has a household, and every
        /// household's window is one of these.</summary>
        [Test]
        public void EveryLitWindowHasAHousehold()
        {
            var names = new HashSet<string>();
            foreach (var l in StreetWindows.All)
            {
                names.Add(l.Name);
                var h = Ochrebound.Core.World.TownNight.For(l.Name);
                if (l.Kind == StreetWindows.Kind.Embers) Assert.IsNull(h, $"{l.Name} is no one's lamp");
                else Assert.IsNotNull(h, $"someone lives behind the {l.Name}");
            }
            foreach (var h in Ochrebound.Core.World.TownNight.All) Assert.IsTrue(names.Contains(h.Window), $"{h.Who}: the {h.Window} is a street window");
        }

        [Test]
        public void ThePanelsAreWhereTheSceneHasThem()
        {
            var panels = Panels(out string why);
            if (panels == null) Assert.Ignore(why);
            foreach (var l in StreetWindows.All)
            {
                Assert.IsTrue(panels.TryGetValue(l.Panel, out var p), $"{l.Name}: its panel {l.Panel} is in the scene");
                Assert.AreEqual(l.Plane, p.Plane, $"{l.Panel} is a child of {l.Plane}");
                var r = p.Rect;
                Assert.That(r.Contains(new Vector2(l.X, l.Y)), $"{l.Name} ({l.X}, {l.Y}) is over its panel {l.Panel} ({r})");
            }
        }

        [Test]
        public void EveryWindowIsAnOpeningInItsPanel()
        {
            var panels = Panels(out string why);
            if (panels == null) Assert.Ignore(why);
            var tex = new Dictionary<string, Texture2D>();
            try
            {
                foreach (var l in StreetWindows.All)
                {
                    var p = panels[l.Panel];
                    if (!tex.TryGetValue(l.Panel, out var t))
                    {
                        string file = Path.GetFullPath(p.File);
                        var bytes = File.Exists(file) ? File.ReadAllBytes(file) : null;
                        if (bytes == null || bytes.Length < 1024) Assert.Ignore($"{p.File} is an LFS pointer here");
                        t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        Assert.IsTrue(t.LoadImage(bytes), $"{p.File} decodes");
                        tex[l.Panel] = t;
                    }
                    float ppm = t.width / p.Rect.width;
                    // Texture2D rows count up from the bottom, as the plane's y does
                    int cx = Mathf.RoundToInt((l.X - p.Rect.xMin) * ppm), cy = Mathf.RoundToInt((l.Y - p.Rect.yMin) * ppm);
                    Assert.Greater(t.GetPixel(cx, cy).a, 0.5f, $"{l.Name} is on the painting, not in a cut-out");
                    if (l.Kind == StreetWindows.Kind.Embers) continue;
                    // the box holds the window's opening: a good share of it is darker than the middle of its ramp
                    int hw = Mathf.Max(1, Mathf.RoundToInt(l.W * 0.5f * ppm)), hh = Mathf.Max(1, Mathf.RoundToInt(l.H * 0.5f * ppm));
                    float mid = 0.5f * (l.Lo + l.Hi);
                    int dark = 0, all = 0;
                    for (int y = cy - hh; y <= cy + hh; y++)
                        for (int x = cx - hw; x <= cx + hw; x++)
                        {
                            var c = t.GetPixel(x, y); all++;
                            if (c.a > 0.5f && 0.299f * c.r + 0.587f * c.g + 0.114f * c.b < mid) dark++;
                        }
                    float share = dark / (float)all;
                    Assert.That(share, Is.InRange(0.08f, 0.97f), $"{l.Name}: {share:P0} of its box is the dark opening (the shaped light needs some, and a frame round it)");
                }
            }
            finally { foreach (var t in tex.Values) Object.DestroyImmediate(t); }
        }

        [Test]
        public void TheBakedListAgreesWithTheTable()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, Lights));
            Assert.IsTrue(File.Exists(path), "night_lights.json is in art/spec/world");
            var j = JsonUtility.FromJson<LightsJ>(File.ReadAllText(path));
            Assert.IsNotNull(j.lights);
            var table = new Dictionary<string, StreetWindows.Light>();
            foreach (var l in StreetWindows.All) table[l.Name] = l;
            foreach (var b in j.lights)
            {
                Assert.IsTrue(table.TryGetValue(b.name, out var l), $"the baked light {b.name} is in StreetWindows (the night moves it from there)");
                Assert.AreEqual(l.Plane, b.plane, $"{b.name}'s plane");
                Assert.AreEqual(l.X, b.x, 0.002f, $"{b.name} x"); Assert.AreEqual(l.Y, b.y, 0.002f, $"{b.name} y");
                Assert.AreEqual(l.W, b.w, 0.002f, $"{b.name} w"); Assert.AreEqual(l.H, b.h, 0.002f, $"{b.name} h");
                Assert.AreEqual(l.Kind.ToString().ToLowerInvariant(), b.kind, $"{b.name}'s kind");
            }
        }

        [Test]
        public void TheShapedLightIsThere()
        {
            Assert.IsNotNull(Resources.Load<Shader>("Shaders/OchreNightPane"), "the NightPane shader loads from Resources");
            var src = File.ReadAllText(Path.Combine(Application.dataPath, "Ochrebound/Resources/Shaders/OchreNightPane.shader"));
            StringAssert.Contains("ToDisplay(p.rgb)", src, "the painting is read in display values, as the ramps were measured");
            StringAssert.Contains("Blend One One", src, "the light adds, as the other night glows do");
        }

        [System.Serializable] class LightJ { public string name, plane, kind; public float x, y, w, h; }
        [System.Serializable] class LightsJ { public LightJ[] lights; }

        struct Panel { public string Plane, File; public Rect Rect; }

        /// <summary>The street's panels as the scene has them (read from the scene file, without opening it): the plane
        /// each is a child of, the painting it draws and its rect on that plane (pivot bottom-left, scale 1).</summary>
        static Dictionary<string, Panel> Panels(out string why)
        {
            why = null;
            string scenePath = Path.GetFullPath(Scene);
            if (!File.Exists(scenePath)) { why = "the street scene is not here"; return null; }
            string y = File.ReadAllText(scenePath);
            var d = new Dictionary<string, Panel>();
            foreach (var l in StreetWindows.All)
            {
                if (d.ContainsKey(l.Panel)) continue;
                string go = GameObjectNamed(y, l.Panel);
                Assert.IsNotNull(go, $"{l.Panel} is in the scene, once");
                string tr = Block(y, ComponentOf(y, go, "4"));
                Assert.AreEqual("{x: 1, y: 1, z: 1}", Field(tr, "m_LocalScale"), $"{l.Panel} is at scale 1");
                Assert.AreEqual("{x: 0, y: 0, z: 0, w: 1}", Field(tr, "m_LocalRotation"), $"{l.Panel} is not turned");
                string father = Block(y, "--- !u!4 &" + Id(Field(tr, "m_Father")));
                string planeGo = Block(y, "--- !u!1 &" + Id(Field(father, "m_GameObject")));
                string sr = Block(y, ComponentOf(y, go, "212"));
                Assert.AreEqual("0", Field(sr, "m_FlipX"), $"{l.Panel} is not flipped"); Assert.AreEqual("0", Field(sr, "m_FlipY"));
                string sprite = Field(sr, "m_Sprite");
                int gi = sprite.IndexOf("guid: ", System.StringComparison.Ordinal);
                string guid = sprite.Substring(gi + 6, 32);
                string file = AssetDatabase.GUIDToAssetPath(guid);
                Assert.IsFalse(string.IsNullOrEmpty(file), $"{l.Panel}'s painting ({guid}) is in the project");
                string meta = File.ReadAllText(Path.GetFullPath(file) + ".meta");
                Assert.AreEqual("{x: 0, y: 0}", Field(meta, "spritePivot"), $"{file}: pivot bottom-left");
                float ppu = float.Parse(Field(meta, "spritePixelsToUnits"), Inv);
                var size = SizeOf(Path.GetFullPath(file));
                if (size == Vector2Int.zero) { why = $"{file} is an LFS pointer here"; return null; }
                var pos = Vec(Field(tr, "m_LocalPosition"));
                d[l.Panel] = new Panel { Plane = Field(planeGo, "m_Name"), File = file, Rect = new Rect(pos.x, pos.y, size.x / ppu, size.y / ppu) };
            }
            return d;
        }

        static string GameObjectNamed(string y, string name)
        {
            string key = "\n  m_Name: " + name + "\n";
            int at = y.IndexOf(key, System.StringComparison.Ordinal);
            if (at < 0 || y.IndexOf(key, at + 1, System.StringComparison.Ordinal) >= 0) return null;
            int head = y.LastIndexOf("--- !u!", at, System.StringComparison.Ordinal);
            string line = y.Substring(head, y.IndexOf('\n', head) - head);
            return line.StartsWith("--- !u!1 &", System.StringComparison.Ordinal) ? line.Substring(10).Trim() : null;
        }

        /// <summary>The header of the game object's component of that class id (4 Transform, 212 SpriteRenderer).</summary>
        static string ComponentOf(string y, string go, string classId)
        {
            string key = "\n  m_GameObject: {fileID: " + go + "}\n";
            for (int at = y.IndexOf(key, System.StringComparison.Ordinal); at >= 0; at = y.IndexOf(key, at + 1, System.StringComparison.Ordinal))
            {
                int head = y.LastIndexOf("--- !u!", at, System.StringComparison.Ordinal);
                string line = y.Substring(head, y.IndexOf('\n', head) - head);
                if (line.StartsWith("--- !u!" + classId + " &", System.StringComparison.Ordinal)) return line.Trim();
            }
            Assert.Fail($"game object {go} has a component of class {classId}");
            return null;
        }

        static string Block(string y, string header)
        {
            int at = y.IndexOf(header + "\n", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, header);
            int end = y.IndexOf("\n--- ", at + 1, System.StringComparison.Ordinal);
            return end < 0 ? y.Substring(at) : y.Substring(at, end - at);
        }

        static string Field(string block, string key)
        {
            int at = block.IndexOf("\n  " + key + ": ", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, key);
            at += key.Length + 5;
            int end = block.IndexOf('\n', at);
            return (end < 0 ? block.Substring(at) : block.Substring(at, end - at)).Trim();
        }

        static string Id(string fileRef) => fileRef.Replace("{fileID:", "").Replace("}", "").Trim();

        static Vector2 Vec(string v)
        {
            var parts = v.Trim('{', '}').Split(',');
            float x = 0f, yy = 0f;
            foreach (var part in parts)
            {
                var kv = part.Split(':');
                if (kv[0].Trim() == "x") x = float.Parse(kv[1], Inv);
                else if (kv[0].Trim() == "y") yy = float.Parse(kv[1], Inv);
            }
            return new Vector2(x, yy);
        }

        /// <summary>A PNG's size from its header (zero for an LFS pointer).</summary>
        static Vector2Int SizeOf(string png)
        {
            using var f = File.OpenRead(png);
            var h = new byte[24];
            if (f.Read(h, 0, 24) < 24 || h[1] != (byte)'P' || h[2] != (byte)'N' || h[3] != (byte)'G') return Vector2Int.zero;
            int W = h[16] << 24 | h[17] << 16 | h[18] << 8 | h[19], H = h[20] << 24 | h[21] << 16 | h[22] << 8 | h[23];
            return new Vector2Int(W, H);
        }
    }
}
