# IV. Behind the Ink: Visual Production

<p align="center">
  <a href="../../README.md">Entrance</a> &nbsp;&middot;&nbsp;
  <a href="README.md">Archive Index</a> &nbsp;&middot;&nbsp;
  <a href="world.md">I. World</a> &nbsp;&middot;&nbsp;
  <a href="children.md">II. Children</a> &nbsp;&middot;&nbsp;
  <a href="prototypes.md">III. Prototypes</a> &nbsp;&middot;&nbsp;
  <strong>IV. Behind the Ink</strong> &nbsp;&middot;&nbsp;
  <a href="cinematics.md">V. Cinematics</a> &nbsp;&middot;&nbsp;
  <a href="living-world.md">VI. Living World</a> &nbsp;&middot;&nbsp;
  <a href="engineering.md">VII. Engineering</a> &nbsp;&middot;&nbsp;
  <a href="sound.md">VIII. Sound</a>
</p>

---

Ochrebound's visual rule is straightforward: the player should see gouache washes on cotton-rag paper, dip-pen ink with purposeful line weight, warm golden-ochre sun from the upper left, and cool indigo-violet shade, never raw CGI polygons, plastic specular highlights, or bloom halos. Below is how flat painted plates are broken apart, lit, given physical recess depth, and unified into one frame.

---

## 1. Six-Plane Parallax Decomposition (`L0`–`L5`)

Each of the four Old Quarter panels starts as a unified painted plate and is separated into six depth planes scrolling at distinct parallax ratios so the eye reads valley distance without camera nausea (`L4` play street locked at `1.00`, foreground capped at `1.22`).

<p align="center">
  <img src="../media/pipeline/parallax_6plane_exploded.jpg" alt="Six-plane parallax decomposition splitting Hero Frame Panel I from L0 Sky, L1 Mountains, L2 Aqueducts, L3 Mid-Town, and L4 Play Street into the assembled street." width="100%" /><br />
  <sub><em><strong>Panel I Depth Stack:</strong> <code>L0</code> Sky (<code>0.04</code>), <code>L1</code> Mountains &amp; Titan (<code>0.12</code>), <code>L2</code> Aqueducts &amp; Giants (<code>0.24</code>), <code>L3</code> Mid-Town Terraces (<code>0.48</code>), <code>L4</code> Play Street (<code>1.00</code>), and the assembled Hero Frame composite.</em></sub>
</p>

### Eliminating Parallax Seams (`reveal_before` vs. `reveal_v8`)

Whenever a foreground plane scrolls faster than the plane behind it, previously occluded pixels are exposed. An automated camera-sweep audit (`tools/qa/reveal_map.py`) walked the entire street across wide aspect ratios and flagged exposed gaps in bright red so hidden backgrounds could be painted cleanly in.

<p align="center">
  <img src="../media/pipeline/parallax_reveal_before_after.jpg" alt="Parallax reveal diagnostic maps comparing exposed red camera-edge washes before repair against after v8 gap-fill across L0 through L4." width="100%" /><br />
  <sub><em><strong>Gap-Fill Diagnostic:</strong> Green marks original plate paint, gold marks filled behind-layer paint, and red marks exposed washes. Across eight passes, exposed red washes fell from <code>359,600 px</code> to <code>144 px</code> on <code>L0</code> while extending <code>L4</code> cleanly across all four panels.</em></sub>
</p>

---

## 2. Albedo & Tangent-Space Normal Maps

Because URP 2D hearth lights (the Door's glow, the blacksmith's forge, the brick kiln oven, and hanging street lanterns) illuminate both the characters and the limestone facades dynamically, every street plate carries a paired tangent-space normal map (`_n.png`).

<p align="center">
  <img src="../media/pipeline/normal_maps_overview.jpg" alt="Side-by-side comparison of hand-painted gouache play planes L4 for Panels I and II against their paired tangent-space normal maps L4_n." width="100%" /><br />
  <sub><em><strong>Panels I &amp; II Albedo vs. Normals:</strong> Stone ashlar joints, timber rafters, roof tiles, and brick arches catch warm hearth bounces without breaking painted ink edges.</em></sub>
</p>

---

## 3. Painted Recesses with Real Depth (`FacadeRelief.hlsl`)

Painted doorways and oven mouths normally stay flat as the camera passes. To give key openings real 3D reveal depth without turning the street into 3D geometry, four openings (**the Door of the Kiln**, **the bakery oven firebox**, **the west mid-town arcade arch**, and **the tall mid-town arch**) are ray-marched inside `FacadeRelief.hlsl` and `RevealedFace.hlsl`.

- **Rigid back planes, never rubber-sheeted depth:** Continuous monocular depth maps smeared painted interiors; each opening uses one rigid cel back plane (`0.35 m` on the street, `0.80–0.90 m` in mid-town) with painted reveal ramps only where the illustrator actually drew a jamb reveal.
- **Material truth on revealed masonry:** Newly exposed stone faces take coursing colour from three taps along the frame's own edge, blended with warm paving bounce under soffits, cool skylight on sills, rain runoff streaks below drip edges, rising damp near the ground, and hearth soot above real fire mouths (`_OchreHearth1/2`).
- **Zero wall drift:** `LiveStreetTests.OnlyTheRecessesMoveAndTheWallsStayPut` toggles relief on and off inside one frame and verifies `0` differing pixels outside the four pocket crops.

