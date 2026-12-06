# Far-plane twins (tools/art/far_twins.py)

Owner, 24 Nov 2026: "zero Gaussian blur, smear or stretched fills on any visible part of any parallax layer; repaint it
in our painting pass and wire it into plane_patch.py". tools/qa/reveal_map.py (captures/qa/reveal_v5) found the
far planes' unseen paint was a Gaussian-blurred field: L0 wash 371,568 px (the torn sky over cams 10-13), L1 wash
123,888 px (the far-left range lost to the sky/hills classifier; Panel 2's empty haze block behind the aqueduct's east
end). Each request was painted in an isolated pass, with the strip's own crop attached (in_X.png, global px box in
boxes.json), once.

| Request | Input | Asked for | Output | Used for |
|---|---|---|---|---|
| A sky | in_A.png (strip 0-1400 x 200-1250) | the same painting, ALL land removed, the same sky and clouds continued to the bottom | out_A_sky.png | L0 (l0_sky_twin) |
| A land | in_A.png | the same painting, every building removed; mountains kept; foothills, groves, valleys painted down to the bottom | out_A_land.png | (superseded by A land key) |
| A land key | follow-up in the A land chat | that landscape with the sky replaced by flat magenta | out_A_land_key.png | L1 (l1_land_twin_a): colour + cut-out |
| B sky | in_B.png (1300-2700) | as A sky | out_B_sky.png | L0 |
| C sky | in_C.png (2600-4000) | as A sky, also no stray marks in the sky | out_C_sky.png | L0 |
| D land | in_D.png (4060-5460) | the aqueduct and every building removed; the land behind painted complete | out_D_land.png | Panel 2 L1 (l1_land_twin_d) |

Registration: every answer is the crop at 1448 x 1086 (SIFT: uniform scale 1400/1448, offset < 1.5 px), laid by resize.
The keyed land is an independently painted composition (its ridge matches the strip's peaks within ~20 px); its colour is un-mixed
from the magenta at the ridge and Lab-matched onto the range the opening view shows; 40 px cross-fade where it meets that
painted range, enclosed sky pockets filled. What Panel 1's opening view shows of L0 and L1 is never touched.
