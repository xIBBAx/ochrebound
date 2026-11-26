# Ishia & Kai — acting overhaul ledger (26 Nov 2026)

Owner brief (26 Nov): never run; a cool, weighty, natural walk with an eased start and a settled stop; no hand held up;
relaxed asymmetric stances; varied idles and sibling chemistry; looking around at the world; in-character reactions
when the King, the Queen or Orom-Bael laughs; surface-matched footstep effects; the scarf literally smooth at rest.
Everything honours `docs/lore/OCHREBOUND_Master_Narrative.txt` (Kai 17, rooftop courier, hiding Nadia's brass Checksum
Pin in his coat pocket, reads aqueduct piers "the way others read faces"; Ishia 15, apprentice ledger-binder, ochre-
stained satchel of street-books and charcoal rubbings, "the mountain's already heckling us").

## 1. Audit of what was there

- The children are Blender maquette rigs posed from key specs (`tools/anim/ishia_moves.py`, `kai_moves.py`), rendered
  orthographically (`tools/blender/render_frames.py`), painted (`tools/art/paint.py`) and packed (`tools/art/pack_unity.py`).
  Travelling clips are picked by distance with an analytic ground-locked foot (`tools/anim/locomotion.py`): the
  contact-foot speed lock the brief asks for already existed and is kept.
- The "hand always up": Ishia's idle hooked her right hand on the strap with a 118 deg elbow; Kai's idle held his right
  hand out at the chest, palm up (72 deg elbow). Both were the only idles; every stop, landing and wall clip ended there.
- The walk: 1.25 m/s at 0.64 s cycles (187 steps a minute, 0.40 m steps) with elbows held at 24-34 deg: a scamper.
- The scarf jitter: the scarf is painted into every drawing (the Hero Frame has no simulated tails). paint.py re-seeded
  the ink boil and dry brush per drawing, and the path tracer's grain flipped pixels across the hard tone bands. Measured
  on Ishia's idle: 15.5 levels mean change between drawings on the scarf against 4.5 on the tunic (Kai 9.7 vs 4.1).

## 2. Research

- Real motion: Bandai Namco Research Motion Dataset (github.com/BandaiNamcoResearchInc/Bandai-Namco-Research-Motiondataset,
  BVH: walk styles normal / proud / masculinity / chimpira / happy, gestures guide / respond), measured by
  `tools/anim/mocap/bvh_study.py` (numpy FK, contacts from foot height + speed). Normal and "masculinity" walks, 80 cm legs:
  upper arm swing +-23 deg about hanging straight, lagging the opposite thigh ~0.05 cycle; elbow 0-45 deg (mean 13-24),
  most on the forward swing; wrists at hip height; shoulder line counter-rotates ~+-10 deg against a pelvis yawing
  +-7-10 deg; pelvis bob ~4 cm; head and trunk upright; cycles 1.0-1.07 s, Froude 0.19-0.24.
