using System;
using System.IO;
using Ochrebound.Game.World;
using UnityEngine;

namespace Ochrebound.EditorTools
{
    /// <summary>The old quarter's pigeons as real motion (owner, 24 Nov 2026: "none of them should have stupid motions"):
    /// tools/art/pigeons.py turns each group's Flow clips (idle loop, take-off) into a book; this places it where the
    /// painting's cut-out pigeons sat (they are no longer drawn) and hands it to Runtime PigeonFlock.</summary>
    public static partial class HeroFrameBuilder
    {
        [Serializable] class PgLoop { public string key; public string[] files; public int[] offsets, sizes; }
        [Serializable] class PgFlight { public string key; public int handover_frame; public string[] files; public int[] offsets, sizes; public float[] centers, start_c, velocity_px_s; }
        [Serializable] class PgBook { public int version; public float fps, scale; public int[] plate_box_px, size_px; public PgLoop[] loops; public PgFlight[] flights; }

        /// <summary>The group a painted pigeon belongs to ("ab" is the pair on the ridge), or null.</summary>
        static string PigeonGroup(string name) => name == "pigeon_a" || name == "pigeon_b" ? "ab" : name.StartsWith("pigeon_") ? name.Substring(7) : null;

        static bool HasPigeonBook(string group) => group != null && File.Exists($"{Dir}/flipbooks/pigeons_{group}/pigeons_{group}.json");

        static PigeonFlock PigeonBook(string group, Transform host, int order, Material mat)
        {
            string dir = $"{Dir}/flipbooks/pigeons_{group}", jp = $"{dir}/pigeons_{group}.json";
            if (!File.Exists(jp)) return null;
            var pj = JsonUtility.FromJson<PgBook>(File.ReadAllText(jp));
            if (pj.loops == null || pj.loops.Length < 2) return null;
            float sc = pj.scale > 0f ? pj.scale : 1f, ppu = ppm * sc;
            float boxH = Mathf.Round(pj.size_px[1] * sc);
            var go = new GameObject($"Pigeons {group} (Flow)"); go.transform.SetParent(host, false);
            Vector2 at = W(pj.plate_box_px[0] + pad, pj.plate_box_px[3] + pad);
            go.transform.localPosition = new Vector3(at.x, at.y, 0f);
            Sprite[] Seq(PgLoop lp)
            {
                var s = new Sprite[lp.files.Length];
                for (int i = 0; i < s.Length; i++)
                {
                    float ox = lp.offsets[2 * i] * sc, oy = lp.offsets[2 * i + 1] * sc;
                    int wp = lp.sizes[4 * i], hp = lp.sizes[4 * i + 1], h = lp.sizes[4 * i + 3];
                    var pivot = new Vector2(-Mathf.Round(ox) / wp, -(boxH - Mathf.Round(oy) - h) / hp);   // as Flip2
                    s[i] = WorldPainterly.Import($"{dir}/{lp.files[i]}", ppu, pivot, 2048, false, null, 512, true);
                }
                return s;
            }
            PgLoop idle = Array.Find(pj.loops, l => l.key == "idle"), take = Array.Find(pj.loops, l => l.key == "takeoff");
            if (idle == null || take == null) return null;
            var sr = go.AddComponent<SpriteRenderer>(); sr.sharedMaterial = mat; sr.sortingOrder = order;
            var pf = go.AddComponent<PigeonFlock>();
            pf.Body = sr; pf.Idle = Seq(idle); pf.TakeOff = Seq(take); pf.Fps = pj.fps > 0f ? pj.fps : 24f;
            pf.Seed = group.Length * 17 + group[0];
            sr.sprite = pf.Idle[0];
            // each bird handed over to its own wingbeats when it nears the clip's edge
            var flights = new System.Collections.Generic.List<PigeonFlock.Flight>();
            if (pj.flights != null)
                foreach (var f in pj.flights)
                {
                    if (f.files == null || f.files.Length == 0) continue;
                    var wings = new Sprite[f.files.Length];
                    for (int i = 0; i < wings.Length; i++)
                    {   // pivot on the bird's own centre in that drawing
                        float ox = f.offsets[2 * i], oy = f.offsets[2 * i + 1];
                        int wp = f.sizes[4 * i], hp = f.sizes[4 * i + 1], h = f.sizes[4 * i + 3];
                        float cx = (f.centers[2 * i] - ox) * sc, cy = (f.centers[2 * i + 1] - oy) * sc;
                        var pivot = new Vector2(cx / wp, (h - cy) / hp);
                        wings[i] = WorldPainterly.Import($"{dir}/{f.files[i]}", ppu, pivot, 1024, false, null, 512, true);
                    }
                    var fgo = new GameObject($"Pigeon in flight {f.key}"); fgo.transform.SetParent(go.transform, false);
                    var fsr = fgo.AddComponent<SpriteRenderer>(); fsr.sharedMaterial = mat; fsr.sortingOrder = order + 1; fsr.sprite = wings[0]; fsr.enabled = false;
                    // box px (top-left origin) -> the book's local metres (bottom-left origin)
                    var start = new Vector2(f.start_c[0] / ppm, (pj.size_px[1] - f.start_c[1]) / ppm);
                    var vel = new Vector2(f.velocity_px_s[0] / ppm, -f.velocity_px_s[1] / ppm);
                    fgo.transform.localPosition = new Vector3(start.x, start.y, 0f);
                    flights.Add(new PigeonFlock.Flight { Handover = f.handover_frame, Wings = wings, Start = start, Velocity = vel, R = fsr });
                }
            pf.Flights = flights.ToArray();
            // 25 Nov 2026 (the live audit, D-13): drawn at the clips' scale a perched pigeon was ~65x45 px and ~135 px across
            // the wings at 768p, half Kai's height; at 0.5, about the feet of the flock (the lowest drawn pixel, the
            // birds' mean centre), they stay on their perch at a pigeon's size beside the children
            const float PigeonScale = 0.5f;
            float feet = 0f, cxs = 0f; int nf = 0;
            // in box px: offsets are box px, sizes are the drawings' (scaled by sc) px. 26 Nov 2026: the books hold the birds
            // alone now (no matte of the clip's perch below the feet), so the lowest drawn pixel is the feet themselves
            for (int i = 0; i < idle.files.Length; i++)
            {
                feet = Mathf.Max(feet, idle.offsets[2 * i + 1] + idle.sizes[4 * i + 3] / sc);
                cxs += idle.offsets[2 * i] + idle.sizes[4 * i + 2] / sc * 0.5f; nf++;
            }
            var pvt = new Vector2(cxs / Mathf.Max(1, nf) / ppm, (pj.size_px[1] - feet) / ppm);
            go.transform.localPosition = new Vector3(at.x + pvt.x * (1f - PigeonScale), at.y + pvt.y * (1f - PigeonScale), 0f);
            go.transform.localScale = new Vector3(PigeonScale, PigeonScale, 1f);
            return pf;
        }
    }
}
