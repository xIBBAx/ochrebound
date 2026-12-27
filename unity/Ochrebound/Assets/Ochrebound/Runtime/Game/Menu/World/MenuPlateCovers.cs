using System;
using System.Collections.Generic;
using Ochrebound.Game.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ochrebound.Game.Menu.World
{
    /// <summary>
    /// In the turned view the street's planes are drawn from the sky forward, each over the last. Where a nearer plane is whole paint
    /// (a wall, a roof, the town), all that lies behind it was worked out to be painted over. These sheets are laid first and
    /// write nothing but depth (Shaders/OchrePlateCover): the card then skips those pixels, and the picture is the same one.
    ///
    /// Where a sheet may lie was measured on the paintings themselves: 32 pixel blocks whose every alpha is 255, three blocks in
    /// from any edge, without the night's openings in the trees and without the places a turned view lets go of (OchreOrbit.hlsl).
    /// Each stands behind everything that is drawn after its plane. That is a promise about the whole page, so whoever adds
    /// something keeps it: nothing drawn after the street's own plate (order -33) may stand further back than <see cref="Behind"/>.
    /// Paint one of these plates again and the table has to be made again.
    /// </summary>
    sealed class MenuPlateCovers
    {
        /// <summary>Behind the street (m): its models end at 1.3, the houses beyond it at 6.4 (drawn before it).</summary>
        const float Behind = 6.2f;
        /// <summary>The awning's cloth (DepthSpan, order -28) runs back to the middle town, 9.75 m: near it the street's sheets stand behind that.</summary>
        const float BehindAwning = 10.7f, AwningEnds = 14f;
        /// <summary>Behind the world's solid parts (130 m), before the sky's own plane (216 m); and behind that plane.</summary>
        const float BehindTown = 150f, BehindSky = 230f;
        const int Order = -210;                                    // before the sky (-200)

        readonly struct Plate { public readonly string Path; public readonly int Wide, High; public readonly float Factor; public readonly string Blocks; public Plate(string p, int w, int h, float f, string b) { Path = p; Wide = w; High = h; Factor = f; Blocks = b; } }
        // left, top, width and height of each rectangle, in blocks (agents/speed/work/plate_rects.py)
        static readonly Plate[] Table =
        {
            new Plate("Plane L0/L0", 128, 64, 0.96f, "EARtNw=="),
            new Plate("Plane L1/L1", 128, 64, 0.88f, "AxdiJAURPgYZDiQDQxQJAzIMBwIDEgIF"),
            new Plate("Plane L1/L1 (panel 2)", 128, 64, 0.88f, "DCIqGQweEwQMFQIJKiEMAQ=="),
            new Plate("Plane L2/L2", 128, 64, 0.76f, "AxlHIkouGw0DFhsDNBYRA0oqCAQeFw0CXCwJAg=="),
            new Plate("Plane L2/L2 (panel 2)", 128, 64, 0.76f, "PBspHAwtKQ48NyEEIywSAVEaCgE="),
            new Plate("Plane L3/L3", 128, 64, 0.52f, "LSkSDggoGgU/NCYDLCMIBiI0CwMIIQQHHiMEBUAoBQRTLwQFICERAVo3CwEiLwIF"),
            new Plate("Plane L4/L4", 128, 64, 0f, "CQoUJx0aBB1cKgcNYB4EDCEiAw8ZMQQFUy4JAjM0BANHMwME"),
            new Plate("Plane L4/L4 (panel 2)", 128, 64, 0f, "Bh4+ElciCQ9FLBIFXxQEDEoxBQYNMAQHWR4GBEQgARAiMAQENTAFA2MQAQ0="),
            new Plate("Plane L4/L4 (panel 3)", 128, 64, 0f, "PhkOGAkbDxVWGhMMGC0mBEwlBww0HQoIIiEGDCkxCgYKFQgGEjAGB0EVCQRDMQYGBSkEBygqCQNMGREBGBwIAjwlAghTJQIIaRwBCg=="),
            new Plate("Plane L4/L4 (panel 4)", 256, 64, 0f, "CR6DEjobUgMjHBcCByQCDhgwAwctMAMHfDAEBEEwBQNoMAUDVjACByUbCwE="),
        };

        sealed class Cover { public SpriteRenderer Plate; public Sprite Art; public MeshRenderer Sheet; public Mesh Mesh; public Transform At; }
        readonly List<Cover> covers = new List<Cover>(Table.Length); Material paint; bool made, on;
        /// <summary>Tests and measurements: lay none.</summary>
        public static bool Off;

        public void Make(Transform root)
        {
            if (made) return; made = true;
            var shader = Resources.Load<Shader>("Shaders/OchrePlateCover"); if (shader == null) return;
            paint = new Material(shader) { hideFlags = HideFlags.DontSave };
            foreach (var t in Table)
            {
                var go = GameObject.Find(t.Path); var r = go != null ? go.GetComponent<SpriteRenderer>() : null; if (r == null || r.sprite == null || r.sprite.texture == null) continue;
                Bounds b = r.sprite.bounds; if (Mathf.Abs(b.size.x / b.size.y - t.Wide / (float)t.High) > 0.01f || r.drawMode != SpriteDrawMode.Simple || r.flipX || r.flipY) continue;       // not the painting that was measured
                byte[] q = Convert.FromBase64String(t.Blocks); int n = q.Length / 4; var v = new Vector3[n * 4]; var how = new Vector2[n * 4]; var tri = new int[n * 6];
                for (int i = 0; i < n; i++)
                {
                    float x0 = b.min.x + b.size.x * q[i * 4] / t.Wide, x1 = b.min.x + b.size.x * (q[i * 4] + q[i * 4 + 2]) / t.Wide, y1 = b.max.y - b.size.y * q[i * 4 + 1] / t.High, y0 = b.max.y - b.size.y * (q[i * 4 + 1] + q[i * 4 + 3]) / t.High; int o = i * 4;
                    float back = t.Factor > 0.93f ? BehindSky : t.Factor > 0f ? BehindTown : r.transform.position.x + x0 < AwningEnds ? BehindAwning : Behind;
                    v[o] = new Vector3(x0, y0, 0f); v[o + 1] = new Vector3(x0, y1, 0f); v[o + 2] = new Vector3(x1, y1, 0f); v[o + 3] = new Vector3(x1, y0, 0f);
                    for (int k = 0; k < 4; k++) how[o + k] = new Vector2(back, t.Factor);
                    int a = i * 6; tri[a] = o; tri[a + 1] = o + 1; tri[a + 2] = o + 2; tri[a + 3] = o; tri[a + 4] = o + 2; tri[a + 5] = o + 3;
                }
                var mesh = new Mesh { name = t.Path + " (cover)", hideFlags = HideFlags.DontSave, vertices = v, uv = how, triangles = tri }; mesh.RecalculateBounds(); mesh.UploadMeshData(true);
                var sheet = new GameObject("Cover of " + r.name); sheet.transform.SetParent(root, false); sheet.AddComponent<MeshFilter>().sharedMesh = mesh;
                var m = sheet.AddComponent<MeshRenderer>(); m.sharedMaterial = paint; m.sortingLayerID = r.sortingLayerID; m.sortingOrder = Order; m.shadowCastingMode = ShadowCastingMode.Off; m.receiveShadows = false; m.lightProbeUsage = LightProbeUsage.Off; m.reflectionProbeUsage = ReflectionProbeUsage.Off; m.allowOcclusionWhenDynamic = false; m.enabled = false;
                covers.Add(new Cover { Plate = r, Art = r.sprite, Sheet = m, Mesh = mesh, At = sheet.transform });
            }
        }

        /// <summary>The programs are linked with the rest of the menu's (MenuCameraRig.Prime): drawn, but nothing is written.</summary>
        public void Prime(bool begin) { if (paint != null) paint.SetFloat("_ZWrite", begin ? 0f : 1f); foreach (var c in covers) c.Sheet.enabled = begin; }

        public void Show(bool show) { on = show; if (!on) foreach (var c in covers) if (c.Sheet != null) c.Sheet.enabled = false; }

        /// <summary>After the planes stand where this frame wants them: each sheet goes with its plane, and only while that plane is really drawn whole.</summary>
        public void Lay()
        {
            if (!on) return;
            foreach (var c in covers)
            {
                bool lies = !Off && RenderHolds.Drawn(c.Plate) && c.Plate.sprite == c.Art && c.Plate.color.a >= 1f; if (c.Sheet.enabled != lies) c.Sheet.enabled = lies; if (!lies) continue;
                var t = c.Plate.transform; c.At.SetPositionAndRotation(t.position, t.rotation); c.At.localScale = t.lossyScale;
            }
        }

        public void Dispose() { foreach (var c in covers) { if (c.Mesh != null) UnityEngine.Object.Destroy(c.Mesh); if (c.Sheet != null) UnityEngine.Object.Destroy(c.Sheet.gameObject); } covers.Clear(); if (paint != null) UnityEngine.Object.Destroy(paint); }
    }
}
