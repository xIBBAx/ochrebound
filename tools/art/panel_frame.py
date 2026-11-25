"""Panel 2 (the workshops past the Door): split the stitched painting's new part into the same parallax planes and
living sprites as Hero Frame 1, on the 2D art only.

    ~/.venvs/ochrebound/bin/python -I tools/art/panel_frame.py

Runs after tools/art/panel_stitch.py (ArtDirection/plate_12_x2.png, work/p2/stitch.json, work/p2/seam.npy).
  - SAM 2.1 masks from prompts written on the raw ChatGPT plate (mapped through the registration); figures and small
    things are segmented on a crop around them, so SAM sees them at full size;
  - Depth Anything V2 on Panel 2, calibrated to Panel 1's depth on the repainted overlap (quantile map), so the same
    depth bands cut both panels into the same planes;
  - Panel 1's plane rules, with one more: what is mid-depth here (the alley seen through the arch) stays on the
    walkway plane, so a corridor never slides out of the opening it is seen through;
  - every layer starts at the seam (feathered), so each plane of Panel 2 continues the same plane of Panel 1.
Output (ArtDirection/panel2/): L*.png, L*_n.png, S_*.png, panel2.json (origin on Panel 1's canvas, sprites, the road).
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hero_frame as hf  # noqa: E402
import plate_layers as pl  # noqa: E402

AD = Path("/mnt/d/ochrebound/ArtDirection")
WK = AD / "work/p2"
OUT = AD / "panel2"
S, PAD, PPM = 2, 200, 233.0
SCROLL = hf.SCROLL
FEATHER = 10

# prompts per panel, on its raw ChatGPT plate (1916 x 821): regions, sprites, near structures (which depth alone splits
# where they meet the sky), openings that stay with their walls, things painted out, and marks for gameplay and light
PANELS = {
    2: dict(
        plate="plate_12_x2.png",
        REGIONS={"sky": {"points": [[1000, 25], [1270, 35], [1440, 80], [1560, 12], [640, 140], [1100, 140]]},
                 "mountains": {"points": [[1885, 30], [1866, 62]]}, "citadel": {"box": [1290, 0, 1830, 150]}},
        OBJECTS={"blacksmith": [776, 425, 872, 600], "carpenter": [1168, 432, 1262, 532], "porter": [1438, 438, 1562, 608],
                 "baker": [1718, 425, 1812, 592], "smoke": [836, 55, 990, 178], "laundry_alley": [478, 345, 632, 452],
                 "laundry_street": [1368, 268, 1690, 398], "awning_forge": [692, 298, 1040, 402], "awning_carp": [1078, 316, 1388, 402],
                 "awning_bake": [1626, 268, 1904, 362], "lantern": [1386, 358, 1424, 434], "vines": [893, 135, 1012, 335],
                 "leaves_fc": [400, 690, 1010, 821], "leaves_fr": [1555, 590, 1916, 821]},
        PEOPLE=("blacksmith", "carpenter", "porter", "baker"),
        NEAR={"tree": [55, 0, 965, 250], "forge_house": [690, 95, 1390, 600], "bake_house": [1535, 55, 1916, 600],
              "arch_wall": [95, 215, 705, 600]},
        OPENINGS=[[468, 292, 648, 598], [1385, 300, 1568, 600]],      # the arch's alley; the lane between two houses
        ERASE={"ship_mid": [1148, 45, 1252, 112], "ship_tiny": [1098, 70, 1138, 94]},   # Panel 1's sky-ships sail here
        MARKS={"road_top": [1200, 598], "forge_fire": [920, 492], "oven_fire": [1852, 472], "anvil": [858, 522], "chimney": [851, 172]}),
    3: dict(
        plate="plate_123_x2.png",
        REGIONS={"sky": {"points": [[300, 40], [560, 70], [800, 30], [1450, 40], [1330, 95], [650, 140]]},
                 "mountains": {"points": [[1250, 10]]}, "citadel": {"box": [860, 0, 1460, 185]}},
        OBJECTS={"scribe": [355, 458, 472, 616], "potter": [1106, 428, 1206, 602], "cloth_red": [1358, 330, 1500, 525],
                 "cloth_blue": [1498, 340, 1604, 538], "awning_scribe": [238, 298, 558, 428], "awning_potter": [998, 352, 1246, 414],
                 "lantern": [260, 378, 307, 462], "bucket": [806, 468, 857, 532], "pigeon_a": [274, 103, 324, 147],
                 "pigeon_b": [326, 122, 376, 162], "pigeon_c": [594, 326, 638, 364], "pigeon_d": [1340, 213, 1390, 254],
                 "leaves_fr": [1700, 630, 1916, 821]},
        PEOPLE=("scribe", "potter"),
        NEAR={"house_l": [0, 30, 562, 628], "arch_wall": [552, 280, 802, 604], "house_r": [850, 100, 1692, 622],
              "stair": [1606, 238, 1916, 628], "tree": [1450, 0, 1916, 205], "well": [732, 404, 988, 632]},
        OPENINGS=[[680, 398, 762, 602]],                              # the passage through the arch
        ERASE={"birds": [355, 58, 458, 102]},
        MARKS={"road_top": [1000, 618]}),
    # Panel 4 (25 Nov 2026): Old Kiln Square, outpainted by ChatGPT from the game's own frame at the street's end
    # (raw 2172 x 724; tools/art/panel_stitch.py --anchor): the bakery's two kilns, Mirek the bookbinder under his striped
    # canopy, a woman reading on a bench, the giant's lantern on the retaining wall, the sealed kiln-vault arch at the end.
    # The painted smoke is erased (the chimneys get live smoke in the builder: painted smoke would hang frozen)
    4: dict(
        plate="plate_1234_x2.png",
        REGIONS={"sky": {"points": [[60, 60], [830, 22], [1210, 70], [1580, 45], [1960, 30]]},
                 "mountains": {"points": [[1010, 175]]}, "citadel": {"box": [900, 8, 1800, 240]}},
        OBJECTS={"binder": [918, 386, 1032, 502], "reader": [1438, 394, 1562, 546], "awning_binder": [855, 288, 1160, 372],
                 "lantern": [1338, 118, 1452, 346]},
        PEOPLE=("binder", "reader"),
        NEAR={"house_l": [0, 100, 300, 532], "stair": [258, 198, 522, 532], "bakery": [505, 100, 1062, 536],
              "tree": [130, 0, 812, 272], "wall": [1060, 196, 2172, 540], "arch": [1800, 78, 2172, 540],
              "bridge": [0, 530, 2172, 724]},
        OPENINGS=[],
        ERASE={"smoke_a": [628, 38, 772, 104], "smoke_b": [833, 58, 912, 112]},
        MARKS={"road_top": [1200, 538], "kiln_a": [745, 104], "kiln_b": [857, 113]}),
}
PEOPLE_SET = set()


def main():
    import argparse
    ap = argparse.ArgumentParser(); ap.add_argument("--panel", type=int, default=2); n = ap.parse_args().panel
    global WK, OUT, REGIONS, OBJECTS, NEAR, ERASE, MARKS, PEOPLE_SET
    c = PANELS[n]
    WK, OUT = AD / f"work/p{n}", AD / f"panel{n}"
    REGIONS, OBJECTS, NEAR, ERASE, MARKS, PEOPLE_SET = c["REGIONS"], c["OBJECTS"], c["NEAR"], c["ERASE"], c["MARKS"], set(c["PEOPLE"])
    OUT.mkdir(parents=True, exist_ok=True); (WK / "sam").mkdir(exist_ok=True)
    st = json.loads((WK / "stitch.json").read_text())
    M = np.array(st["M_raw_to_ref"]); s, tx, ty = M[0, 0], M[0, 2], M[1, 2]
    plate = np.asarray(Image.open(AD / c["plate"]).convert("RGB"))
    GH, GW = plate.shape[:2]
    LX0 = int(st.get("panel_x0_px", st["panel2_x0_px"]))
    img = plate[:, LX0:].copy(); H, W = img.shape[:2]
    seam = np.load(WK / "seam.npy") - LX0                                         # local plate px per row
    P = lambda x, y: (S * (x * s + tx) - LX0, S * (y * s + ty))                   # raw -> local plate px
    grey = cv2.cvtColor(img, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255

    # 1. SAM: the big regions on the whole panel (half size), each object on a crop around it (full size)
    half = cv2.resize(img, (W // 2, H // 2), interpolation=cv2.INTER_AREA)
    names = list(REGIONS) + list(OBJECTS) + list(NEAR) + list(ERASE)
    import os
    if os.environ.get("PF_REUSE_MASKS") == "1" and all((WK / "sam" / f"{k}.png").exists() for k in names):
        masks = {k: np.asarray(Image.open(WK / "sam" / f"{k}.png")) > 127 for k in names}
        print("masks reused", len(masks), flush=True)
    else:
        masks = sam_masks(img, half, P, H, W, grey)
    for k, m in masks.items():
        Image.fromarray(m.astype(np.uint8) * 255).save(WK / "sam" / f"{k}.png")
    print("masks", {k: int(v.sum()) for k, v in masks.items()}, flush=True)
    return rest(n, c, st, s, tx, ty, plate, GH, GW, LX0, img, H, W, seam, P, grey, half, masks)


def sam_masks(img, half, P, H, W, grey):
    sam = pl.Sam(half)
    masks = {}
    for name, p in REGIONS.items():
        box = [c / 2 for c in (*P(*p["box"][:2]), *P(*p["box"][2:]))] if "box" in p else None
        pts = [[c / 2 for c in P(*q)] for q in p.get("points", [])] or None
        m = sam.mask(box, pts, [1] * len(pts) if pts else None)
        masks[name] = cv2.resize(m, (W, H), interpolation=cv2.INTER_LINEAR) > 0
    for name, b in list(OBJECTS.items()) + list(NEAR.items()) + list(ERASE.items()):
        x0, y0 = P(b[0], b[1]); x1, y1 = P(b[2], b[3])
        mx, my = max(120, 0.6 * (x1 - x0)), max(120, 0.6 * (y1 - y0))
        cx0, cy0 = int(max(0, x0 - mx)), int(max(0, y0 - my)); cx1, cy1 = int(min(W, x1 + mx)), int(min(H, y1 + my))
        m = np.zeros((H, W), bool)
        if name.startswith("leaves"):
            # the framing leaves are dark, defocused silhouettes SAM reads as the bridge behind them: they are found
            # by what they are, dark and without fine texture (the stone, even in shadow, is full of grain)
            bx0, by0, bx1, by1 = int(max(0, x0)), int(max(0, y0)), int(min(W, x1)), int(min(H, y1))
            r = grey[by0:by1, bx0:bx1] * 255
            hfq = cv2.GaussianBlur(np.abs(r - cv2.GaussianBlur(r, (0, 0), 1.5)), (0, 0), 5)
            lk = ((hfq < 2.2) & (cv2.GaussianBlur(r, (0, 0), 3) < 120)).astype(np.uint8)
            lk = cv2.morphologyEx(lk, cv2.MORPH_OPEN, np.ones((7, 7), np.uint8))
            lk = cv2.morphologyEx(lk, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
            n_, lab, stt, _ = cv2.connectedComponentsWithStats(lk)
            keep = np.isin(lab, [i for i in range(1, n_) if stt[i, 4] > 1500])
            m[by0:by1, bx0:bx1] = keep
        else:
            crop = img[cy0:cy1, cx0:cx1]
            sm = (pl.Sam(crop).mask([x0 - cx0, y0 - cy0, x1 - cx0, y1 - cy0]) > 0).astype(np.uint8)
            if name.startswith(("awning", "cloth")) or name in ("porter", "baker"):   # (the anvil really stands before the smith)
                # a patch on the cloth or a fold in an apron is part of it: fill the mask's inner holes
                cs, _ = cv2.findContours(sm, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
                cv2.drawContours(sm, cs, -1, 1, cv2.FILLED)
            m[cy0:cy1, cx0:cx1] = sm > 0
        masks[name] = m
    return masks


def rest(n, c, st, s, tx, ty, plate, GH, GW, LX0, img, H, W, seam, P, grey, half, masks):
    # 2. depth, calibrated on the overlap to Panel 1's (its depth_clean.npy is at reference size)
    Image.fromarray(half).save(WK / "p2_half.png")
    pl.depth(str(WK / "p2_half.png"), str(WK / "depth_p2.npy"))
    d2 = cv2.resize(np.load(WK / "depth_p2.npy"), (W, H), interpolation=cv2.INTER_CUBIC)
    # the previous panel's depth (Panel 1's at reference size; a later panel's own calibrated depth) and where it starts
    if n == 2:
        d1, X1 = cv2.resize(np.load(AD / "work/depth_clean.npy"), None, fx=S, fy=S, interpolation=cv2.INTER_CUBIC), 0
    else:
        sp_ = json.loads((AD / f"work/p{n - 1}/stitch.json").read_text())
        d1, X1 = np.load(AD / f"work/p{n - 1}/depth_p2_cal.npy"), int(sp_.get("panel_x0_px", sp_["panel2_x0_px"]))
    E = X1 + d1.shape[1] - LX0                                                    # overlap width, local px
    assert E > 64, f"panel {n} does not overlap panel {n - 1}"
    ov = np.zeros((H, W), bool); ov[:, 8:E - 4] = True
    prev = d1[:H, LX0 - X1:LX0 - X1 + E][ov[:, :E]]
    q = np.linspace(0.01, 0.99, 99)
    a, b = np.quantile(d2[ov], q), np.quantile(prev, q)
    d = np.interp(d2, a, b).astype(np.float32)
    r = np.corrcoef(d[ov].ravel()[::7], prev.ravel()[::7])[0, 1]
    print(f"depth calibrated on the overlap: correlation with panel {n - 1} {r:.3f}", flush=True)
    np.save(WK / "depth_p2_cal.npy", d)

    # 3. planes (Panel 1's bands; mid-depth stays on the walkway plane here)
    sky, mtn = masks["sky"], masks["mountains"] | masks["citadel"]
    leaves = np.zeros((H, W), bool)
    for nm in masks:
        if nm.startswith("leaves"):
            leaves |= masks[nm]
    sky &= ~mtn
    lab = cv2.cvtColor(img, cv2.COLOR_RGB2LAB).astype(np.float32)
    skylike = (lab[..., 0] > 190) & (lab[..., 2] < 136)          # light and not yellow: sky between leaves, not a leaf
    trees = np.zeros((H, W), bool)
    for nm in NEAR:
        if nm.startswith("tree"):
            trees |= masks[nm]
    sky &= ~trees | skylike
    force = np.zeros((H, W), bool)
    for name in NEAR:
        force |= hf.dil(masks[name], 2)
    for op in c["OPENINGS"]:
        ox0, oy0 = P(*op[:2]); ox1, oy1 = P(*op[2:])
        force[max(0, int(oy0)):int(oy1), max(0, int(ox0)):int(ox1)] = True
    far = (d < 0.30) & ~(force & ~sky)
    n_, lab, stt, _ = cv2.connectedComponentsWithStats(far.astype(np.uint8), 8)
    far = np.isin(lab, [i for i in range(1, n_) if stt[i, 4] >= 2500])            # specks of "far" inside near things
    near = ~far
    L = {}
    L["L0"] = sky | (far & ~mtn & (d < 0.12) & (grey > 0.62))
    L["L1"] = mtn | (far & (d < 0.12) & ~L["L0"])
    below = np.zeros((H, W), bool); below[175 * S:, :] = True
    move = L["L0"] & below
    L["L1"] |= move; L["L0"] &= ~move
    L["L2"] = far & ~L["L0"] & ~L["L1"]
    L["L3"] = np.zeros((H, W), bool)
    L["L4"] = near & ~leaves
    L["L5"] = leaves
    hf.move_specks(L, keys=("L1", "L2"))
    soft = {k: hf.guided(grey, v.astype(np.float32), r=6) for k, v in L.items()}
    taken = np.zeros((H, W), np.float32); alpha = {}
    for k in ["L5", "L4", "L3", "L2", "L1", "L0"]:
        a_ = np.clip(soft[k], 0, 1) * (1 - taken); alpha[k] = a_; taken = np.clip(taken + a_, 0, 1)
    alpha["L0"] = alpha["L0"] + (1 - taken)
    gone_ships = np.zeros((H, W), bool)                  # what is painted out (a sky-ship of Panel 1's): its rigging too
    for name in ERASE:
        gone_ships |= masks[name]
    hf.sky_debris(img, alpha, sky, drop_near=hf.dil(gone_ships, 30), tag=f"p{n} ")

    # 4. sprites: everyone and everything here lives on the walkway plane (or the foreground leaves)
    sprites = {}
    for name in OBJECTS:
        host = "L5" if name.startswith("leaves") else "L4"
        sa = hf.guided(grey, masks[name].astype(np.float32), r=3, eps=1e-3)
        ys, xs = np.nonzero(sa > 0.05)
        y0, y1, x0, x1 = max(0, ys.min() - 4), min(H, ys.max() + 5), max(0, xs.min() - 4), min(W, xs.max() + 5)
        hf.save_rgba(OUT / f"S_{name}.png", img[y0:y1, x0:x1], sa[y0:y1, x0:x1])
        sprites[name] = {"host": host, "rect_px": [int(x0), int(y0), int(x1), int(y1)]}
        for k in alpha:                    # its pixels leave every plane: smoke over the sky, a porter before the far lane
            alpha[k] = alpha[k] * (1 - (sa > 0.5))
    erase = np.zeros((H, W), bool)
    for name in ERASE:
        erase |= hf.dil(masks[name], 6)
    for k in alpha:
        alpha[k] = alpha[k] * (1 - erase)
    print("sprites", list(sprites), flush=True)

    # 5. fill what each plane hides, cut every plane at the seam (feathered), export
    reveal = {"L1": 360, "L2": 330}
    CH, CW = H + 2 * PAD, W + 2 * PAD
    padzone = np.ones((CH, CW), bool); padzone[PAD:PAD + H, PAD:PAD + W] = False
    canvas = np.zeros((CH, CW, 3), np.uint8); canvas[PAD:PAD + H, PAD:PAD + W] = img
    xs = np.arange(CW, dtype=np.float32)[None, :] - PAD
    sp = np.full(CH, seam.mean(), np.float32); sp[PAD:PAD + H] = seam
    t = np.clip((xs - (sp[:, None] - FEATHER)) / (2 * FEATHER), 0, 1); ramp = t * t * (3 - 2 * t)
    cut = int(max(0, PAD + seam.min() - FEATHER - 8))                               # nothing of Panel 2 left of here
    keys = ["L0", "L1", "L2", "L3", "L4", "L5"]

    def placed(k):
        A = np.zeros((CH, CW), np.float32); A[PAD:PAD + H, PAD:PAD + W] = alpha[k]; return A
    # what each sprite leaves to be filled: never its own silhouette (LaMa reads an object-shaped hole as an object and
    # paints a ghost of it back in): a figure's, the lantern's and the smoke's convex hull, cloth widened by 16 px
    sprite_on = {}
    for name in sprites:
        mk = masks[name].astype(np.uint8)
        if name in PEOPLE_SET or name in ("lantern", "smoke"):
            hull = np.zeros_like(mk); pts = cv2.findNonZero(mk)
            cv2.fillConvexPoly(hull, cv2.convexHull(pts), 1); mk = hull
        mm = np.zeros((CH, CW), bool); mm[PAD:PAD + H, PAD:PAD + W] = hf.dil(mk > 0, 16); sprite_on[name] = mm
    # on the walkway plane a sprite's place is filled tightly (a figure by its hull, so a swinging arm uncovers wall)
    hole4 = {}
    for name in sprites:
        if name == "smoke" or name.startswith("leaves"):
            continue
        mk = masks[name].astype(np.uint8)
        if name in PEOPLE_SET:
            hull = np.zeros_like(mk); cv2.fillConvexPoly(hull, cv2.convexHull(cv2.findNonZero(mk)), 1); mk = hull
        mm = np.zeros((CH, CW), bool); mm[PAD:PAD + H, PAD:PAD + W] = hf.dil(mk > 0, 16 if name in PEOPLE_SET else 6)
        hole4[name] = mm
    szone = np.zeros((CH, CW), bool)
    for name, spr in sprites.items():
        if spr["host"] != "L5":
            szone |= sprite_on[name]
    dn = np.zeros((CH, CW), np.float32); dn[PAD:PAD + H, PAD:PAD + W] = d
    meta = {"origin_px": [LX0 + cut, 0], "canvas_px": [CW - cut, CH], "pad_px": PAD, "ppm": PPM, "plate_px": [GW, GH],
            "seam_px": [float(seam.min() + LX0), float(seam.max() + LX0)], "layers": {}, "sprites": {}}
    import os
    only = set(os.environ.get("PF_LAYERS", "").split(",")) - {""}
    for i, k in enumerate(keys):
        if only and k not in only:
            if (OUT / f"{k}.png").exists():
                meta["layers"][k] = {"file": f"{k}.png", "normal": f"{k}_n.png", "scroll": SCROLL[k]}
            continue
        A = placed(k)
        own = A > 0.5
        if k in ("L1", "L2"):
            own = hf.dil(A > 0.3, 3)
        front = padzone.copy()
        for kk in keys[i + 1:]:
            front |= placed(kk) > 0.02
        for name, spr in sprites.items():
            if keys.index(spr["host"]) >= i:
                front |= sprite_on[name]
        holes = np.zeros_like(own)
        for name, spr in sprites.items():
            if spr["host"] == k:
                holes |= sprite_on[name]
        if k == "L0":
            for name in sprites:
                own &= ~sprite_on[name]
            er = np.zeros_like(own); er[PAD:PAD + H, PAD:PAD + W] = erase
            own &= ~er
            img_k = hf.pushpull(canvas, own)
            img_k = np.where(own[..., None], canvas, cv2.GaussianBlur(img_k, (0, 0), 3))
            A = np.ones((CH, CW), np.float32)
        elif k in ("L1", "L2"):            # the far planes: own pixels (less what stands before them), a filled reveal band
            keep = own & ~holes & ~szone
            ctx = hf.pushpull(canvas, keep)
            sky_cap = hf.dil(hf.below_skyline(own), 12)          # a back plane never paints above its own skyline
            near_band = (((hf.dil(own, reveal[k]) & front) & sky_cap) | holes | (own & szone)) & ~keep
            img_k = pl.lama_tiled(ctx, near_band.astype(np.uint8))
            img_k, band = hf.haze_beyond(img_k, keep, near_band, hf.below_skyline(own) & front)
            A = cv2.GaussianBlur(np.maximum(keep.astype(np.float32), band), (0, 0), 1.0)
        elif k == "L4":
            # a sprite's place is filled here only where the walkway plane surrounds it (the smith before his forge);
            # where it stands before the far view (the porter, the street's laundry, the smoke) the far planes fill it
            holes = np.zeros_like(own)
            for mm in hole4.values():
                holes |= mm
            rest_ = (~holes).astype(np.float32)
            share = cv2.GaussianBlur((own & ~holes).astype(np.float32), (0, 0), 25) / np.maximum(cv2.GaussianBlur(rest_, (0, 0), 25), 1e-4)
            holes &= share > 0.5
            # a person stands on the street, before the street's own walls, steps and lanes: their place is always
            # repainted here, at full resolution (a walking figure uncovers it), never left to the far planes' haze
            people = np.zeros_like(own)
            for nm, mm in hole4.items():
                if nm in PEOPLE_SET:
                    people |= mm
            holes |= people
            lv = np.zeros_like(own); lv[PAD:PAD + H, PAD:PAD + W] = hf.dil(leaves, 8)
            holes |= lv
            ctx = hf.pushpull(canvas, own & ~holes)
            img_k = pl.lama_tiled(ctx, holes.astype(np.uint8)) if holes.any() else canvas
            if people.any():                                   # the figures' places again at full resolution
                img_k = np.where(people[..., None], pl.lama_tiled(np.where(people[..., None], img_k, ctx), people.astype(np.uint8), scale=1.0), img_k)
            A = np.maximum(A, holes.astype(np.float32))
        else:
            continue                       # L3 is empty here; L5 lives in its leaf sprites
        A = A * ramp
        hf.save_rgba(OUT / f"{k}.png", img_k[:, cut:], A[:, cut:])
        Image.fromarray(hf.normal_map(img_k[:, cut:], A[:, cut:], dn[:, cut:] if k == "L4" else None), "RGBA").save(OUT / f"{k}_n.png", optimize=True)
        meta["layers"][k] = {"file": f"{k}.png", "normal": f"{k}_n.png", "scroll": SCROLL[k]}
        print("layer", k, flush=True)
    for name, spr in sprites.items():
        x0, y0, x1, y1 = spr["rect_px"]
        meta["sprites"][name] = {"file": f"S_{name}.png", "host": spr["host"],
                                 "rect_px": [x0 + LX0 + PAD, y0 + PAD, x1 + LX0 + PAD, y1 + PAD]}     # on Panel 1's canvas
    meta["marks_px"] = {k: [float(P(*v)[0] + LX0), float(P(*v)[1])] for k, v in MARKS.items()}          # plate px (global)
    (OUT / f"panel{n}.json").write_text(json.dumps(meta, indent=1))
    print("done", OUT)


if __name__ == "__main__":
    main()
