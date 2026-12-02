# The valley behind the far aqueduct (tools/art/arch_view.py), 2 Dec 2026

| step | tool | input | output |
|---|---|---|---|
| source | strip_east.png (the original far panorama) | rows 210-1490, cols 5392-6760 | valley_src.png |
| round 1 | ChatGPT GPT-6.2, thinking High | in_v1.png (right 600 px = valley_src, left 936 px flat grey): "continue the same valley to the LEFT as one seamless panorama ... no aqueduct, bridge, towers, town, people, birds, text, frame, border or vignette" | out_v1.png (SIFT 11/25 inliers, scale 1.0002, 0.17 deg) |
| round 2 | same chat | in_v2.png (right 600 px = out_v1's left edge): "Same job again, one step further left" | out_v2.png (SIFT 5/16, scale 0.9997) |
| join | assemble.py | the three, tone-matched on each overlap (per-channel quantile map), min-error vertical seams, 20 px feather | valley_pano.png (3240 x 1020; solid x 6-3239) |

The planes it cuts: Panel 1 and Panel 2 L2.png (all twelve upper openings but the King's two). Geometry: openings.json
(per arch: jamb x, springing row, rise factor), deck_path.json (per column: the sill on the lower tier's cornice).
