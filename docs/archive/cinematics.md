# V. The Cinematic Archive

<p align="center">
  <a href="../../README.md">Entrance</a> &nbsp;&middot;&nbsp;
  <a href="README.md">Archive Index</a> &nbsp;&middot;&nbsp;
  <a href="world.md">I. World</a> &nbsp;&middot;&nbsp;
  <a href="children.md">II. Children</a> &nbsp;&middot;&nbsp;
  <a href="prototypes.md">III. Prototypes</a> &nbsp;&middot;&nbsp;
  <a href="behind-the-ink.md">IV. Behind the Ink</a> &nbsp;&middot;&nbsp;
  <strong>V. Cinematics</strong> &nbsp;&middot;&nbsp;
  <a href="living-world.md">VI. Living World</a> &nbsp;&middot;&nbsp;
  <a href="engineering.md">VII. Engineering</a> &nbsp;&middot;&nbsp;
  <a href="sound.md">VIII. Sound</a>
</p>

---

Ochrebound's visual storytelling evolved across multiple film iterations — from early ten-part dialogue-free story studies for Milestone 1, to a twenty-second Door reveal, through three editing passes of the opening teaser, to the sixty-second film currently live on the web plus three silent living-room films playing behind the Laundry Arch.

## Catalogue of Recovered Films & Cuts

| Film | Length | Status | Purpose & Notes |
| :--- | :---: | :--- | :--- |
| **Opening Teaser (Shipped)** | `60.0 s` | **Shipped (Live)** | Plays after clicking *Story* or *Wander* while raw WebAssembly streams in the background (`web_cinematic/opening_cinematic.mp4`). |
| **Opening Teaser v1 (13-Shot Cut)** | `55.7 s` | **Archived / Cut** | Early editorial assembly preserving three removed shots: blueprint-to-aqueduct dissolve, flooded bridge collapse, and foundry brass automaton. |
| **Opening Teaser v2 & v3** | `55.7 s` | **Archived / Iterative** | Intermediate pacing cuts tightening transitions before locking the final 60-second edit. |
| **The Door Reveal Film** | `19.9 s` | **Historical** | Original twenty-second entry sequence descending from the Cloud Citadel to Ishia opening the glowing Door (`web_cinematic/door_film.mp4`). |
| **Home Room Silent Films A / B / C** | `3 × 7.9 s` | **Shipped (Live)** | Play silently inside the children's sunlit room behind the Laundry Arch (`HomeFilm`) while the street's score plays on. |
| **Early Dialogue-Free Studies (01–10 + Insert A)** | `10–15 s` each | **Historical / Milestone 1** | Ten 22 Nov story films built for the dropped Sunlit Margin era (Copyhouse cliff, smooth pages, thumbprints, Ishia's and Kai's choice mornings). |
| **"The Unchecked Page" (In-Engine)** | `10.0 s` | **Dropped (27 Nov)** | Milestone 1 in-engine Cinemachine + Timeline prologue (`UncheckedPage`) retiring with `SunlitMargin`. |

---

## 1. The Shipped Opening Teaser (`60.0 s`)

The live opening sequence introduces the Basin's scale disparity without spoken exposition: a foggy night silhouette of the northern ridge, Ishia and Kai in a lantern-lit alley, Orom-Bael waking across the mountain spine, a rooftop leap beneath a towering Giant, the foundry gearworks, an airship docking at the Cloud Citadel, and the children climbing the mossy stairs to pull open the bronze ring of the Door.

<p align="center">
  <img src="../media/cinematics/opening_shipped_sheet.jpg" alt="Eight-beat storyboard of the shipped 60-second opening teaser from foggy night ridge to Ishia gripping the glowing Door ring." width="100%" /><br />
  <sub><em><strong>Shipped Opening Teaser Storyboard</strong> — Playable live at <a href="https://ochrebound.ibrahimsultan.com/">ochrebound.ibrahimsultan.com</a> (press <code>Esc</code> at any time to skip cleanly to the golden breath).</em></sub>
</p>

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/cinematics/anim_opening_teaser_clip.gif" alt="Animated highlight from the shipped opening teaser showing Ishia and Kai ascending the mossy steps toward the glowing Door." width="100%" /><br />
      <sub><strong>Live Teaser Highlight</strong> — Approaching the sunlit Door steps before the golden breath fades directly into playable gameplay.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/cinematics/anim_home_sketchbook.gif" alt="Animated highlight from shipped Home Room Film A showing Ishia holding up her aqueduct sketchbook to a laughing Kai." width="100%" /><br />
      <sub><strong>Shipped Home Film A (<code>rest_a</code>)</strong> — Silent in-world loop playing when you press <code>W</code> at the Laundry Arch.</sub>
    </td>
  </tr>
</table>

---

## 2. Archived Alternate & Deleted Cuts

### Opening Teaser v1 (13-Shot Cut — Preserves Deleted Scenes)

Before the opening teaser was tightened to its final edit, v1 included three memorable sequences that were trimmed to keep the cut focused on the Basin and the Door: a hand-drawn blueprint dissolving into the Great Aqueduct (`0:03`), Ishia leaping off a collapsing timber span into rushing water (`0:24`), and a heavy brass foundry automaton looming over Kai and Ishia (`0:31`).

