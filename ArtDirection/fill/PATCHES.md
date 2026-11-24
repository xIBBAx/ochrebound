# Plane repaint patches (tools/art/plane_patch.py)

Every request made in the owner's ChatGPT thread "Generate Ochrebound Ambience Image" (24 Nov 2026), once.

| Patch | Plane | Input | Asked for | Output | Registration |
|---|---|---|---|---|---|
| l3_block | L3 (Panel 1 mid-town) | patch_l3_block_input_send.png (1360x1020, hole grey) | the see-through sliver beside the white house's arched passage and a soft patch under the left window repainted solid: plastered stone walls, the arch's edge, a pot at the wall's foot; no sky, gaps, people, cloth or text | patch_l3_block_chatgpt1.png -> patch_l3_block_fill.png | 584/695 SIFT inliers, scale 1.0023 |
| l3_under_a | L3 (under the bridge deck, x 1050-2050) | patch_l3_under_a_input_send.png (1000x750) | the whole band under the deck, seen through the bridge's arches, as the lower old town: houses' lower storeys, doors, an arched passage, steps, a laundry line, pots; solid, no sky/fog/blur | patch_l3_under_a_chatgpt1.png | 249/271 inliers, scale 1.0005 |
| l3_under_b | L3 (under the deck, x 1950-2950) | patch_l3_under_b_input_send.png (continues from A's strip) | the lower town continued right, then the hillside's rock and a masonry retaining wall under the grassy slope | patch_l3_under_b_chatgpt1.png | see patch_l3_under_b.json |
| l3_left_wash | L3 | made, NOT sent | the checker flagged smooth plaster from the earlier fill; it is the painting's own milky plaster, kept | - | - |
| l3_slope | L3 (Panel 1, right of the white house) | patch_l3_slope_input.png (600x450, hole grey) | the grassy rock slope's base, which melted into a transparent blur, repainted solid down to the street | patch_l3_slope_chatgpt1.png -> patch_l3_slope_fill.png | SIFT |
| l2_wall | L2 (Panel 1 far city, cam ~12) | patch_l2_wall_input.png (320x240, grey rectangle) | the pale wall between two towers, smeared into vertical streaks, repainted as solid plaster | patch_l2_wall_chatgpt1.png -> patch_l2_wall_fill.png | SIFT |
| l0_sky_twin, l1_land_twin_a, l1_land_twin_d | L0, L1, Panel 2 L1 | see ArtDirection/far/twin/LEDGER.md | ChatGPT twins of the panorama strip | patch_*_fill.png (far_twins.py) | same framing |
