"""Repaint patches for the street's painted planes (owner, 24 Nov 2026: "when walking ahead the background is getting
torn; that burn or blur effect must be resolved; it must look like a platform game").

A patch is a box on one plane's canvas (painted size, ArtDirection/work/pad4/<plane>.png after pad4.undo) plus a hole
inside it: paint the walk uncovers that no painting ever showed (a transparent sliver between two houses, a soft
LaMa fringe, a hazy wash). The hole is repainted in the owner's ChatGPT thread from an input image (the crop over a
plain key colour, the hole flat grey), registered back onto the crop by SIFT, tone-matched on a ring of known paint
round the hole, keyed (built stone, plaster, roof, wood, foliage = solid; open air = clear) and laid in by
living_extras.patches(). Everything outside the hole stays exactly as it was, so the paintings' own views are unchanged.

    ~/.venvs/ochrebound/bin/python -I tools/art/plane_patch.py make NAME          # -> ArtDirection/fill/patch_NAME_input.png
    ~/.venvs/ochrebound/bin/python -I tools/art/plane_patch.py place NAME PAINTING.png
    ~/.venvs/ochrebound/bin/python -I tools/art/plane_patch.py show NAME          # check sheet

Specs (box, plane, how the hole is found) live in PATCHES below; ArtDirection/fill/PATCHES.md logs every request.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
FILL = ROOT / "ArtDirection/fill"
WORK = ROOT / "ArtDirection/work/pad4"
KEY = np.array([0.80, 0.86, 0.93], np.float32)          # the input's stand-in for open sky (as in l3_junction)
GREY = np.array([0.5, 0.5, 0.5], np.float32)

# name: plane file (relative to work/pad4), box (x0, y0, x1, y1 canvas px, 4:3 so ChatGPT keeps the framing), rule
PATCHES = {
    # Panel 1's mid-town block left of the white house: the depth split left a see-through sliver between the
    # ChatGPT-painted houses and the white house (the far city showed through it as a pale ghost column on the walk),
    # soft fringes inside the walls and the plant floating free in front of them
    # Panel 1's mid-town under the bridge deck, seen through the bridge's arches: a white wall that faded into a soft
    # haze, with two torn pieces of the painting where the arches open (the walk slid the haze and the torn edges past
    # the arches). Repainted solid as the lower town; the painting's own pieces (what its view shows) stay exact.
    # the sky plane's clouds where the split bit holes into them (hidden in the painting by the house and the tree, open
    # on the walk: torn white scraps at the top of the screen): only the bites inside each cloud's outline are repainted
    "l0_clouds": {"plane": "L0.png", "box": [960, 150, 1760, 750], "rule": "cloudbite"},
    "l3_under_a": {"plane": "L3.png", "box": [1050, 1224, 2050, 1974], "rule": "under", "top": 1640},
    "l3_under_b": {"plane": "L3.png", "box": [1950, 1224, 2950, 1974], "rule": "under", "top": 1640},
    # left of the white house: walls the walk shows that the split left soft and faded (a pale column, a ghost of an
    # arched window): the checker's wash map there, repainted solid
    "l3_left_wash": {"plane": "L3.png", "box": [520, 1052, 1320, 1652], "rule": "wash", "ground": 1652},
    # the far planes' unseen paint (tools/art/far_twins.py, 24 Nov): ChatGPT twins of the panorama strip laid where the
    # split left a Gaussian-blurred sky and valley (the torn sky over cams 10-13, the hills' lost mountains, Panel 2's
    # empty haze block behind the aqueduct's east end). Fills are made by far_twins.py; apply_all lays them like the rest
    "l0_sky_twin": {"plane": "L0.png", "box": [0, 200, 3948, 1250], "rule": "twin"},
    "l1_land_twin_a": {"plane": "L1.png", "box": [0, 200, 1400, 1250], "rule": "twin"},
    "l1_land_twin_d": {"plane": "Panel2/L1.png", "box": [572, 200, 1972, 1250], "rule": "twin"},
    # the grassy rock slope right of the white house (seen from the street's far left, cam ~5): its base melted into
    # a transparent blur; repainted solid from its top down to the street (owner, 24 Nov: no half-vanished bottoms)
    "l3_slope": {"plane": "L3.png", "box": [2560, 1200, 3160, 1650], "rule": "mass", "ground": 1650,
                 "limit": [2622, 1200, 3160, 1650], "close": 9},
    # a pale wall of the far city between two towers (cam ~12) smeared into vertical streaks by the split's fill
    "l2_wall": {"plane": "L2.png", "box": [1388, 868, 1708, 1108], "rule": "rect", "rects": [[1500, 950, 1600, 1060]]},
    # Panel 3's wall between the scribe's booth and the potted olive (26 Nov 2026 audit): the depth split left a slot
    # open there, and the far city showed through it as a soft cyan band from cam ~27 to 33
    "p3_slot": {"plane": "Panel3/L4.png", "box": [675, 1000, 1315, 1480], "rule": "slot", "rects": [[950, 1075, 1040, 1400]]},
    # 25 Nov 2026 (owner: zero half-baked items, every square inch finished): the far city's aqueduct where the King
    # stands - brown rock scraps, grey streaks, ghost wisps and a see-through half pillar baked into the arch openings -
    # and the far city's towers left of it, crossed by an orange roof edge and a chimney stub left over from the
    # mid-town house. ChatGPT cleaned each crop whole (fill/cleanup/*_chatgpt.png); "cleanup" lays the registered,
    # tone-matched repaint over the whole box, feathered into the plane at the box edge
    "l2_arches": {"plane": "L2.png", "box": [2900, 600, 3700, 1200], "rule": "cleanup", "solid": True, "src": "cleanup/l2_arches_chatgpt.png"},
    "l2_tower": {"plane": "L2.png", "box": [1100, 400, 1900, 1000], "rule": "cleanup", "src": "cleanup/l2_tower_chatgpt.png"},
    # the mid-town house's chimney (25 Nov): an orange roof-edge plank cut diagonally across the chimney with no roof
    # under it, and a broken block stuck to its side (the split's leftovers); ChatGPT cleaned the crop whole
    # the sky twin's seam (25 Nov): where two ChatGPT sky chunks meet (canvas col ~1190) a cloud was cut by a straight
    # vertical edge, holed with sky-blue dots, a grey smudge under it and pale haze patches to its right; ChatGPT
    # (GPT-6.2, High) repainted the crop as one continuous sky; same framing (a sky has nothing to register on)
    "l0_sky_seam": {"plane": "L0.png", "box": [1000, 200, 2200, 1100], "rule": "cleanup", "solid": True, "noreg": True,
                    "lowfreq": True, "feather": 120, "open_top": True,
                    "src": "cleanup/l0_sky_seam_chatgpt.png"},
    # the far range above the old quarter (25 Nov, session ad20f0ac): at cams 8-16 the top of the view showed a washed,
    # blocky patch on the mountain flank with ghosts of the far city in it (a white sliver, a pole with a yellow tip,
    # a brown tick) left by the land/city split. ChatGPT cleaned the crop whole; the sky above the ridge stays open
    "l1_range_wash": {"plane": "L1.png", "box": [1000, 200, 1640, 680], "rule": "cleanup", "no_open": True, "src": "cleanup/l1_range_wash_chatgpt.png"},
    "l3_chimney": {"plane": "L3.png", "box": [1100, 450, 1700, 900], "rule": "cleanup", "src": "cleanup/l3_chimney_chatgpt.png"},
    # the Door's join (24 Nov, session dd6e3c17): Panel 2's street plane began on a second copy of the boulder and
    # its coping, so the walk showed a doubled boulder at world x 14.4 m. ChatGPT repainted the join from the two panels'
    # composite (fill/session_dd6e, global canvas box 3230-4030 x 1374-1974); laid into Panel 2 (global x - 3488)
    "l4_door_join": {"plane": "Panel2/L4.png", "box": [0, 1374, 542, 1974], "rule": "given", "global_x0": 3230, "panel_x0": 3488,
                     "input": "session_dd6e/door_join_input.png", "hole": "session_dd6e/door_join_hole.npy",
                     "src": "session_dd6e/door_join_chatgpt.png", "melt": 8},
    # under that join (25 Nov): the bridge face's two arches were a soft brown smear with a see-through grey band and
    # the old arch's ring half gone. ChatGPT (GPT-6.2, thinking High) repainted the whole run (global x 2860-3545, from
    # the coping down) as ONE clean voussoir arch springing from the surviving left base, solid coursed masonry round it,
    # from the composite with the join already in (fill/session_dd6e/door_arch2_*); laid into both panels, the painted
    # opening cleared to open air (the far city shows through it, as through every other opened arch of the bridge)
    "l4_door_arch2_p1": {"plane": "L4.png", "box": [2760, 1224, 3488, 1974], "rule": "given", "global_x0": 2760, "panel_x0": 0,
                         "input": "session_dd6e/door_arch2_input.png", "hole": "session_dd6e/door_arch2_hole.npy",
                         "src": "session_dd6e/door_arch2_chatgpt.png", "melt": 6, "key": True},
    "l4_door_arch2_p2": {"plane": "Panel2/L4.png", "box": [0, 1224, 272, 1974], "rule": "given", "global_x0": 2760, "panel_x0": 3488,
                         "input": "session_dd6e/door_arch2_input.png", "hole": "session_dd6e/door_arch2_hole.npy",
                         "src": "session_dd6e/door_arch2_chatgpt.png", "melt": 6, "key": True},
    # Panel 1's mid-town ends (25 Nov, session ad20f0ac): its right end was the painting's frame edge, a rock outcrop and
    # a fig sapling cut by a straight vertical line (CameraFade dissolved the whole block past cam 18-24 to hide it,
    # so houses vanished inside the bridge's arches as you walked). ChatGPT (GPT-6.2, thinking High) finished it: the
    # slope runs on into one last small house whose quoined corner, eave and plinth close the town; the air beyond it
    # painted flat magenta and opened. Faint specks right of the box are cleared. The CameraFade is gone.
    "l3_corner": {"plane": "L3.png", "box": [2400, 700, 3360, 1980], "rule": "given", "global_x0": 2400, "panel_x0": 0,
                  "input": "session_ad20/l3_corner_input.png", "hole": "session_ad20/l3_corner_hole.npy",
                  "src": "session_ad20/l3_corner_chatgpt.png", "melt": 14, "key": True, "open_rgb": [1.0, 0.0, 1.0], "seam_band": [280, 470],
                  "clear_right": True},
    "l3_block": {"plane": "L3.png", "box": [520, 640, 1880, 1660], "rule": "mass", "ground": 1652,
                 "limit": [1290, 1150, 1540, 1652], "extra": [[1170, 1222, 1305, 1312]]},
    # 25 Nov 2026 (session c3b635b6, the live audit's D-02/D-07/D-08/D-09): magenta-keyed ChatGPT repaints made and placed
    # by tools/art/mag_patch.py (fill + hole + opening, like the others); laid after l3_corner, whose clear_right they
    # paint over under the bridge
    "p3_east": {"plane": "Panel3/L4.png", "box": [2950, 300, 3913, 1440], "rule": "magfill"},
    "l3_under_c": {"plane": "L3.png", "box": [2900, 1250, 3948, 2036], "rule": "magfill"},
    "l2_cone": {"plane": "L2.png", "box": [2740, 1000, 3260, 1390], "rule": "magfill"},
    "l3_terrace": {"plane": "L3.png", "box": [1380, 1250, 2100, 1790], "rule": "magfill"},
    "p3_wellwall": {"plane": "Panel3/L4.png", "box": [1560, 960, 2120, 1380], "rule": "magfill"},
    # 27 Nov 2026: pigeon c's niche on Panel 3, its painted-out bird's smear repainted (mag_patch.py p3_niche)
    "p3_niche": {"plane": "Panel3/L4.png", "box": [963, 785, 1323, 1055], "rule": "magfill"},
    # 27 Nov 2026: the wall above pigeon d's parapet, its painted-out bird's smear repainted (mag_patch.py p3_pigeon_d)
    "p3_pigeon_d": {"plane": "Panel3/L4.png", "box": [2440, 590, 2760, 830], "rule": "magfill"},
}


def load_plane(name):
    return np.asarray(Image.open(WORK / name).convert("RGBA")).astype(np.float32) / 255


def hole_mass(a, ground):
    """Below each column's roofline (its first solid pixel) down to the ground line, everything a house is made of:
    any pixel there that is not fully solid is a hole (a sliver the far planes would show through)."""
    solid = a > 0.97
    h, w = a.shape
    first = np.where(solid.any(0), solid.argmax(0), h)
    rows = np.arange(h)[:, None]
    mass = (rows >= first[None, :] + 6) & (rows < ground)
    # a column whose roofline is a lone speck (a pole, a leaf) does not make a house
    colsolid = solid[:ground].sum(0)
    mass &= (colsolid > 40)[None, :]
    hole = mass & (a < 0.97)
    hole = cv2.morphologyEx(hole.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)
    n, lab, st, _ = cv2.connectedComponentsWithStats(hole.astype(np.uint8), 8)
    hole = np.isin(lab, [i for i in range(1, n) if st[i, 4] >= 120])
    return cv2.dilate(hole.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool) & (rows < ground)


def make(name):
    sp = PATCHES[name]
    x0, y0, x1, y1 = sp["box"]
    full = (load_plane(sp["plane"]) * 255 + 0.5).astype(np.uint8)
    others = {k: v for k, v in PATCHES.items() if k != name}
    apply_all({sp["plane"]: full}, others)                     # patches already placed show in this one's input
    P = full[y0:y1, x0:x1].astype(np.float32) / 255
    a = P[..., 3]
    if sp["rule"] == "sky":
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        import far_backdrop as fb
        _, seen, _, L1o, L2o = fb.hero_far()
        vis = seen & (fb.NEAR_VIS * (1 - L1o[..., 3]) * (1 - L2o[..., 3]) > 0.004)
        v = cv2.dilate(vis.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)[y0:y1, x0:x1]
        hole = ~v
        hole[:max(0, 200 - y0)] = True                       # the canvas margin above the plate is never seen; sky too
    elif sp["rule"] == "cloudbite":
        c = P[..., :3]
        Lc = c @ np.float32([0.299, 0.587, 0.114]); sat = (c.max(2) - c.min(2)) / np.maximum(c.max(2), 1e-4)
        cloud = ((Lc > 0.82) & (sat < 0.2)).astype(np.uint8)
        cloud = cv2.morphologyEx(cloud, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        env = cv2.morphologyEx(cloud, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (41, 41)))
        hole = cv2.dilate((env > 0) & (cloud == 0), np.ones((5, 5), np.uint8)).astype(bool) & (env > 0)
        n_, lb_, st_, _ = cv2.connectedComponentsWithStats(hole.astype(np.uint8), 8)
        hole = np.isin(lb_, [i for i in range(1, n_) if st_[i, 4] >= 30])
    elif sp["rule"] == "under":
        # everything below the deck line that the paintings' own views do not show (tools/qa/reveal_map.py), or that is
        # not solid: a 4 px grid map, upsampled
        o = np.load(ROOT / "captures/qa/reveal_v4/orig_L3.npy")
        O = cv2.resize(o, (o.shape[1] * 4, o.shape[0] * 4), interpolation=cv2.INTER_NEAREST)[y0:y1, x0:x1] >= 0.04
        rows = np.arange(y1 - y0)[:, None] + y0
        hole = (rows >= sp["top"]) & np.ones_like(O)          # the whole band: the painting's torn pieces go too
        hole = cv2.morphologyEx(hole.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)).astype(bool) & (rows >= sp["top"])
    elif sp["rule"] == "wash":
        w = np.load(ROOT / "captures/qa/reveal_v4/wash_L3.npy")
        sn = np.load(ROOT / "captures/qa/reveal_v4/seen_L3.npy") > 0.04
        on = np.load(ROOT / "captures/qa/reveal_v4/orig_L3.npy") >= 0.04
        up = lambda m: cv2.resize(m.astype(np.uint8), (m.shape[1] * 4, m.shape[0] * 4), interpolation=cv2.INTER_NEAREST)[y0:y1, x0:x1] > 0
        W, S, O = up(w), up(sn), up(on)
        rows = np.arange(y1 - y0)[:, None] + y0
        hole = cv2.dilate(W.astype(np.uint8), np.ones((15, 15), np.uint8)).astype(bool) & S & ~O & (rows < sp["ground"])
        hole &= a > 0.3                                       # walls, not the open sky round them
        hole = cv2.morphologyEx(hole.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)).astype(bool)
    elif sp["rule"] == "mass":
        hole = hole_mass(a, sp["ground"] - y0)
        if "limit" in sp:                             # only where the houses are solid for certain (no sky behind posts)
            lx0, ly0, lx1, ly1 = sp["limit"]
            lim = np.zeros_like(hole); lim[ly0 - y0:ly1 - y0, lx0 - x0:lx1 - x0] = True
            hole &= lim
        for ex0, ey0, ex1, ey1 in sp.get("extra", []):  # soft old fills with a seam: repainted as well
            hole[ey0 - y0:ey1 - y0, ex0 - x0:ex1 - x0] = True
        if sp.get("close"):                            # a sliver of old paint between two parts of the hole goes too
            hole = cv2.morphologyEx(hole.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((1, sp["close"]), np.uint8)).astype(bool)
    elif sp["rule"] == "cleanup":                    # the whole crop goes to ChatGPT as it is; nothing is greyed out
        hole = np.zeros_like(a, bool)
    elif sp["rule"] == "slot":                       # a see-through slot in a wall (the depth split left it open):
        hole = np.zeros_like(a, bool)                # repainted as the wall, its soft edges with it
        for rx0, ry0, rx1, ry1 in sp["rects"]:
            hole[ry0 - y0:ry1 - y0, rx0 - x0:rx1 - x0] = True
        hole &= cv2.dilate((a < 0.97).astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
    elif sp["rule"] == "rect":                       # an explicit smear on a solid surface: repainted solid
        hole = np.zeros_like(a, bool)
        for rx0, ry0, rx1, ry1 in sp["rects"]:
            hole[ry0 - y0:ry1 - y0, rx0 - x0:rx1 - x0] = True
        hole &= a > 0.5
    else:
        raise SystemExit(f"unknown rule {sp['rule']}")
    # where an already placed patch has painted, this one continues from it (its strip shows in the input, not grey)
    for k, v in others.items():
        if v["plane"] != sp["plane"] or not (FILL / f"patch_{k}_fill.png").exists():
            continue
        ox0, oy0, ox1, oy1 = v["box"]
        ix0, iy0, ix1, iy1 = max(x0, ox0), max(y0, oy0), min(x1, ox1), min(y1, oy1)
        if ix1 > ix0 and iy1 > iy0:
            oh = np.load(FILL / f"patch_{k}_hole.npy")
            hole[iy0 - y0:iy1 - y0, ix0 - x0:ix1 - x0] &= ~oh[iy0 - oy0:iy1 - oy0, ix0 - ox0:ix1 - ox0]
    rgb = P[..., :3] * a[..., None] + KEY * (1 - a[..., None])
    rgb[hole] = GREY
    Image.fromarray((np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8)).save(FILL / f"patch_{name}_input.png")
    np.save(FILL / f"patch_{name}_hole.npy", hole)
    print(f"{name}: input {x1 - x0}x{y1 - y0}, hole {int(hole.sum())} px -> {FILL / f'patch_{name}_input.png'}")


def register(p0, inp, hole):
    H, W = inp.shape[:2]
    if p0.shape[:2] == (H, W):
        return p0.astype(np.float32) / 255, "same framing"
    big = cv2.resize(p0, (int(round(p0.shape[1] * H / p0.shape[0])), H), interpolation=cv2.INTER_LANCZOS4)
    keep = (~cv2.dilate(hole.astype(np.uint8), np.ones((25, 25), np.uint8)).astype(bool)) & \
           (np.abs(inp.astype(np.float32) / 255 - KEY).sum(2) > 0.08)
    sift = cv2.SIFT_create(8000)
    k1, d1 = sift.detectAndCompute(cv2.cvtColor(big, cv2.COLOR_RGB2GRAY), None)
    k0, d0 = sift.detectAndCompute(cv2.cvtColor(inp, cv2.COLOR_RGB2GRAY), keep.astype(np.uint8) * 255)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.72 * n.distance]
    M, inl = cv2.estimateAffinePartial2D(np.float32([k1[m.queryIdx].pt for m in good]),
                                         np.float32([k0[m.trainIdx].pt for m in good]),
                                         method=cv2.RANSAC, ransacReprojThreshold=2.5)
    reg = cv2.warpAffine(big, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT).astype(np.float32) / 255
    err = np.abs(reg - inp.astype(np.float32) / 255).mean(2)[keep].mean() * 255
    return reg, f"{int(inl.sum())}/{len(good)} inliers, scale {np.hypot(M[0, 0], M[0, 1]):.4f}, mean error {err:.1f}/255"


def place_cleanup(name, painting, feather=40):
    """A whole-crop clean-up: ChatGPT's repaint registered onto the crop (SIFT), its tone fitted to the crop's own
    paint per channel (least squares, twice, dropping the junk it removed as outliers), laid over the whole box and
    feathered into the plane over `feather` px at the box edge, so the clean paint meets the old exactly."""
    sp = PATCHES[name]
    inp = np.asarray(Image.open(FILL / f"patch_{name}_input.png").convert("RGB"))
    hole = np.zeros(inp.shape[:2], bool)
    if sp.get("noreg"):
        reg = cv2.resize(np.asarray(Image.open(painting).convert("RGB")), (inp.shape[1], inp.shape[0]),
                         interpolation=cv2.INTER_LANCZOS4).astype(np.float32) / 255
        how = "same framing, resized"
    else:
        reg, how = register(np.asarray(Image.open(painting).convert("RGB")), inp, hole)
    src = inp.astype(np.float32) / 255
    known = np.abs(src - KEY).sum(2) > 0.08
    # what the repaint shows as the flat key background (where it took junk away against open air): open air, the
    # plane's old paint there is cleared (else the tone-fitted key colour would stay as a pale smudge)
    bgk = (np.abs(reg - KEY).sum(2) < 0.10).astype(np.uint8)
    L = reg.mean(2); m = cv2.blur(L, (7, 7)); sd = np.sqrt(np.maximum(cv2.blur(L * L, (7, 7)) - m * m, 0))
    bgk = cv2.morphologyEx(bgk & (sd < 0.02), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    bgk = cv2.dilate(bgk, np.ones((5, 5), np.uint8)).astype(bool)   # soft junk edges too (near-key, so not "known")
    if sp.get("lowfreq"):
        # a sky: its light is a slow gradient; match it locally, not globally. The robust background (median over
        # ~120 px, so clouds, ghosts and specks drop out) of the old sky minus that of the repaint is added to the
        # repaint: the gradient continues the plane's own exactly, the repaint's clean clouds and grain stay
        def bgnd(img):
            sm = cv2.resize(img, (max(1, img.shape[1] // 8), max(1, img.shape[0] // 8)), interpolation=cv2.INTER_AREA)
            sm = np.dstack([cv2.medianBlur((sm[..., c] * 255).astype(np.uint8), 15) for c in range(3)]).astype(np.float32) / 255
            return cv2.GaussianBlur(cv2.resize(sm, (img.shape[1], img.shape[0]), interpolation=cv2.INTER_LINEAR), (0, 0), 24)
        reg = reg + (bgnd(src) - bgnd(reg))
    else:
        for c in range(3):
            x, y = reg[..., c][known], src[..., c][known]
            ok = np.ones_like(x, bool)
            for _ in range(3):
                k, b = np.polyfit(x[ok], y[ok], 1)
                r = np.abs(x * k + b - y); ok = r < max(2.0 * r[ok].std(), 0.02)
            reg[..., c] = reg[..., c] * k + b
    reg = np.clip(reg, 0, 1)
    feather = sp.get("feather", feather)
    h, w = hole.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    if sp.get("open_top"):                       # the box starts at the plate's top: nothing above it to melt into
        d = np.minimum(np.minimum(xx, w - 1 - xx), h - 1 - yy)
    alpha = np.clip(d / feather, 0, 1); alpha = alpha * alpha * (3 - 2 * alpha)
    op = FILL / f"patch_{name}_open.npy"
    if not sp.get("solid"):                                  # open sky in the crop stays as the plane has it
        alpha = alpha * known                                # (solid: the crop is all built; see-through cracks are filled)
        feather = np.clip(d / feather, 0, 1); feather = feather * feather * (3 - 2 * feather)
        opening = feather * cv2.GaussianBlur(bgk.astype(np.float32), (0, 0), 0.8)
        if sp.get("no_open"):                                # the plane's own pale fill matches the key: never open it
            opening[:] = 0
        alpha = alpha * (1 - opening)
        np.save(op, opening.astype(np.float32))
    elif op.exists():
        op.unlink()
    np.save(FILL / f"patch_{name}_hole.npy", alpha > 0)
    Image.fromarray((np.dstack([reg, np.clip(alpha, 0, 1)]) * 255 + 0.5).astype(np.uint8)).save(FILL / f"patch_{name}_fill.png")
    (FILL / f"patch_{name}.json").write_text(json.dumps({"plane": sp["plane"], "box": sp["box"], "painting": str(painting),
                                                         "registration": how}, indent=1))
    show(name)
    print(f"{name}: {how}; cleaned {int((alpha > 0.99).sum())} px, feathered {int(((alpha > 0) & (alpha < 0.99)).sum())} px")


def place_given(name):
    """A repaint made from a hand-built input (its own box and hole, possibly across two panels): registered onto that
    input, tone-matched on a ring of known paint round the hole, solid inside the hole and melted into the plane over
    `melt` px at its edge, then cut to the plane's own canvas (box)."""
    sp = PATCHES[name]
    inp = np.asarray(Image.open(FILL / sp["input"]).convert("RGB"))
    hole = np.load(FILL / sp["hole"])
    reg, how = register(np.asarray(Image.open(FILL / sp["src"]).convert("RGB")), inp, hole)
    src = inp.astype(np.float32) / 255
    if sp.get("seam_band"):
        # the repaint takes over along the path of least difference through an overlap band (crop x from..to), not on
        # a straight line: dynamic programming over |repaint - painting| per row, the cut moving at most 1 px a row
        b0, b1 = sp["seam_band"]
        cost = np.abs(reg[:, b0:b1] - src[:, b0:b1]).mean(2)
        cost = cv2.GaussianBlur(cost, (0, 0), 2.0) + 1e-3
        H_, W_ = cost.shape
        acc = cost.copy(); back = np.zeros((H_, W_), np.int8)
        for y in range(1, H_):
            l = np.r_[np.inf, acc[y - 1, :-1]]; r = np.r_[acc[y - 1, 1:], np.inf]; c = acc[y - 1]
            st = np.stack([l, c, r]); k = st.argmin(0); acc[y] += st[k, np.arange(W_)]; back[y] = k - 1
        path = np.zeros(H_, int); path[-1] = int(acc[-1].argmin())
        for y in range(H_ - 1, 0, -1):
            path[y - 1] = np.clip(path[y] + back[y, path[y]], 0, W_ - 1)
        xx = np.arange(hole.shape[1])[None, :]
        hole = xx >= (b0 + path)[:, None]
        how += f"; seam through x {b0 + path.min()}-{b0 + path.max()} (mean |diff| on it {cost[np.arange(H_), path].mean() * 255:.1f}/255)"
    known = np.abs(src - KEY).sum(2) > 0.08
    ring = cv2.dilate(hole.astype(np.uint8), np.ones((61, 61), np.uint8)).astype(bool) & ~hole & known
    for c in range(3 if ring.sum() > 500 else 0):
        av, bv = reg[..., c][ring], src[..., c][ring]
        k = float(np.clip(bv.std() / max(av.std(), 1e-4), 0.8, 1.25))
        reg[..., c] = (reg[..., c] - av.mean()) * k + bv.mean()
    reg = np.clip(reg, 0, 1)
    alpha = np.clip(cv2.distanceTransform(hole.astype(np.uint8), cv2.DIST_L2, 5) / float(sp.get("melt", 8)), 0, 1) * hole
    if sp.get("key"):                                        # open air painted in the hole (an arch's opening) stays open
        lab = cv2.cvtColor((reg * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
        lk = cv2.cvtColor((KEY[None, None] * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
        sky = cv2.cvtColor((np.float32([[[0.72, 0.82, 0.95]]]) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
        dk = np.minimum(np.sqrt(((lab - lk) ** 2).sum(2)), np.sqrt(((lab - sky) ** 2).sum(2)))
        if sp.get("open_rgb"):                               # ChatGPT painted the open air in this flat key (magenta), and
            # ONLY that is air (pale plaster is close to the sky key: it must not be opened)
            lo = cv2.cvtColor((np.float32([[sp["open_rgb"]]]) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
            dk = np.sqrt(((lab - lo) ** 2).sum(2)) * 0.5      # its anti-aliased fringe counts as air too
        # open air is also whatever ChatGPT painted as flat sky (the ring tone-match may shift its colour away from
        # the reference): near-uniform (9 px local spread < 0.012) and clearly blue, in a sizeable connected field
        L = reg.mean(2); m = cv2.blur(L, (9, 9)); sd = np.sqrt(np.maximum(cv2.blur(L * L, (9, 9)) - m * m, 0))
        flat = ((sd < 0.012) & (reg[..., 2] - reg[..., 0] > 0.12)).astype(np.uint8)
        n_, lb_, st_, _ = cv2.connectedComponentsWithStats(flat, 8)
        flat = np.isin(lb_, [i for i in range(1, n_) if st_[i, 4] > 2000])
        flat = cv2.dilate(flat.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)   # no sky fringe on the ring
        if sp.get("open_rgb"):
            flat[:] = False
        built = cv2.morphologyEx(((dk > 14) & ~flat).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
        built = cv2.morphologyEx(built, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        bs = cv2.GaussianBlur(built.astype(np.float32), (0, 0), 0.8)
        opening = alpha * (1 - bs)                           # the plane's old paint there is cleared to open air
        alpha = alpha * bs
    else:
        opening = None
    if sp.get("open_rgb") and opening is not None:
        # no key spill on the new paint: within 4 px of the opened air, the magenta cast is taken out of the edge pixels
        near = cv2.dilate((opening > 0.5).astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
        m = np.clip(np.minimum(reg[..., 0], reg[..., 2]) - reg[..., 1], 0, 1) * near
        reg = reg.copy(); reg[..., 0] -= m; reg[..., 2] -= m
    ox = sp["box"][0] + sp["panel_x0"] - sp["global_x0"]
    x0, y0, x1, y1 = sp["box"]
    reg, alpha, hole = reg[:, ox:ox + (x1 - x0)], alpha[:, ox:ox + (x1 - x0)], hole[:, ox:ox + (x1 - x0)]
    op = FILL / f"patch_{name}_open.npy"
    if opening is not None:
        np.save(op, opening[:, ox:ox + (x1 - x0)].astype(np.float32))
    elif op.exists():
        op.unlink()
    Image.fromarray((np.dstack([reg, alpha]) * 255 + 0.5).astype(np.uint8)).save(FILL / f"patch_{name}_fill.png")
    np.save(FILL / f"patch_{name}_hole.npy", hole)
    Image.fromarray(inp[:, ox:ox + (x1 - x0)]).save(FILL / f"patch_{name}_input.png")
    (FILL / f"patch_{name}.json").write_text(json.dumps({"plane": sp["plane"], "box": sp["box"], "painting": sp["src"], "registration": how}, indent=1))
    show(name)
    print(f"{name}: {how}; fill {int((alpha > 0.5).sum())} px solid of a {int(hole.sum())} px hole")


def place(name, painting):
    sp = PATCHES[name]
    if sp["rule"] == "cleanup":
        return place_cleanup(name, painting)
    if sp["rule"] == "given":
        return place_given(name)
    inp = np.asarray(Image.open(FILL / f"patch_{name}_input.png").convert("RGB"))
    hole = np.load(FILL / f"patch_{name}_hole.npy")
    if sp["rule"] in ("sky", "cloudbite"):            # a repaint of the same framing (a soft sky has nothing to register on)
        p0 = np.asarray(Image.open(painting).convert("RGB"))
        reg = cv2.resize(p0, (inp.shape[1], inp.shape[0]), interpolation=cv2.INTER_LANCZOS4).astype(np.float32) / 255
        how = "same framing, resized"
    else:
        reg, how = register(np.asarray(Image.open(painting).convert("RGB")), inp, hole)
    # tone: per channel on a ring of known (non-sky) paint round the hole
    src = inp.astype(np.float32) / 255
    known = np.abs(src - KEY).sum(2) > 0.08
    rk = 25 if sp["rule"] in ("rect", "slot") else 61              # a wall patch matches the plaster right round it, not the next wall
    ring = cv2.dilate(hole.astype(np.uint8), np.ones((rk, rk), np.uint8)).astype(bool) & ~hole & known
    for c in range(3 if ring.sum() > 500 else 0):
        av, bv = reg[..., c][ring], src[..., c][ring]
        k = float(np.clip(bv.std() / max(av.std(), 1e-4), 0.8, 1.25))
        reg[..., c] = (reg[..., c] - av.mean()) * k + bv.mean()
    reg = np.clip(reg, 0, 1)
    # key: built (warm stone, plaster, roof, wood, ink, foliage) vs air (the key's pale blue)
    lab = cv2.cvtColor((reg * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    lk = cv2.cvtColor((KEY[None, None] * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
    d = np.sqrt(((lab - lk) ** 2).sum(2))
    built = (d > 9).astype(np.uint8)
    built = cv2.morphologyEx(built, cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    built = cv2.morphologyEx(built, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    if sp["rule"] in ("mass", "under", "wash", "sky", "cloudbite", "rect", "slot"):  # a house's body is solid through and through
        built = np.ones_like(built)
    alpha = cv2.GaussianBlur(built.astype(np.float32), (0, 0), 0.8) * hole
    if sp["rule"] in ("sky", "cloudbite"):
        # into the painting's own sky (kept exact) over 24 px inside the hole; into the previous section over the overlap
        dist = cv2.distanceTransform(hole.astype(np.uint8), cv2.DIST_L2, 5)
        alpha = np.clip(dist / 24.0, 0, 1) * hole
        if sp["box"][0] > 0:
            ramp = np.clip(np.arange(alpha.shape[1]) / 50.0, 0, 1)[None, :]
            alpha = alpha * ramp
        Image.fromarray((np.dstack([reg, alpha]) * 255 + 0.5).astype(np.uint8)).save(FILL / f"patch_{name}_fill.png")
        (FILL / f"patch_{name}.json").write_text(json.dumps({"plane": sp["plane"], "box": sp["box"], "painting": str(painting),
                                                             "registration": how}, indent=1))
        print(f"{name}: {how}; sky blended over {int((alpha > 0.5).sum())} px")
        show(name)
        return
    alpha = np.where(hole & (built > 0), np.maximum(alpha, 1.0 * (cv2.erode(hole.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0)), alpha)
    if sp["rule"] in ("rect", "slot"):               # a patch on a painted wall: it melts into the wall over 14 px
        alpha = alpha * np.clip(cv2.distanceTransform(hole.astype(np.uint8), cv2.DIST_L2, 5) / 14.0, 0, 1)
    if sp["rule"] == "slot":
        # the slot itself was see-through: the patch is solid across all of it (a feather there would leave a rim the
        # far city shows through); it eases in only where it overlaps the wall's own solid paint
        bx0, by0, bx1, by1 = sp["box"]
        pa = load_plane(sp["plane"])[by0:by1, bx0:bx1, 3]
        open_ = cv2.dilate((pa < 0.97).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool) & hole
        alpha = np.maximum(alpha, open_.astype(np.float32))
    Image.fromarray((np.dstack([reg, alpha]) * 255 + 0.5).astype(np.uint8)).save(FILL / f"patch_{name}_fill.png")
    (FILL / f"patch_{name}.json").write_text(json.dumps({"plane": sp["plane"], "box": sp["box"], "painting": str(painting),
                                                         "registration": how}, indent=1))
    print(f"{name}: {how}; fill {int((alpha > 0.5).sum())} px solid of a {int(hole.sum())} px hole")
    show(name)


def show(name):
    inp = np.asarray(Image.open(FILL / f"patch_{name}_input.png").convert("RGB")).astype(np.float32) / 255
    hole = np.load(FILL / f"patch_{name}_hole.npy")
    f = np.asarray(Image.open(FILL / f"patch_{name}_fill.png").convert("RGBA")).astype(np.float32) / 255
    out = np.where(hole[..., None], f[..., :3] * f[..., 3:4] + KEY * (1 - f[..., 3:4]), inp)
    Image.fromarray((np.clip(np.concatenate([inp, out], 1), 0, 1) * 255).astype(np.uint8)).save(FILL / f"patch_{name}_check.png")


def apply_all(planes, patches=None):
    """planes: {plane file: RGBA uint8 array at painted size} (modified in place). Returns {plane: px changed}."""
    done = {}
    for name, sp in (PATCHES if patches is None else patches).items():
        fp = FILL / f"patch_{name}_fill.png"
        if not fp.exists() or sp["plane"] not in planes:
            continue
        x0, y0, x1, y1 = sp["box"]
        f = np.asarray(Image.open(fp).convert("RGBA")).astype(np.float32) / 255
        hole = np.load(FILL / f"patch_{name}_hole.npy")
        P = planes[sp["plane"]][y0:y1, x0:x1].astype(np.float32) / 255
        op = FILL / f"patch_{name}_open.npy"
        if op.exists():                                     # a painted opening: the old paint behind it goes
            P[..., 3:4] = P[..., 3:4] * (1 - np.load(op)[..., None])
        a = f[..., 3:4] * hole[..., None]
        rgb = f[..., :3] * a + P[..., :3] * P[..., 3:4] * (1 - a)
        al = a + P[..., 3:4] * (1 - a)
        rgb = rgb / np.maximum(al, 1e-6)
        P2 = np.where(hole[..., None], np.dstack([rgb, al]), P)
        planes[sp["plane"]][y0:y1, x0:x1] = (np.clip(P2, 0, 1) * 255 + 0.5).astype(np.uint8)
        if sp.get("clear_right"):                           # the plane ends here: nothing (not a faint speck) right of the box
            planes[sp["plane"]][:, x1:, 3] = 0
        done[f"{sp['plane']}:{name}"] = int(hole.sum())
    return done


if __name__ == "__main__":
    cmd = sys.argv[1]
    if cmd == "make":
        make(sys.argv[2])
    elif cmd == "place":
        place(sys.argv[2], sys.argv[3])
    elif cmd == "show":
        show(sys.argv[2])
