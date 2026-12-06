# VI. A Living World

<p align="center">
  <a href="../../README.md">Entrance</a> &nbsp;&middot;&nbsp;
  <a href="README.md">Archive Index</a> &nbsp;&middot;&nbsp;
  <a href="world.md">I. World</a> &nbsp;&middot;&nbsp;
  <a href="children.md">II. Children</a> &nbsp;&middot;&nbsp;
  <a href="prototypes.md">III. Prototypes</a> &nbsp;&middot;&nbsp;
  <a href="behind-the-ink.md">IV. Behind the Ink</a> &nbsp;&middot;&nbsp;
  <a href="cinematics.md">V. Cinematics</a> &nbsp;&middot;&nbsp;
  <strong>VI. Living World</strong> &nbsp;&middot;&nbsp;
  <a href="engineering.md">VII. Engineering</a> &nbsp;&middot;&nbsp;
  <a href="sound.md">VIII. Sound</a>
</p>

---

Every still and animated loop on this page was captured directly from the live shipped web build at [`ochrebound.ibrahimsultan.com`](https://ochrebound.ibrahimsultan.com/) running in hardware-accelerated Chrome on **Painterly High**. Nothing here is concept art or unshipped work; every mechanic shown is playable right now in the **Wander** edition.

---

## 1. Movement, Depth Climbs & StitchInk

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/anim_way_home.gif" alt="Live production animation showing Ishia and Kai turning into the Laundry Arch, ascending the shaded alley steps, and fading gently into their sunlit home room." width="100%" /><br />
      <sub><strong>The Way Home (<code>W</code> / <code>S</code> at the Laundry Arch):</strong> Both children cross the sill behind the stone ring occluder, shrink tread by tread into alley shade, and arrive in their sunlit room.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/anim_high_parapet_climb.gif" alt="Live production animation showing Ishia and Kai climbing the thirteen stone treads of the Dye-Makers' Stair through fig leaves onto the High Parapet overlook." width="100%" /><br />
      <sub><strong>The High Parapet Climb (<code>W</code> / <code>S</code> at the Dye-Makers' Stair):</strong> Thirteen worn stone steps guided by fireflies, opening out onto the whole Basin panorama under all four colossi.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/live_stitch_ink.gif" alt="Live 60 fps GPU capture of Ishia chaining StitchInk teleports across the bridge with charcoal ink husks and an indigo-black lightning seam." width="100%" /><br />
      <sub><strong>Noor's Thimbles in Motion (<code>Q</code> or Left Click):</strong> Frame-0 charcoal husks (<code>OchreStitchHusk</code>), an organic ink seam (<code>OchreStitchInk</code>), and a locked trailing scarf across rapid chains.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/evo_stitch_ink.jpg" alt="Freeze-frame still of a live StitchInk teleport showing both Kai and Ishia's charcoal ink husks linked across the bridge by an indigo-black seam." width="100%" /><br />
      <sub><strong>Freeze-Frame Inspection:</strong> Kai follows a heartbeat behind Ishia on every press, leaving two crisp ink poses linked across the page's grain.</sub>
    </td>
  </tr>
</table>

---

## 2. Hours of Day, Craftspeople & Colossi

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/anim_hours_cycle.gif" alt="Live animated lighting cycle morphing the sunlit Old Quarter across Golden Afternoon, Early Morning, Amber Dusk, and Silver Overcast." width="100%" /><br />
      <sub><strong>Hour of the Quarter (<code>H</code> Key):</strong> Smoothly shifts global ambient light, sky washes, hearth dominance, and cinema print warmth across five live lighting states, culminating in Night of the Basin.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/anim_door_forge_sparks.gif" alt="Live animation beside the Door of the Kiln showing the blacksmith showering incandescent sparks off his anvil, curling chimney smoke, and the King lowering a bread basket." width="100%" /><br />
      <sub><strong>Town Life &amp; Hearths:</strong> Blacksmith sparks, curling chimney plumes leaning with <code>WindField</code>, warm Door radiance, and the King lowering bread behind the aqueduct.</sub>
    </td>
  </tr>
</table>

<p align="center">
  <img src="../media/living/hours_4up_grid.jpg" alt="Side-by-side comparison of Golden Afternoon, Early Morning, Amber Dusk, and Silver Overcast captured live at The Shared Bridge." width="100%" /><br />
  <sub><em><strong>Daytime Hours Side-by-Side:</strong> Captured at The Shared Bridge while the colossi continue acting independently overhead.</em></sub>
</p>

### Night of the Basin (Hour 4)

Press `H` past Silver Overcast to enter **Night of the Basin**: luminous Prussian-cobalt moonlight cools unlit stonework and foliage (`NightVision.hlsl`) while warm hearths, lanterns, the Door of the Kiln, and fifty-five layered village windows stay golden amber; tonight's real NASA LRO lunar phase hangs overhead; drifting periwinkle valley mist rises below the aqueduct; shopkeepers retire to empty stalls while Comma curls by the kiln threshold; and all four chroma-matted colossi keep slow nocturnal vigil behind Unity's 4K stone arches.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/live_night_parapet.gif" alt="Live GPU capture of Night of the Basin on the High Parapet with the King's damask robe billowing and Queen's sleeves stirring cleanly behind the 4K stone aqueduct." width="100%" /><br />
      <sub><strong>High Parapet at Midnight:</strong> Real-phase moon centered between the King and Queen over 55 candlelit village windows, with zero silhouette haloing during motion.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/live_night_street.gif" alt="Live GPU capture of Ishia and Kai walking the moonlit Old Quarter street past glowing hearths, lanterns, fireflies, and the Walled-Up Arch." width="100%" /><br />
      <sub><strong>Curfew Street Walk:</strong> Warm lantern pools, fireflies on the Dye-Makers' Steps, and all four colossi clearly silhouetted under starry night sky.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/night_door_kiln.jpg" alt="The Door of the Kiln glowing warm amber on the moonlit bridge while Ishia and Kai stand on its stone steps." width="100%" /><br />
      <sub><strong>The Door at Midnight:</strong> Golden threshold light cutting across cool moonlit masonry while Comma sleeps by the step.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/night_home_room.jpg" alt="Ishia sketching on the woven rug and Kai resting on the bed inside their candlelit home room with the moonlit starry aqueduct visible outside." width="100%" /><br />
      <sub><strong>Home by Candlelight:</strong> Dedicated nocturnal home films paired with the moonlit aqueduct outside the shutters.</sub>
    </td>
  </tr>
</table>

---

## 3. Quiet Interactions: Inspect, Rest, Beckon, Viewfinder & Keepsakes

Ochrebound keeps the screen free of permanent HUD bars. An inked Cormorant glyph breathes softly in world space only when you stand beside an inspectable site, threshold, or stair; pressing `R` lets the siblings pause and gaze out over the valley; pressing `C` calls to nearby craftspeople and wakes Comma on the presshouse sheets.

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/inspect_presshouse_comma.jpg" alt="Live Presshouse inspection slip reading Fresh sheets warming beside the platen. Comma sleeps on whichever page matters most, while The Shared Bridge ribbon appears above." width="100%" /><br />
      <sub><strong>Inspecting The Presshouse (<code>E</code>):</strong> Reveals a thumbprinted parchment margin slip and nudges Comma awake on the warm printed sheets.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/inspect_door_kiln.jpg" alt="Live Door of the Kiln inspection slip reading Cut into the lintel and worn smooth by palms: To the world, for the world." width="100%" /><br />
      <sub><strong>Inspecting The Door of the Kiln (<code>E</code>):</strong> Pulses the Door's warm lantern glow and stirs Chalk-Moths along the ivy-draped stone arch.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/feature_viewfinder.jpg" alt="Live Viewfinder framing overlay with corner crop ticks and bottom controls for pan, zoom, freeze, hour of day, guides, and keeping a postcard." width="100%" /><br />
      <sub><strong>Interactive Viewfinder (<code>V</code>):</strong> Pan, zoom, freeze motion on any frame (<code>Space</code>), switch the Hour of Day (<code>H</code>), toggle composition guides (<code>G</code>), and export a clean PNG (<code>P</code>).</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/feature_postcard_kept.jpg" alt="Live confirmation toast Postcard kept in the bottom left corner while the King pours a massive waterfall curtain over the aqueduct." width="100%" /><br />
      <sub><strong>Keep a Postcard (<code>P</code>):</strong> Saves a clean, HUD-free signed PNG straight to your downloads folder with a quiet corner confirmation.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/feature_field_ledger.jpg" alt="Live Field Ledger showing Places Walked with 7 of 8 places unlocked and stamped with individual terracotta sigils and ochre thumbprints." width="100%" /><br />
      <sub><strong>The Field Ledger (<code>L</code> or <code>Tab</code>):</strong> Tracks walked places and witnessed living notes, stamping an ochre thumbprint next to each arrival.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/feature_rest_gaze.jpg" alt="Live Rest and Gaze pose showing Ishia and Kai standing calmly facing away across the bridge while the King holds out a basket of bread." width="100%" /><br />
      <sub><strong>Rest &amp; Gaze (<code>R</code>):</strong> Both siblings turn away to watch the valley, letting the camera breathe and the ambient life play out undisturbed.</sub>
    </td>
  </tr>
</table>

---

## 4. Interface, Pause Sepia, Custom Controls & Parkour Loader

<table>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/living/feature_pause_sepia.jpg" alt="Live Pause menu washing the Old Quarter in warm parchment sepia with Resume, Field Ledger, Frame a Postcard, Keep a Postcard, Options, and Main Menu." width="100%" /><br />
      <sub><strong>Pause Sepia Wash (<code>Esc</code>):</strong> Freezes world time, wind, sparks, and colossi cleanly behind quiet manuscript typography.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/live_acrobat_loader.gif" alt="Shipped Shadow Ishia 7-trick parkour loader performing a speed vault, front flip, and twist flip on the warm ochre waiting screen." width="100%" /><br />
      <sub><strong>7-Trick Shadow Ishia Loader:</strong> Speed vault, slide, kong vault, front flip, underbar swing, dive roll, and twist flip driven purely by the browser GPU compositor so loading stays fluid under WebAssembly compilation.</sub>
    </td>
  </tr>
  <tr>
    <td width="50%" align="center" valign="top">
      <img src="../media/ui_controls_web.jpg" alt="Web Title Options Controls ledger demonstrating an atomic conflict swap between Jump and Stitch ahead." width="100%" /><br />
      <sub><strong>Web Title Controls Ledger:</strong> Rebind all 13 actions before launching Unity; occupied keys swap atomically and OS-reserved keys are protected.</sub>
    </td>
    <td width="50%" align="center" valign="top">
      <img src="../media/ui_controls_ingame.jpg" alt="In-game Unity Pause Options Controls ledger over the sepia-frozen Old Quarter." width="100%" /><br />
      <sub><strong>In-Game Pause Controls Ledger:</strong> Identical parchment layout inside Unity WebGL with live two-way sync back to <code>localStorage</code> and in-world glyph cues.</sub>
    </td>
  </tr>
</table>

---

<p align="center">
  <a href="cinematics.md">&larr; Exhibit V: The Cinematic Archive</a> &nbsp;&middot;&nbsp;
  <a href="engineering.md">Next Exhibit: VII. Engineering &rarr;</a>
</p>