- Pinterest (Chrome, saved in `ArtDirection/refs/characters/`): contact/down/passing/up key sheets; a hand-in-pocket
  stroll (Kai's walk); arm overlap (forearm and wrist trail the swing); a gesture sheet (shrug, point, think); pairs
  talking and walking (spacing, turning to each other); Planet of Lana's calm cast stances and pairs in the landscape.
- GitHub pipelines evaluated: ManasMakde/SpriteSheetMaker and alexferl/3d-to-2d (3D clips to orthographic sprites: the
  pipeline we already have, which goes further with painted frames and foot locking); 0x0funky/agent-sprite-forge (image
  to video to sprites with a colour lock and measured loop picks); UXCentury/open-bone (Spine/Rive-style 2D rigging,
  cloned at /mnt/d/ochrebound-tools/ext/open-bone); Unity 2D Animation + 2D IK.

## 3. Architecture chosen

Keep one source of truth for both children: the maquette rigs, posed by key specs whose numbers come from real capture,
rendered and painted by the same rules as every other drawing. Reasons:
- Colour and form are locked by construction (same model, lights, paint and dye classes in every drawing), so the OKLab
  colour lock a generated clip would need is unnecessary, and no generator tell can creep in.
- Feet stay planted exactly: every travelling drawing moves its planted foot back at ground speed (walk, first step,
  stopping step), and the game picks drawings by distance travelled.
- Rejected: cutting the painted drawings into a bone rig (open-bone, Unity 2D Animation) — the paint and ink cross part
  boundaries, the dye class pages are per drawing, and a head layer would draw seams at the scarf; Flow/Grok video for
  the kids — new identity drift and boiling per clip against 30 hand-held drawings of ours.
- Head turns without a bone rig: the walk is drawn in gaze banks (ahead, up, look into the scene, and half-turned
  in-betweens), and the game turns the head through the in-between, as a hand-drawn head turn has one.

## 4. What was built

- `tools/anim/acting.py` (+ the v3 sections at the end of `ishia_moves.py` / `kai_moves.py`):
  - the stroll: 1.3 m/s (Froude ~0.31 on Ishia's 0.55 m legs: the dynamics of a ~1.55 m/s adult stroll; faster forces a
    scamper or lunging strides), Ishia 0.80 s cycles (150 steps/min), Kai 0.86 s (140/min), arms from the capture
    numbers; Kai's near hand rides in his coat pocket (the forearm disappears into the coat at the hip);
  - gaze banks walk / walk_up(_h) / walk_look(_h); walk_start (distance-indexed first step, leaning in, ends exactly on
    the walk's left heel strike); walk_stop_r / walk_stop_l (distance-indexed stopping step from either heel strike to
    the standing feet); settle; turn (through the camera; the game flips at the middle);
  - new idles: Ishia's weight on her near leg, hand resting low on the satchel; Kai squared, hand in the pocket;
  - solos: Ishia i_hip, i_sky, i_satchel, i_hair; Kai k_pin, k_scan, k_roll, k_nudge;
  - sibling beats: p_talk + p_listen, p_tap + p_tapped, p_point + p_follow (both ways), p_go + p_nod;
  - reactions: r_royal (Ishia folds her arms and shakes her head; Kai squares up, hand out of the pocket, leans in half a
    step, eyes on the aqueduct), r_titan (Ishia studies the ridge, intrigued; Kai looks up, his hand closes on the pin);
  - the kept clips (land, crouch set, wall set, jump) re-end on the new stances; run, run_stop, skid, jump_run are gone.
- `tools/blender/pose_sheet.py`: Workbench contact sheets of any clip at any time, posed exactly as the renderer poses.
- `tools/art/paint.py`: `ink.coherent` (style.json) — line boil and dry brush read from surface-anchored noise (Benard
  et al., "Coherent Noise for Non-Photorealistic Rendering"), and the light pass smoothed within each painted part.
  Idle scarf boil after motion compensation (optical flow): 6.4-7.9 -> 3.4-3.9 levels; skin 8.2 -> 4.9.
- `tools/art/pack_unity.py`: drawings packed at 0.75 (192 px/m; the view is 8.4 m tall, so still supersampled at 1440p).
- Runtime: MovementTuning (stroll only, eased accel, TurnTime, BrakeMin/Max), MovementModel (turn hold, "arrive" braking
  to a requested distance), PlatformerController (BrakeTo, HoldMove, RawInput), CharacterAnimationDriver (rewritten),
  Companion (lets go early enough that his own stopping step lands at his place), SiblingDirector, CharacterAwareness,
  GiantDirector.LaughBegan/LaughEnded, FootstepSurfaceFX + GroundFX (stone dust, grass blades and pollen, mortar flecks).

## 5. Unfrozen on the existing models (owner, 26 Nov ~05:40)

The 04:35 freeze was lifted (the new 3D models are paywalled): everything above was re-applied from the archive and
tightened to the owner's tear-free envelope.

- Face lock + weight hygiene: `tools/blender/face_lock.py` on both rigs. Every vertex the head bone already dominated
  (>= 0.5) is 100 % head (Ishia 8,769, Kai 3,301), so the face turns and tilts as one piece; the neck band keeps a
  spine-chain blend, arm weights there go only when they were a bleed (< 30 %); brass/lens interiors rigid on their
  bone where it held >= 80 % (borders stay soft); Limit Total 4 -> Normalize -> Clean 0.001 -> Normalize (max 4 groups,
  sums 1.0). Reports: art/build/<id>/qa/face_lock_report.json.
- Walk only at 1.5 m/s (owner: ~1.5-1.85): Froude 0.42 / 0.36, cycles 0.76 s / 0.82 s, strides 1.14 / 1.23 m. Planted
  boot slide measured on the painted drawings: <= 0.04 cm on the loop, <= 0.24 cm on the stopping step.
- No running, no ducking: run/crouch clips gone from the moves and the pack; MoveInput.Crouch, MovementModel.Crouching,
  the Crouch action, the touch "Tuck" button and the crouch tests are removed (FoleyPlayer is audio: untouched).
- A human jump: JumpHeight 1.0 m (TimeToApex 0.36). The tuck and the landing were drawn for 2.35 m and tore the
  garment at 640 px (Ishia's tunic at the hip, Kai's coat over the knees): their poses now go 40 % / 50 % back to the
  stance (squash eased to 1). GroundShadow full-height 1.05 m. Fall drawings indexed by the tuning's own landing speed.
- Turning in the air: a 0.12 s paper turn (the drawing narrows to 30 % and opens the other way) instead of a pop.
- Looking behind: `i_back` / `k_back` (~100 deg over hips, spine, chest, neck, head; no joint past 34 deg) join the
  director's solos; `i_hair` is dropped (its hand-to-hair lift is past the tear-free envelope).
- Footstep motes: fx_fleck / fx_blade painted by `tools/art/fx_motes.py` (seeded).

## 6. Kai walks with her (session 179baf87, 26 Nov ~08:00)
- With one walking speed for both (no run), Kai could never win back a late start: he set off only once he was 0.45 m
  from his place (she was 1.6 m clear) and trailed at 2.46 m all the way down the street (kai_test). Now he follows a
  beat (0.2 s, counted in physics steps) after her stick, and he has his own top pace, 1.75 m/s (inside the owner's
  1.5-1.85 walk), on a copy of the shared tuning, used only when he is behind his place: he walks 1.14 m behind her
  (his set 1.15 m) and wins back the stair in a few strides, then settles to her 1.5 m/s.
- A stair riser is a wall to the contact probe: Companion's "no walking on the spot against a street-end wall" zeroed
  his stick at the foot of the first stair (he stalled there for the rest of the run once he arrived slowly); it now
  applies only where PlatformerController.CanStepUp says the wall is no step.
- Ishia's ease-off before him takes her own braking distance (v^2 / 2a) off first (she settled 3 cm inside 0.85 m).
- kai_test (edit-mode physics over the whole street and back, pushes and quick reversals): min 0.850 m, 0 steps under.

## 7. Kai's drawings cleaned (session 179baf87, 26 Nov ~09:55; AGY T6 findings verified at 1:1)
- tools/art/kid_cleanup.py kai (2D, before pack_unity; backups of the frames in the session scratchpad):
  detached ink curls beside the waist in the front-facing turn drawings removed (654 px); see-through slits in the hair
  crown by the goggles on upward looks (k_pin, k_scan, k_back, r_royal, r_titan) filled from the hair with their soft
  rim (64,474 px over the clip set); thin cream runs (<= 5 px, >= 4 rows) with coat on both sides, the thigh through
  the coat panel at the stride's extremes (walk, walk_start/stop, walk_up/look, land), take the coat (43,449 px).
  Re-packed (layout unchanged). Left: Kai's front-on hands read as small curls for ~0.1 s mid-turn; k_nudge's toe dips
  ~4 cm (the gesture toes a loose cobble). Ishia not touched (AGY: clean but for minor notes).
