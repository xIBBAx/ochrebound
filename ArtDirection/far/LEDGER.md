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
