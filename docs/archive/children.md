# II. The Children — Ishia and Kai

<p align="center">
  <a href="../../README.md">Entrance</a> &nbsp;&middot;&nbsp;
  <a href="README.md">Archive Index</a> &nbsp;&middot;&nbsp;
  <a href="world.md">I. World</a> &nbsp;&middot;&nbsp;
  <strong>II. Children</strong> &nbsp;&middot;&nbsp;
  <a href="prototypes.md">III. Prototypes</a> &nbsp;&middot;&nbsp;
  <a href="behind-the-ink.md">IV. Behind the Ink</a> &nbsp;&middot;&nbsp;
  <a href="cinematics.md">V. Cinematics</a> &nbsp;&middot;&nbsp;
  <a href="living-world.md">VI. Living World</a> &nbsp;&middot;&nbsp;
  <a href="engineering.md">VII. Engineering</a> &nbsp;&middot;&nbsp;
  <a href="sound.md">VIII. Sound</a>
</p>

---

Ochrebound's two protagonists share one movement tuning (`MovementTuning`): identical ground speed (`1.5 m/s`), jump arc, and responsiveness. Everything that separates them lives in proportion, acting, silhouette, and secondary cloth motion.

| Trait | Ishia Sahar, 14 | Kai Sahar, 16 |
| :--- | :--- | :--- |
| **Height** | `1.50 m` | `1.64 m` |
| **Silhouette** | Twin buns with red ribbons, brass goggles, knitted vermilion scarf, puffed bloomers, twin leather pouches | Upright stance, father's cut-down deep-indigo drafting coat to mid-calf, scroll tube, rust scarf |
| **Cadence & Gait** | `180 steps/min`, `0.50 m` stride; leads with head and hands, quick curiosity | `168 steps/min`, `0.535 m` stride; settles weight first, watchful pause before turning |
| **Cloth Physics** | Live `VerletChain2D` scarf (`ScarfRibbon`) trailing behind movement and locking across `StitchInk` blinks | Long coat panels following stride with natural inertia |

---

## Orthographic Turnarounds & Canonical Studies

Every in-game frame of Ishia and Kai derives from one locked design per child so face, garment hems, ink weight, and palette never drift across hundreds of drawings.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/ishia_turnaround_ortho.jpg" alt="Ishia Sahar full-body orthographic turnaround sheet showing front, side, and back T-poses." width="100%" /><br />
      <sub><strong>Ishia — Full Orthographic Turnaround</strong> — Front, side, and back views locking tunic embroidery, fringed scarf tails, hip pouches, and laced boots.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/kai_turnaround_ortho.jpg" alt="Kai Sahar full-body orthographic turnaround sheet showing front, side, and back T-poses." width="100%" /><br />
      <sub><strong>Kai — Full Orthographic Turnaround</strong> — Front, side, and back views establishing the long tailored drafting coat, cream waistcoat, belt satchel, and rust scarf.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/ishia_canonical_sheet.jpg" alt="Ishia Sahar canonical reference sheet with three standing views and two close-up facial studies." width="100%" /><br />
      <sub><strong>Ishia — Canonical Reference Sheet</strong> — Standing proportions alongside front and profile facial expression studies.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/kai_canonical_sheet.jpg" alt="Kai Sahar canonical reference sheet showing early brow goggles before the canon shifted him to bare hair and brass spectacles." width="100%" /><br />
      <sub><strong>Kai — Canonical Reference Sheet</strong> — Early study wearing goggles on his brow; story canon later separated their silhouettes by keeping goggles strictly on Ishia and giving Kai bare hair and brass spectacles.</sub>
    </td>
  </tr>
</table>

---

## From 3D Maquette & Geodesic Rigging to Painted Sprites

3D exists in Ochrebound strictly as an orthographic drawing maquette — players never see CGI. Each maquette had fused initial hands replaced with custom three-joint articulated hands (`sculpt_hand.py`), was bound with geodesic voxel weights (`maquette_rig.py`), and was audited at extreme arm swings until tearing artifacts were eliminated.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/ishia_maquette_clay.jpg" alt="Ishia 3D maquette clay renders comparing geodesic arm-swing skinning tears before and after weight cleanup." width="100%" /><br />
      <sub><strong>Ishia — Rig Weight Audit</strong> — Orthographic Blender clay renders catching sleeve and tunic spikes across forward and back arm swings before painting.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/kai_maquette_clay.jpg" alt="Kai 3D maquette clay renders comparing coat and sleeve skinning before and after weight cleanup." width="100%" /><br />
      <sub><strong>Kai — Rig Weight Audit</strong> — Matching five-pose isolation pass auditing coat skirt separation and elbow folding at gameplay camera angle (65°).</sub>
    </td>
  </tr>
