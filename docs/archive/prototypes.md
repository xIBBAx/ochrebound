# III. Worlds That Came Before: Prototype History

<p align="center">
  <a href="../../README.md">Entrance</a> &nbsp;&middot;&nbsp;
  <a href="README.md">Archive Index</a> &nbsp;&middot;&nbsp;
  <a href="world.md">I. World</a> &nbsp;&middot;&nbsp;
  <a href="children.md">II. Children</a> &nbsp;&middot;&nbsp;
  <strong>III. Prototypes</strong> &nbsp;&middot;&nbsp;
  <a href="behind-the-ink.md">IV. Behind the Ink</a> &nbsp;&middot;&nbsp;
  <a href="cinematics.md">V. Cinematics</a> &nbsp;&middot;&nbsp;
  <a href="living-world.md">VI. Living World</a> &nbsp;&middot;&nbsp;
  <a href="engineering.md">VII. Engineering</a> &nbsp;&middot;&nbsp;
  <a href="sound.md">VIII. Sound</a>
</p>

---

Between **20 November** and **4 December 2026**, Ochrebound went through **186 commits** and four major visual rebuilds. This exhibit preserves the forgotten prototypes, dead ends, and honest failures alongside what replaced them, recovered directly from archived captures and non-destructive Git history extractions.

## Stage 0: The First Vision

<p align="center">
  <img src="../media/prototypes/00_first_draft_vision.jpg" alt="Ochrebound's first concept draft: a sunlit stone city in a gorge with towering aqueduct arches, sky-ships, a colossus leaning over a wall, market awnings with hung cloth, and two children walking a broken ledge." width="100%" />
  <sub><em>The first concept draft, before a line of code. It set the sunlit stone, the towering arches, the colossus who leans over the wall, the hung cloth and the two children on the ledge. The sky-ships did not survive.</em></sub>
</p>

<p align="center">
  <img src="../media/prototypes/first_draft_vs_today.jpg" alt="The first concept draft beside the shipped Old Quarter by day and the High Parapet at night." width="100%" />
  <sub><em>Where it started and what it became.</em></sub>
</p>

## Chronological Timeline of Eras