<p align="center">
  <img src="../media/cinematics/opening_v1_cut_sheet.jpg" alt="Eight-beat storyboard of the archived v1 13-shot opening cut preserving the removed blueprint dissolve, flooded bridge, and brass automaton scenes." width="100%" /><br />
  <sub><em><strong>Archived v1 Cut (55.7 s)</strong> — Recovered from 28 Nov editorial archives.</em></sub>
</p>

### Original 20-Second Door Reveal Film (`door_film.mp4`)

An earlier standalone opener descended directly from the high airship through cloud banks onto terracotta roofs and straight into the golden burst of the Door.

<p align="center">
  <img src="../media/cinematics/door_film_sheet.jpg" alt="Eight-beat storyboard of the original 20-second Door Reveal film descending from the Cloud Citadel to the blinding golden door opening." width="100%" /><br />
  <sub><em><strong>Original Door Reveal Film (19.9 s)</strong> — Its final steps-to-door shots were folded directly into the climax of the shipped 60-second teaser.</em></sub>
</p>

---

## 3. Shipped Living-Room Films Behind the Laundry Arch

Three silent room loops (`rest_a`, `rest_b`, `rest_c`) cycle seamlessly whenever Ishia and Kai step home through the Laundry Arch. Each loop runs without voice or separate music so the Old Quarter's score carries softly across the threshold.

<p align="center">
  <img src="../media/cinematics/home_films_triptych.jpg" alt="Triptych of all three shipped Home room silent films: Ishia holding up her sketchbook, playfully tugging Kai's scarf, and pointing at a pigeon on the sunlit windowsill." width="100%" /><br />
  <sub><em><strong>HomeFilm Triptych</strong> — Film A (Sketchbook &amp; Laugh), Film B (Tugging Kai's Scarf), and Film C (A Pigeon at the Sunlit Window).</em></sub>
</p>

---

## 4. Historical Dialogue-Free Story Studies (22 November)

During the Milestone 1 / Meadow Light era, ten short dialogue-free films were authored around the story's core visual motifs: the unlit Copyhouse shedding unchecked "smooth pages," twin ochre thumbprints on stone, Kai reading bridge blueprints against the cliff, and Ishia touching the warm wooden door.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/cinematics/study_copyhouse_page.jpg" alt="Four-beat storyboard of Dialogue-Free Study 01 showing the Copyhouse on the green cliff, a blank page lifting off twin thumbprints, and Kai watching in a wildflower meadow." width="100%" /><br />
      <sub><strong>Study 01 &middot; The Unchecked Page</strong> — A blank page lifts from a stone sill, uncovering two ochre thumbprints before drifting past Kai in the grass.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/cinematics/study_kai_bridge_blueprint.jpg" alt="Four-beat storyboard of Dialogue-Free Study 10 showing Kai on a stone terrace unrolling a hand-drawn bridge blueprint while facing the distant Copyhouse." width="100%" /><br />
      <sub><strong>Study 10 &middot; Kai's Blueprint</strong> — Early character-choice morning sequence showing Kai measuring an arched bridge scroll against the Copyhouse shutter.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/cinematics/study_ishia_warm_door.jpg" alt="Four-beat storyboard of Dialogue-Free Study 09 showing Ishia resting her palm against a warm timber door and looking out over a cliffside town." width="100%" /><br />
      <sub><strong>Study 09 &middot; Ishia at the Warm Door</strong> — Early character-choice morning sequence contrasting Ishia's immediate touch against Kai's cautious distance.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/cinematics/study_two_pages_counter.jpg" alt="Concept plate showing two bridge blueprints side by side: a warm checked plan with red margin note and ochre thumbprint on the left, and a stark white smooth copy without warnings on the right." width="100%" /><br />
      <sub><strong>Key Plate &middot; Checked Plan vs. Smooth Page</strong> — The visual thesis of the story: left carries a red structural warning and ochre thumbprint; right smoothed every doubt away.</sub>
    </td>
  </tr>
</table>

<details>
<summary><strong>Spoiler-Light Canon Concept Plates (Copyhouse Night &amp; The Twin Thumbprints)</strong></summary>

<br />

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/cinematics/study_copyhouse_night.jpg" alt="Concept plate of the Copyhouse standing on a dark ridge under starry night skies with orange firelight glowing inside its open high shutter." width="100%" /><br />
      <sub><strong>Three Years Before</strong> — Firelight and embers rising from the Copyhouse's single high shutter on the night the Sahars sealed it.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/cinematics/study_thumbprints_closeup.jpg" alt="Close-up reference plate of two ochre thumbprints pressed onto warm limestone beside a timber door frame, one large and one small." width="100%" /><br />
      <sub><strong>The Twin Prints</strong> — One adult print and one tiny helper print pressed into limestone: the recurring motif carried from Milestone 1 into the Field Ledger.</sub>
    </td>
  </tr>
</table>

</details>

---

<p align="center">
  <a href="behind-the-ink.md">&larr; Exhibit IV: Behind the Ink</a> &nbsp;&middot;&nbsp;
  <a href="living-world.md">Next Exhibit: VI. A Living World &rarr;</a>
</p>
