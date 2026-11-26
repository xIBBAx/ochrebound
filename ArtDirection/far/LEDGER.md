# Far backdrop: what was painted, where, and how it is used

All paintings were made in the owner's ChatGPT thread ("Generate Ochrebound Ambience Image"), 23 Nov 2026,
in the game's own style (hand-inked sepia line, cold-press watercolour, golden light from the upper left).

| Input | Output | Asked for | Used by |
|---|---|---|---|
| in_full_mid.png (opening view's far city, every hidden part a grey hole) | out_full_mid_1.png | the same distant panorama with no holes: the city stepping down below the aqueducts, mountains and sky on the left | far_backdrop.py place mid |
| in_full_right.png (mid's right edge as anchor) | out_full_right_1.png | the panorama continued right: both aqueduct tiers, terraces, haze | far_backdrop.py place right |
| in_full_left.png (mid's left half as anchor) | out_full_left_1.png | the panorama continued left: more upper city on a hillside | far_backdrop.py place left |
| in_alley_p2.png (Panel 2's alley over the new backdrop; the porter's LaMa smear a grey hole) | out_alley_p2_1.png | the white house's wall with a small arched door, worn steps up the alley | far_backdrop.py alley |

Registration: SIFT similarity on the known paint (mid 338 inliers, right 549, left 172, alley 543; mean error 5-10/255).
State: strip_full.png (the whole far panorama in Panel 1's canvas px, 0-5800), alley_p2_patch.png / alley_p2_clear.png,
orig/L0*.png (the sky plane as graded, before the rebuild). tools/art/living_extras.py turns them into the planes.

## 26 Nov 2026: the street's end (Old Kiln Square, cams ~42-54.5)

Audit (agy sweep + my 1:1 checks): past ~44 m the far planes ran out. Panel 2's range plane (L1) was the flat valley
filler build_planes lays behind the aqueduct ("seen only beside a tower as it slides"), with a straight top and two
pale bumps copied from the aqueduct's merlons; the city plane (L2) ended at the aqueduct's tower in a straight vertical
cut through the town; Old Kiln Square's lower arches looked into that cut.

| Input | Output | Asked for | Used by |
|---|---|---|---|
| in_full_east.png (strip x 4400-6765, rows 200-1974; right 55 % grey) | out_full_east_1.png | strict outpaint, GPT-6.2 High: the aqueduct ENDS at its tower; the valley, hill town, cypresses and the same range continue, calmer | far_east.py place -> strip_east.png (321 SIFT inliers, scale 1.001, error 5.1/255) |
| follow-up in the same chat | out_full_east_1_key.png | the same picture, sky (and every cloud) flat magenta | far_east._land_mask (aligned 0.41 px median, 813 inliers) |

- far_east.extend_city: Panel 2's L2 keeps its own paint; east of it the keyed land (no sky on this plane: a sky at
  24 % scroll would slide against the sky plane). The tower hides where this land meets the range plane's mountains.
- far_east.range_twin: twin D (out_D_land.png, made 24 Nov) laid over L1's whole body inside its box (global
  4060-5460), from the twin's own ridge down, toned on the range the strip shows through the arches. It had only been
  laid where the 24 Nov reveal map saw L1 (8 % of the box), before Panel 4 lengthened the walk.
- Wired: living_extras.far_east() (after opening_rims). Reveal map: L1 wash 411,808 px / 13 blobs (reveal_v7) ->
  64,608 / 9 (reveal_v8). Left: thin bands at the far aqueduct's top line and slivers of Panel 1's arches inside the
  P1|P2 cross-fade (seam_seal's new "earlier panel in the later panel's openings" rule clears enclosed ones: 401 px).


## 26 Nov 2026 (session 179baf87): blank boxes on the range haze's top edge
- AGY's street sweep (sw_22.5-35, "pale grey-blue rectangular box atop the aqueduct"), verified on fresh Unity stills:
  a blank cream block (246/245/237; the field is 217/218/220) standing on the haze field's top edge of Panel 1's L1
  (tex 3449-3510, rows 444-484) and Panel 2's L1 in its fade-in over the same spot (166-227); no city plane stands in
  front there, so it read as an empty slab in the sky. A second, a ghost-city box, at Panel 1's L1 tex 281-336.
- far_clean.haze_bumps(): a run of columns <= 200 px wide rising >= 10 px above the edge's level either side (median
  over +-150 px), steep-sided (a box, not a hill), blank (luminance std < 0.025, chroma < 0.06; the range's painted
  hills measure 0.034-0.042), seen by some walk camera, never by the opening frame (whole bumps only) -> cleared to the
  sky behind. 3 cleared (5,611 px); pad4.json + living marks rehashed; integrity 34 planes / 14 marks consistent.
- 26 Nov (179baf87), AGY T7: Panel 2's L1 "sky needles" (far_east.range_twin read clear sky under the twin's clouds as
  land and copied whole sky columns down: tex ~540, ~930-1003, ~1173-1244, ~1678-1819). Root cause fixed (sky level
  clamped to the clear sky's own) + far_clean.sky_needles() on the shipped plane (8 runs, sky texels above the ridge
  level cleared, flecks swept). The reveal model said the 1738-1797 one was never seen; the stills show it: needles
  have no walk-visibility test.
- 26 Nov (179baf87), AGY T7: L0's eastern sky behind the old fig canopy (washed column with leaf specks, the canopy's
  ghost, mirrored cloud ghosts, an aqueduct rail, a stray pennant, a long sliver). ChatGPT request: "Repaint Magenta
  Sky Areas" thread, input ArtDirection/fill/l0_east_input.png (shipped L0 texels 2280-3480 x 0-900, defects magenta)
  -> l0_east_chatgpt.png; tools/art/sky_east.py (ECC affine, error 3.3/255 on the untouched sky; 326,454 texels laid,
  86,296 kept because the opening frame shows them). Panel 3's well wall carried down to the ground: tools/art/wall_foot.py.