| Era | Dates & Anchors | What It Tried to Solve | Why It Changed |
| :--- | :--- | :--- | :--- |
| **0. The First Vision** | Before 20 Nov | Set the world in one picture: sunlit stone, towering arches, a leaning colossus, two children. | Everything after it is the road from this picture to a playable street. |
| **1. Gate 1 Movement Room** | 20–21 Nov (`fa383acc`, `db690f97`, tag `baseline-unity63`) | Prove ground-locked strides, crouch, jump arcs, and Cinemachine 3.1 focus on simple stone steps. | Pure test geometry with no town architecture; succeeded at motion gates and graduated into Milestone 1. |
| **2. Milestone 1: Sunlit Margin** | 21 Nov (`adbf5c30`, `5cbccd81`, `7c653e39`) | Full 106 m procedural town (Paper Market, Hesper's Qantara, Drafting Tower, Pillars), Atelier dyes, HarfBuzz Arabic place cards, `"The Unchecked Page"` opening, WebGL build. | Flat uniform outlines and rigid procedural boxes read too sterile; even the noticeboard dialogue noted *"too clean to be real."* |
| **3. Meadow Light & Blender Rebuild** | 22–23 Nov (`84bd75cd`, `e0e69e38`, `56f08822`) | Repaint town under bright cobalt skies and emerald hill crests; rebuild masonry in Blender with `SpriteLitWind` and `GodRay`. | High-saturation cobalt and emerald clashed with warm ochre illumination and still looked visibly geometric. |
| **4. Procedural Painterly 2D Revamp** | 23 Nov (`955d1325`) | Drop outlines completely; paint six value-banded gouache planes in Python (`plane_painter.py`) and build a 2D skeletal cutout colossus (`figure_painter.py`). | Proved value-band separation and aerial haze, but procedural brushwork still lacked the warmth and architectural detail of hand illustration. |
| **5. Illustrated Old Quarter ("Hero Frame")** | 23–26 Nov (`a9c47d61` → `f9588707`) | Drop `SunlitMargin` completely; build a four-panel hand-illustrated street split into six parallax planes with animated craftspeople and living colossi. | Early passes suffered from cloud overlays over the Titan, clipped giant hands, and ghosted robes behind arches, systematically repaired through 27 Nov. |
| **6. Cinema Print, Home, Relief & StitchInk** | 27 Nov – 4 Dec (`864582eb` → `6986e82d`) | Unify media under `CinemaPrint.shader`, add natural gait, Ashkar-Dun revival, Home interior, High Parapet, `FacadeRelief.hlsl`, 7-trick Shadow Ishia loader, `StitchInk`, mobile gate, and custom controls. | Built the full daytime Wander street and zero-stall web shell. |
| **7. Night of the Basin & Chroma-Matted Colossi** | 5–6 Dec (`73de966a`) | Add Hour 4 luminous midnight chiaroscuro, real-phase NASA LRO moon, 55 candlelit village windows, valley mist, night home films, and replace baked-background giant clips with isolated chroma-screen loops (`giant_matte.py`) occluded natively behind punched 4K stone aqueduct arches (`border_px == 0`). | **Current shipped production build** live on `ochrebound.ibrahimsultan.com`. |
| **8. Smooth Pages, Night Mist & the Open Skill** | 8–9 Dec (`3186e678`, `d8e9927f`) | Make the thumbprint a verb (smooth pages checked only against their true words), open the night with a moonlit tone curve and layered mist, give three places real recorded sound, remake Scene 7 of the opening film, seal the visitor page, publish the craft as a skill. | Current. |

---

## Era 1 & Era 2 in Motion: Gate 1 and The Sunlit Margin

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/anim_era1_gate1.gif" alt="Historical Gate 1 prototype animation showing Ishia running and jumping across plain ochre stone blocks on parchment." width="100%" /><br />
      <sub><strong>Era 1 &middot; Gate 1 Blockout (<code>captures/gate1.mp4</code>):</strong> Early locomotion test bench measuring step length, jump apex, and turnaround framing.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/anim_era2_sunlit_margin.gif" alt="Historical Milestone 1 Sunlit Margin animation showing Ishia walking past procedural stalls, noticeboard, and flat stone facades." width="100%" /><br />
      <sub><strong>Era 2 &middot; Milestone 1 Sunlit Margin (<code>captures/margin.mp4</code>):</strong> Full playable prototype with parallax terraces, noticeboards, and Atelier dye stall before the painterly pivot.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/era1_gate1_montage_ishia.jpg" alt="Twelve-frame Gate 1 playtest montage for Ishia showing run, jump, crouch, and wall approach." width="100%" /><br />
      <sub><strong>Gate 1 Playtest Montage (Ishia):</strong> Early automated keystroke telemetry sheet (<code>captures/playtest_ishia</code>), back when sprinting and crouching were still part of the prototype moveset.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/era1_gate1_montage_kai.jpg" alt="Twelve-frame Gate 1 playtest montage for Kai showing upright run, jump, and low crouch absorption." width="100%" /><br />
      <sub><strong>Gate 1 Playtest Montage (Kai):</strong> Matching test sheet for Kai verifying identical jump clearance and physics parity.</sub>
    </td>
  </tr>
</table>

<p align="center">
  <img src="../media/prototypes/era2_margin_arabic_cards.jpg" alt="Six offline HarfBuzz and Amiri Arabic and Persian calligraphy place-name plates from Milestone 1." width="88%" /><br />
  <sub><em><strong>Milestone 1 Typography Artifact:</strong> Offline HarfBuzz + Amiri Arabic/Persian place plates (<code>Art/Places/</code>), built because standard TextMeshPro lacks complex OpenType contextual shaping. Still verified by CI on every push.</em></sub>
</p>

---

## Era 3 & Era 4: Recovered Directly from Git History

Neither the **Meadow Light** cobalt-and-emerald pass (`56f08822`) nor the **Procedural Painterly 2D Revamp** (`955d1325`) remains in the shipped scene; both were preserved only inside Git history. Extracting the exact same world-tile coordinates across both 23 November commits reveals how dramatically the visual direction pivoted in a single day.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/era3_meadow_vs_painterly.jpg" alt="Four-panel Git archaeology comparison showing far_005 and mid_005 tiles transforming from Meadow Light cobalt/emerald (56f08822) to Procedural Painterly ochre gouache (955d1325)." width="100%" /><br />
      <sub><strong>Same World Tiles, Same Day (<code>56f08822</code> &rarr; <code>955d1325</code>):</strong> Left: cobalt cliffs with bright green grass crests. Right: lineless ochre gouache strata painted programmatically in Python.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/era4_cutout_giant_parts.jpg" alt="Four sprites extracted from commit 955d1325 showing the procedural painterly sky and forgotten 2D cutout colossus torso, head, and hauled stone monolith." width="100%" /><br />
      <sub><strong>Forgotten 2D Cutout Colossus (<code>955d1325</code>):</strong> Before the painted colossi along the aqueducts existed, a procedural 2D cutout giant hauled a stone monolith across the far haze plane.</sub>
    </td>
  </tr>
</table>

---

## Era 5: Early Hero Frame Integration (24–25 November)

When the illustrated street first arrived, the mountain ridge was empty and parallax seams were still raw.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/era5_early_hero_24nov.jpg" alt="Early 24 November live Hero Frame walk capture before Orom-Bael or the King were added to the distant ridge." width="100%" /><br />
      <sub><strong>24 Nov &middot; First Living Street Walk:</strong> Before the Titans or Giants arrived on the ridge, with early soft mid-town haze and unrefined foreground leaf blurs.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/evo_03_early_plates.jpg" alt="25 November Hero Frame capture showing an opaque dark cloud masking the sleeping Titan and sky bleeding under the right bridge arch." width="100%" /><br />
      <sub><strong>25 Nov &middot; Early Colossi Integration:</strong> First arrival of Orom-Bael and the King, exposing an opaque dark cloud over the Titan and untrimmed sky beneath the right arch.</sub>
    </td>
  </tr>
</table>

---

## Discarded Experiments & Rejected Passes

Honest development history includes the attempts that broke immersion and had to be thrown away.

### 1. Rejected Giant & Titan Depth Breaches

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/anim_rejected_king_arcade.gif" alt="Rejected giant animation showing the King clipping directly through the stone aqueduct arches in front of the railing." width="100%" /><br />
      <sub><strong>Rejected &middot; King Walking Through the Arcade:</strong> Early giant motion broke plane depth and walked straight through the stone piers. Ultimately solved permanently by shooting isolated chroma-screen loops (<code>giant_matte.py</code>), punching the upper and lower aqueduct arches open in <code>L2.png</code>, and compositing the stacked RGB+Alpha giant videos cleanly behind Unity's real 4K stone piers at sorting order <code>-84</code>.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/prototypes/discarded_titan_cloud_clip.jpg" alt="Rejected Titan animation frame where a dark cloud and massive stone hand break in front of the rooftops." width="100%" /><br />
      <sub><strong>Rejected &middot; Titan Cloud &amp; Foreground Hand:</strong> Dark billowing cloud and overhanging arm violated distant mountain haze; replaced by depth-true loops bound cleanly behind the aqueducts.</sub>
    </td>
  </tr>
</table>

<p align="center">
  <img src="../media/prototypes/discarded_king_arcade_clip.jpg" alt="Peak-frame still of the rejected King arcade breach showing his torso crossing in front of the parapet stone." width="70%" /><br />
  <sub><em>Peak failure frame from <code>ArtDirection/giants/rejected/G1_laugh_ear_walks_through_arcade.mp4</code>, archived as the exact defect that triggered the 201-asset border &amp; occlusion audit.</em></sub>
</p>

### 2. Discarded Teleport, Loader & Menu Directions

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/evo_stitch_cells.jpg" alt="Discarded square pixel-mosaic teleport turning Ishia into boxy tiles behind a walking porter." width="100%" /><br />
      <sub><strong>Discarded &middot; Square Pixel-Mosaic Transition (3–4 Dec):</strong> Square pixel scatter clashed against dip-pen ink and gouache; replaced by charcoal husks and an organic indigo-black lightning seam (<code>StitchInk</code>).</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/evo_loader_early.jpg" alt="Discarded articulated vector-limb acrobat prototype leaping toward a plain stone pillar." width="100%" /><br />
      <sub><strong>Discarded &middot; Vector-Limb Loader Rig (3 Dec):</strong> Rigid geometric limbs and a stiff ponytail spike felt robotic; replaced by 431 SDF-inked silhouette drawings with tied-hair flow physics.</sub>
    </td>
  </tr>
</table>

<p align="center">
  <img src="../media/prototypes/discarded_title_daylight.jpg" alt="Side-by-side comparison of the dropped full-colour daylight menu plate against the shipped sepia ink-and-wash Title Folio." width="100%" /><br />
  <sub><em><strong>Discarded &middot; Daylight Menu vs. Shipped Sepia Folio:</strong> Dropping full daylight colour on the title screen turned entering the Old Quarter into a genuine visual reveal.</em></sub>
</p>

---

<p align="center">
  <a href="children.md">&larr; Exhibit II: Ishia &amp; Kai</a> &nbsp;&middot;&nbsp;
  <a href="behind-the-ink.md">Next Exhibit: IV. Behind the Ink &rarr;</a>
</p>