<p align="center">
  <img src="../media/pipeline/facade_relief_pockets.jpg" alt="Four-row technical sheet for FacadeRelief showing painted openings, segmentation masks, rigid depth maps, and vertical reveal gradients for the Door, bakery oven, and two mid-town arches." width="100%" /><br />
  <sub><em><strong>Relief Pocket Review Sheet (<code>ArtDirection/relief/review/pockets.jpg</code>):</strong> Columns left to right: painted plate, segmentation mask, rigid depth map, and reveal ramp gradient.</em></sub>
</p>

---

## 4. Foreground Occluders & Passable 2.5D Space

To let Ishia and Kai step *into* the Laundry Arch, walk *behind* the stone well in Old Kiln Square, and ascend the Dye-Makers' Stair behind its stone balustrade without popping, dedicated foreground occluder masks sit above the play plane and sort cleanly over the children at exact depth thresholds.

<p align="center">
  <img src="../media/pipeline/home_arch_occluder_layers.jpg" alt="Three foreground occluder verification sheets: the Laundry Arch stone ring and oil jar cutout, Old Kiln Square well pass check, and Dye-Makers' Stair balustrade occlusion check." width="100%" /><br />
  <sub><em><strong>Passable 2.5D Props:</strong> <code>O_home_arch.png</code> (stone ring, oil jar, and leaning sticks), Old Kiln Square well occlusion pass, and the Dye-Makers' Stair balustrade verification.</em></sub>
</p>

---

## 5. One Print Over Everything (`CinemaPrint.shader`)

Painted plates, sprite-sheet children, and animated colossi originate from three distinct pipelines. A final screen-space pass (`CinemaPrintFeature` on the URP 2D renderer) binds them into one photographed place:

- **Narrow halation** spilling only onto surfaces darker than adjacent light sources (zero white clipping, zero neon bloom).
- **Pinned print density curve** (`+6–7 %` mid-tone luma contrast with `0` crushed blacks).
- **24 fps fine print grain** fading out cleanly in bright highlights (still and halved under Reduced Motion).
- **Giant-laugh shadow:** When Orom-Bael or a royal Giant laughs at the children, light dips, contrast deepens, shadows cool, and frame corners draw in smoothly over `1.2 s` and lift over `2.4 s`.

---

## 6. Hand-Engraved Wordmark & Measured Typography

The original type trials compared the strokes at 1000 pixels per em. The final interface uses Cormorant Garamond for
headings, reading text and controls. Amiri 1.003 carries the Arabic and Persian names, shaped offline with HarfBuzz
in `tools/art/arabic_plates.py`. The engraved wordmark has its own spacing and outline.

<p align="center">
  <img src="../media/pipeline/wordmark_hand_engraved.jpg" alt="Ochrebound typographic specimen showing Ibrahim Sultan presents OCHREBOUND: To the world, for the world, with Iron-gall, Walnut, Rubric, and Vellum ink values." width="92%" /><br />
  <sub><em><strong>Manuscript Ink Palette &amp; Bookplate:</strong> Iron-gall <code>#2A1B12</code>, Walnut <code>#583F30</code>, Terracotta Rubric <code>#9A3B22</code>, and Cotton-Rag Vellum <code>#F3E9DC</code>.</em></sub>
</p>

### The Presshouse • 12 December 2026

![The Presshouse, a pearwood stamp holding the aqueduct and the terracotta sun](../media/pipeline/presshouse.jpg)

A scribe can finish the word and a mason can cut the same arch. **Noor** is the pen hand for letters. Its long
descenders turn back toward the next line. **Lintel** pairs inscription capitals with quieter small capitals.
Both carry an alternate O with the aqueduct in its counter. The engraved title, Cormorant reading text and
shaped Amiri plates keep their original roles.

**Cuts** collects thirty-two printer’s marks. Read the first row from the O through the High Parapet to the
Eastern Scar. The walled arch starts the next row. The checked thumbprint belongs beside a tested page.
Ishia’s scarf and Kai’s plumb bob sit side by side on the last row.

![The oath in Noor above all thirty-two marks, including Comma, the Chalk-Moth and the Proof-Seal](../media/pipeline/presshouse_marks.jpg)

The browser tab uses one opening at 16 pixels. The Field Guide keeps two at 24. From 32 pixels the bridge has
three arches, and the large mark brings back the ledge and stone feet. The maskable version keeps every inked
pixel inside a circle with radius 40% of the square. Run `python3 -I tools/qa/icon_check.py path/to/package`
to verify the tab, Apple touch and app images against a packaged build. The two sheets above are type specimens.
The game downloads no extra font files for them.

---

<p align="center">
  <a href="prototypes.md">&larr; Exhibit III: Worlds That Came Before</a> &nbsp;&middot;&nbsp;
  <a href="cinematics.md">Next Exhibit: V. The Cinematic Archive &rarr;</a>
</p>
