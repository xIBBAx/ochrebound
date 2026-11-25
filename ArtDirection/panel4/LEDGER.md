# Panel 4: Old Kiln Square (25 Nov 2026, session 1693e70c)

Owner: "create the forward background image ... for more space"; "extend the panel even more ... don't clutter".
Lore: the Act I square of docs/lore/OCHREBOUND_Master_Narrative.txt (the bakery's two brick kilns, Mirek the binder
under his striped canopy, townsfolk with their books, a Giant Survey Lantern bracket on the high retaining wall); the
street ends against a sealed kiln vault (the bible's "Abandoned Kiln-Vaults & Sealed Blind Arches"). No story beats.

1. Anchor: the GAME's own frame at the street's end (edit-mode 4K still at cam 37.63, giants, ships, god rays and the
   framing leaves hidden: `ochrebound-tools/um/live/anchor_shot.cs`), right 1512 px -> `ArtDirection/anchors/`.
2. ChatGPT (GPT-6.2, thinking High). A free "continue to the right" came back re-composed (a deep plaza, a symmetric
   stair: 11 SIFT inliers, unusable): `raw_plates/panel_04_chatgpt.png`, not used. A strict OUTPAINT worked: the
   canvas = the anchor on the left, flat grey to be painted on the right (3:1), "fill only the grey, keep the left exactly,
   same narrow bridge walkway and arches" -> `raw_plates/panel_04_raw.png` (2172 x 724).
3. `panel_stitch.py --panel 4 --anchor ... --anchor-cam 37.63,3840,2160,2328`: raw -> anchor 553 inliers (median 1.46 px),
   anchor -> plate from the camera (scale 0.82130, x0 9102.9; SIFT check 1846 inliers, 0.82129 / 9102.9 / 0.0), colour
   lock dE 4.8 on the agreeing overlap, seam inside Panel 3's last 250 px -> `plate_1234_x2.png` (14430 px).
4. `panel_frame.py --panel 4` (PANELS[4]: the painted smoke erased; the kilns get live particle smoke in the builder),
   `panel_grade.py --panel 4` (Panel 3's planes first restored to living_extras' graded originals), `living_extras.py`
   (Panel 4's far planes empty: Panels 1-2's far planes cover the whole walk; its six bridge arches opened onto the far
   city), pad4 (the 4565 px plane trimmed to 4352 on the right: the street now ends at plate x 14417), seam seal
   (P3|P4: 655 see-through texels -> 0).
5. Builder: Panel 4's lane at canvas y 1543 (its props stand further forward than Panel 3's), workers binder + reader
   (cinematic/actors/LEDGER.md), kiln smoke at marks kiln_a / kiln_b.
6. Session 3f4e4b50 (25 Nov 2026, evening): the seam moved left into content where Panel 4 matches the GAME frame
   (`--seam-ref/--seam-keep`: x 9560-9828, mean dE 9.3), panel_frame reran (origin 9742, canvas 5088 px); pad4 now gives
   a plane wider than 4352 px a container twice as wide (8704 -> 8192, same 16/17), so nothing is trimmed and the street
   ends at the sealed kiln-vault arch (plate x 14430; the camera stops at 54.47 m, the east wall at 61.23 m).
   seam_seal samples the earlier panel into the later panel's own width (P3|P4: 1121 see-through texels -> 0).
   Sorting: with four panels the builder's old "panel N at planeOrder + N - 3" tied Panel 4 with the clouds, the Titan,
   the giants and the kiln smoke; now panel pn = planeOrder - (n - pn) (giants/LEDGER.md). Panel 3's corner leaf (cut
   by its painting 82 px above the frame's bottom) floated over the bridge once Panel 4 continued the street: framing
   leaves that do not reach the bottom edge are no longer drawn when a later panel follows.
   The kids' lanes: Panels 2 and 3 now share canvas 1525 (a 1.3 cm lip at their join stopped Kai walking west: the
   controller climbs risers of 5 cm and up only); Panel 4's 7.7 cm step at 41.6 m is climbed (kai_test: 0.850 m
   minimum spacing, walk to x 61.01 and back).