</table>

---

## Three-Channel Shipped Sprite Atlases

Each character ships as three synchronized 2D sprite sheets generated by `tools/art/paint.py` and `pack_unity.py`: gouache **Colour** (`_0.png`), orthographic **Normals** (`_0_n.png`) so forge and oven hearths model their folds, and an RG16 **Paint-Class & Ink Mask** (`_0_m.png`) separating every garment from its ink line so runtime dyes never tint the pen outlines.

<p align="center">
  <img src="../media/children/ishia_sprite_breakdown.jpg" alt="Ishia three-channel sprite pipeline showing gouache colour atlas, normal map atlas, and green/red paint-class ink mask atlas." width="100%" /><br />
  <sub><em><strong>Ishia Shipped Atlases</strong> — Colour (<code>ishia_0.png</code>), Normals (<code>ishia_0_n.png</code>), and Paint-Class/Ink Mask (<code>ishia_0_m.png</code>).</em></sub>
</p>

<p align="center">
  <img src="../media/children/kai_sprite_breakdown.jpg" alt="Kai three-channel sprite pipeline showing deep-indigo gouache colour atlas, normal map atlas, and paint-class ink mask atlas." width="100%" /><br />
  <sub><em><strong>Kai Shipped Atlases</strong> — Colour (<code>kai_0.png</code>, lifted from near-black brown to true deep indigo <code>#2E3A60</code> so interior ink lines read clearly), Normals (<code>kai_0_n.png</code>), and Paint-Class/Ink Mask (<code>kai_0_m.png</code>).</em></sub>
</p>

---

## Ground-Locked Locomotion & Companion Moments

Walk drawings are indexed directly by real ground distance travelled rather than wall-clock time, with heel, flat foot, and ball moving backward at exact walking velocity while planted (measured runtime foot drift `≤ 0.019 px`).

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/ishia_locomotion_strip.jpg" alt="Four shipped full-body drawings of Ishia: idle stance, walk contact, walk passing, and jump apex." width="100%" /><br />
      <sub><strong>Ishia — Key Locomotion Drawings</strong> — Idle, contact, passing, and jump apex locked to a single baseline.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/kai_locomotion_strip.jpg" alt="Four shipped full-body drawings of Kai: idle stance, walk contact, walk passing, and jump apex." width="100%" /><br />
      <sub><strong>Kai — Key Locomotion Drawings</strong> — Matching ground line with longer stride and upright coat swing.</sub>
    </td>
  </tr>
</table>

### Historical Character Select vs. Shipped Duo

In Milestone 1 (*The Sunlit Margin*), the player chose one sibling on a parchment selection screen while the other stayed off-screen. In the shipped Old Quarter, both siblings walk the street together — Kai follows Ishia step for step, pauses when she gazes, reacts to her beckon, and enters Home beside her.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/anim_character_select.gif" alt="Historical Milestone 1 character select animation choosing between Ishia Sahar and Kai Sahar over warm parchment." width="100%" /><br />
      <sub><strong>Historical Milestone 1 Select (<code>captures/select.mp4</code>)</strong> — <em>"Who walks the Margin this morning?"</em> toggling between Ishia (<em>"She touches before she reads the label"</em>) and Kai (<em>"He maps before he walks"</em>).</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/children/siblings_resting_home.jpg" alt="Ishia sitting on the woven rug inside Home holding up her sketchbook of the aqueducts to show a laughing Kai." width="100%" /><br />
      <sub><strong>Shipped Together (<code>HomeFilm</code>)</strong> — In the live Old Quarter both children travel side by side, and stepping behind the Laundry Arch reveals quiet sibling moments at home.</sub>
    </td>
  </tr>
</table>

<p align="center">
  <img src="../media/children/character_select_m1.jpg" alt="Still frame of the historical Milestone 1 character select screen showing both siblings on ochre stone." width="76%" /><br />
  <sub><em>Historical Milestone 1 selection still (21 Nov 2026) — preserved as part of Ochrebound's character evolution.</em></sub>
</p>

---

<p align="center">
  <a href="world.md">&larr; Exhibit I: The World Atlas</a> &nbsp;&middot;&nbsp;
  <a href="prototypes.md">Next Exhibit: III. Worlds That Came Before &rarr;</a>
</p>
