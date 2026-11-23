"""Hero Frame 1 (the Old Quarter bridge, the workshop, the Door, the Upper City behind): split the owner's painted
plate into parallax RGBA layers and animatable sprites, on the 2D art only.

    ~/.venvs/ochrebound/bin/python -I tools/art/hero_frame.py

Inputs (ArtDirection/): plate_x2_av3.png (the reference, Real-ESRGAN 2x), reference_target.png, work/sam/*.png
(SAM 2.1 masks at reference size, tools/art/plate_layers.py), work/depth.npy is recomputed on the clean plate.
Output (ArtDirection/hero_frame/): L0..L5 RGBA layers on one padded canvas, sprites (people, sky-ships, banner,
laundry), normals (L*_n.png, from the painting itself), and hero_frame.json (canvas, pixels per metre, layer scroll
factors, sprite rectangles, the walkway and the Door in metres). Every pixel comes from the plate or from LaMa's fill.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import plate_layers as pl  # noqa: E402

AD = Path("/mnt/d/ochrebound/ArtDirection")
OUT = AD / "hero_frame"
S = 2                                   # plate scale over the reference
PAD = 200                               # outpainted margin (plate px) for the parallax of the back layers
PPM = 233.0                             # plate px per metre: the painted girl is 344 px = Ishia 1.5 m, the boy 388 px = Kai 1.64 m
SCROLL = {"L0": 0.04, "L1": 0.12, "L2": 0.24, "L3": 0.48, "L4": 1.0, "L5": 1.22}


def m(name):
    """A SAM mask at plate size (bool)."""
    a = np.asarray(Image.open(AD / "work/sam" / f"{name}.png").convert("L"))
    return cv2.resize(a, None, fx=S, fy=S, interpolation=cv2.INTER_LINEAR) > 127


def dil(mask, r):
    k = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * r + 1, 2 * r + 1))
    return cv2.dilate(mask.astype(np.uint8), k) > 0


def guided(guide, src, r=8, eps=2e-3):
    """He et al. guided filter: a soft mask whose edges follow the painting's own edges."""
    I = guide.astype(np.float32); p = src.astype(np.float32)
    box = lambda x: cv2.blur(x, (2 * r + 1, 2 * r + 1))
    mI, mp = box(I), box(p)
    a = (box(I * p) - mI * mp) / (box(I * I) - mI * mI + eps)
    b = mp - a * mI
    return np.clip(box(a) * I + box(b), 0, 1)


def pushpull(img, mask):
    """Fill everything outside mask with colour pulled from inside it (alpha-weighted pyramid): a smooth context for LaMa
    that carries only this layer's colours, so nothing from the planes in front bleeds into its fill."""
    w = mask.astype(np.float32)
    levels = [(img.astype(np.float32) * w[..., None], w)]
    while min(levels[-1][1].shape) > 2:
        c, ww = levels[-1]
        levels.append((cv2.pyrDown(c), cv2.pyrDown(ww)))
    c, ww = levels[-1]
    fill = c / np.maximum(ww[..., None], 1e-6)
    for c, ww in reversed(levels[:-1]):
        up = cv2.resize(fill, (ww.shape[1], ww.shape[0]), interpolation=cv2.INTER_LINEAR)
        cur = c / np.maximum(ww[..., None], 1e-6)
        t = np.clip(ww * 4, 0, 1)[..., None]
        fill = cur * t + up * (1 - t)
    out = img.astype(np.float32).copy()
    out[~mask] = fill[~mask]
    return np.clip(out, 0, 255).astype(np.uint8)


def below_skyline(own, sigma=30):
    """Everything under a plane's own skyline: per column, the top of its own pixels (specks ignored), carried across
    the columns where the plane is hidden (linear, held at the ends) and smoothed. A back plane is filled only below
    this line, so a town behind a near building continues as town and never grows into the sky."""
    H, W = own.shape
    return np.arange(H)[:, None] >= skyline_top(own, sigma)[None, :]


def skyline_top(own, sigma=30):
    """The row of a plane's own skyline in every column (see below_skyline); the plate's height where it has none."""
    H, W = own.shape
    n, lab, st, _ = cv2.connectedComponentsWithStats(own.astype(np.uint8), 8)
    big = np.isin(lab, [i for i in range(1, n) if st[i, 4] >= 2500])
    has = big.any(0)
    if has.sum() < 2:
        return np.full(W, float(H), np.float32)
    xs = np.arange(W)
    top = np.interp(xs, xs[has], big.argmax(0)[has].astype(np.float32))
    return cv2.GaussianBlur(top.reshape(1, -1).astype(np.float32), (0, 0), sigma).ravel()


HAZE_FEATHER = 150      # plate px over which a far plane's haze fades in below its own skyline
FADE_FROM, FADE_TO = 40.0, 260.0   # px from a plane's own painted pixels where its fill starts to fade, and is gone


def haze_beyond(img, keep, near_band, wide):
    """Past the painted reveal band, a back plane continues as its own colour softened into haze (push-pull from what is
    painted and filled, blurred): what a far plane shows when the camera has travelled far from the painting's view.
    The haze fades in from the plane's skyline downwards (smoothstep over HAZE_FEATHER px), so it never ends in a hard
    level edge against the sky: it settles as the misty base of the town, the planes behind showing through its top.
    Returns the image and the band's alpha (painted reveal 1, haze feathered)."""
    far_band = wide & ~near_band & ~keep
    # nothing invented stands solid far from what is painted: a fill fades into the air with its distance from the
    # plane's own pixels (solid for FADE_FROM px, gone by FADE_TO), so where the walk shows what the painting never
    # showed, the town dissolves into the sky's own haze behind it instead of ending in a flat slab
    dist = cv2.distanceTransform((~keep).astype(np.uint8), cv2.DIST_L2, 5)
    f = np.clip(1.0 - (dist - FADE_FROM) / (FADE_TO - FADE_FROM), 0, 1); f = f * f * (3 - 2 * f)
    a = near_band.astype(np.float32) * f
    if far_band.any():
        haze = cv2.GaussianBlur(pushpull(img, keep | near_band), (0, 0), 6)
        img = np.where(far_band[..., None], haze, img)
        H = keep.shape[0]
        t = np.clip((np.arange(H, dtype=np.float32)[:, None] - skyline_top(keep)[None, :]) / HAZE_FEATHER, 0, 1)
        a = np.maximum(a, far_band * (t * t * (3 - 2 * t)) * f)
    return img, a


def sky_debris(img, alpha, sky, drop_near=None, keys=("L0", "L1", "L2"), order=("L0", "L1", "L2", "L3", "L4"), tag=""):
    """Leaf tips, twigs, a ship's rigging: the soft edges of near things leave scraps unclaimed, the back planes inherit
    them (L0 takes whatever is left over), and they float loose in the sky as soon as the camera travels. In the sky's
    zone a scrap is a pixel that is not sky-coloured (darker than the sky around it, or yellower); on L1/L2 only small
    islands of them count, never a far plane's own edge. A scrap goes to the nearest plane in front that holds something
    right beside it (a leaf tip to its tree, a mountain's rim to the mountain), so the painting at its own camera is
    unchanged; with nothing beside it, or beside a sky-ship that sails away, it is dropped and the sky fills it."""
    lab = cv2.cvtColor(img, cv2.COLOR_RGB2LAB).astype(np.float32)
    Lc, bc = lab[..., 0], lab[..., 2]
    pure = (sky & (alpha["L0"] > 0.9)).astype(np.float32)
    den = cv2.GaussianBlur(pure, (0, 0), 25)
    Lref = cv2.GaussianBlur(Lc * pure, (0, 0), 25) / np.maximum(den, 1e-4)
    bref = cv2.GaussianBlur(bc * pure, (0, 0), 25) / np.maximum(den, 1e-4)
    zone = dil(sky, 15) & (den > 0.02)
    odd = zone & ((Lc < Lref - 30) | (bc > bref + 14))
    hsv = cv2.cvtColor(img, cv2.COLOR_RGB2HSV)
    leafy = (hsv[..., 0] >= 14) & (hsv[..., 0] <= 40) & (hsv[..., 1] > 80)      # sunlit golden leaves (never the far blue cypresses)
    k17 = np.ones((17, 17), np.uint8)
    reach = {h: cv2.dilate(alpha[h], k17) for h in order}
    drop = drop_near if drop_near is not None else np.zeros_like(sky)
    for k in keys:
        a = alpha[k]
        if k == "L0":
            deb = odd & (a > 0.02)
        else:
            n, lab_, st, _ = cv2.connectedComponentsWithStats((a > 0.3).astype(np.uint8), 8)
            area = np.maximum(st[:, 4], 1).astype(np.float64)
            zf = np.bincount(lab_.ravel(), weights=zone.ravel().astype(np.float64), minlength=n) / area
            of = np.bincount(lab_.ravel(), weights=odd.ravel().astype(np.float64), minlength=n) / area
            lf = np.bincount(lab_.ravel(), weights=leafy.ravel().astype(np.float64), minlength=n) / area
            ids = [i for i in range(1, n) if (st[i, 4] < 3000 and zf[i] > 0.6 and of[i] > 0.3) or (st[i, 4] < 6000 and lf[i] > 0.3)]
            deb = dil(np.isin(lab_, ids), 2) & (a > 0.02)
        if not deb.any():
            continue
        nearer = [h for h in order if order.index(h) > order.index(k)]
        stack = np.stack([reach[h] for h in nearer])
        best, bestv = stack.argmax(0), stack.max(0)
        gone = deb & ((bestv < 0.3) | drop)
        for j, h in enumerate(nearer):
            mv = deb & ~gone & (best == j)
            alpha[h] = np.where(mv, np.clip(alpha[h] + a, 0, 1), alpha[h])
        alpha[k] = np.where(deb, 0, a)
        print(f"sky scraps {tag}{k}: {int((deb & ~gone).sum())} px moved forward, {int(gone.sum())} px dropped", flush=True)


def move_specks(L, keys=("L1", "L2", "L3"), to="L4", area=1500):
    """Little islands a back plane took from a near thing (a jasmine flower, a roof's corner) go to the walkway plane,
    so nothing floats loose when the camera travels. Only islands touching the walkway plane move: a painted bird or a
    wisp of cloud in open sky stays where it is."""
    near = dil(L[to], 6)
    for k in keys:
        n, lab, st, _ = cv2.connectedComponentsWithStats(L[k].astype(np.uint8), 8)
        touching = set(np.unique(lab[near & (lab > 0)]).tolist())
        small = np.isin(lab, [i for i in range(1, n) if st[i, 4] < area and i in touching])
        L[k] = L[k] & ~small; L[to] = L[to] | small


def lama_global(img, mask):
    """LaMa over the whole canvas at 512 (for smooth, wide fills: sky, mountains), pasted back inside the mask."""
    y = pl.lama(img, mask.astype(np.uint8))
    out = img.copy(); out[mask] = y[mask]
    return out


def normal_map(rgb, alpha, depth=None, k=2.5):
    """A gentle normal map from the painting itself: luminance relief (blurred), plus the depth slope, so 2D lights pick
    out stone joints, timber grain and folds without a plastic 3D look."""
    g = cv2.cvtColor(rgb, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255
    h = cv2.GaussianBlur(g, (0, 0), 1.6) * 0.6 + cv2.GaussianBlur(g, (0, 0), 6) * 0.4
    if depth is not None:
        h = h + 0.5 * depth
    gx = cv2.Sobel(h, cv2.CV_32F, 1, 0, ksize=3); gy = cv2.Sobel(h, cv2.CV_32F, 0, 1, ksize=3)
    n = np.dstack([-gx * k, gy * k, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    out = np.dstack([(n * 0.5 + 0.5) * 255, alpha * 255]).astype(np.uint8)
    return out


def save_rgba(path, rgb, alpha):
    Image.fromarray(np.dstack([rgb, (np.clip(alpha, 0, 1) * 255).astype(np.uint8)]), "RGBA").save(path, optimize=True)


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    plate = np.asarray(Image.open(AD / "plate_x2_av3.png").convert("RGB"))
    H, W = plate.shape[:2]
    grey = cv2.cvtColor(plate, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255

    # 1. the painted children leave the bridge (Ishia and Kai themselves will stand there)
    kids = m("kid1") | m("kid2")
    kids[560 * S:604 * S, 676 * S:712 * S] = True                  # the scroll in the boy's pack stands outside SAM's mask
    kids = dil(kids, 10)
    import os
    if os.environ.get("HF_REUSE_CLEAN") == "1" and (OUT / "plate_clean.png").exists():
        clean = np.asarray(Image.open(OUT / "plate_clean.png").convert("RGB"))     # same plate, same mask: same result
    else:
        clean = pl.lama_tiled(plate, kids.astype(np.uint8), scale=1.0)     # the wall behind them keeps its full grain
        Image.fromarray(clean).save(OUT / "plate_clean.png", optimize=True)
    print("children removed", flush=True)

    # 2. depth on the clean plate
    small = cv2.resize(clean, (W // S, H // S), interpolation=cv2.INTER_AREA)
    Image.fromarray(small).save(AD / "work/clean_small.png")
    pl.depth(str(AD / "work/clean_small.png"), str(AD / "work/depth_clean.npy"))
    d = cv2.resize(np.load(AD / "work/depth_clean.npy"), (W, H), interpolation=cv2.INTER_CUBIC)

    # 3. the planes: depth bands, with SAM's objects where depth cannot tell them apart
    sky, mtn = m("sky"), m("mountains") | m("citadel")
    ships = m("ship_big") | m("ship_small")
    leaves = m("leaves_bl") | m("leaves_br") | m("leaves_bc")
    mtn &= ~ships
    sky &= ~mtn & ~ships
    far = d < 0.30
    mid = (d >= 0.30) & (d < 0.48)
    near = d >= 0.48
    L = {}
    L["L0"] = sky | (far & ~mtn & ~ships & (d < 0.12) & (grey > 0.62))        # open sky (and its light haze)
    L["L1"] = (mtn | (far & (d < 0.12) & ~L["L0"])) & ~ships                 # mountains and the white citadel
    # below the skyline, whatever is far (the haze and mountains seen through the aqueduct's arches) is one continuous
    # painted backdrop on L1, so its pieces never split between two planes; L0 keeps only the open sky above
    below = np.zeros((H, W), bool); below[175 * S:, :] = True
    move = L["L0"] & below & ~ships
    L["L1"] = L["L1"] | move; L["L0"] = L["L0"] & ~move
    L["L2"] = far & ~L["L0"] & ~L["L1"] & ~ships                              # the prosperous upper city, aqueducts
    L["L3"] = mid & ~leaves                                                    # mid-town terraces
    L["L4"] = near & ~leaves                                                   # the old quarter: workshop, bridge, Door
    L["L5"] = leaves                                                           # dark framing leaves
    soft = {k: guided(grey, v.astype(np.float32), r=6) for k, v in L.items()}
    # each pixel belongs to its nearest plane: a front plane's alpha is taken out of the planes behind it
    order = ["L5", "L4", "L3", "L2", "L1", "L0"]
    taken = np.zeros((H, W), np.float32)
    alpha = {}
    for k in order:
        a = np.clip(soft[k], 0, 1) * (1 - taken)
        alpha[k] = a; taken = np.clip(taken + a, 0, 1)
    alpha["L0"] = alpha["L0"] + (1 - taken)                                     # whatever is left is sky
    sky_debris(clean, alpha, sky, drop_near=dil(ships, 30))                    # ...but not the leaf tips and rigging in it

    # 4. what moves: people at work, the press screw, the sky-ships, the banner, the awning, the jasmine, the lantern, the
    #    smoke, the laundry, and each framing leaf cluster. Host = the plane that holds most of it; its place there is filled.
    sprites = {}
    names = ["pressman", "woman", "balcony", "market", "platen", "ship_big", "ship_small", "banner", "awning", "vines", "lantern",
             "smoke", "laundry_a", "laundry_b", "leaves_bl", "leaves_br", "leaves_bc"]
    for name in names:
        sm = m(name)
        if name.startswith("ship"):
            host = "L1"
        elif name.startswith("leaves"):
            host = "L5"
        else:
            cover = {k: float((alpha[k] * sm).sum()) for k in ["L1", "L2", "L3", "L4"]}
            host = max(cover, key=cover.get)
        sa = guided(grey, sm.astype(np.float32), r=3, eps=1e-3)
        ys, xs = np.nonzero(sa > 0.05)
        if len(ys) == 0:
            continue
        y0, y1, x0, x1 = max(0, ys.min() - 4), min(H, ys.max() + 5), max(0, xs.min() - 4), min(W, xs.max() + 5)
        save_rgba(OUT / f"S_{name}.png", clean[y0:y1, x0:x1], sa[y0:y1, x0:x1])
        sprites[name] = {"host": host, "rect_px": [int(x0), int(y0), int(x1), int(y1)]}
        alpha[host] = alpha[host] * (1 - (sa > 0.5))
    # the painted birds round the aqueduct: small ink marks darker than the haze; cut as flight frames, painted out
    birds = []
    region = (slice(225 * S, 380 * S), slice(1180 * S, 1500 * S))
    g = grey[region]; lm = cv2.blur(g, (41, 41))
    ink = (lm - g) > 0.16
    n, lab, st, _ = cv2.connectedComponentsWithStats(ink.astype(np.uint8), 8)
    bird_mask = np.zeros((H, W), bool)
    for i in range(1, n):
        x, y, w, h, area = st[i]
        if 12 <= area <= 900 and w >= 6 and w > h * 0.9:
            X0, Y0 = region[1].start + x - 4, region[0].start + y - 4
            X1, Y1 = X0 + w + 8, Y0 + h + 8
            cg = grey[Y0:Y1, X0:X1]; cl = cv2.blur(grey, (41, 41))[Y0:Y1, X0:X1]
            ba = np.clip((cl - cg - 0.06) / 0.28, 0, 1)
            # a bird is one thin ink stroke, wider than tall and sparse in its box (windows, brackets, leaves are not)
            mk = ba > 0.35
            yy, xx = np.nonzero(mk)
            if len(yy) == 0:
                continue
            bw, bh = xx.max() - xx.min() + 1, yy.max() - yy.min() + 1
            parts = cv2.connectedComponents(mk.astype(np.uint8))[0] - 1
            if not (1.4 <= bw / max(1, bh) <= 5.5 and mk.sum() / (bw * bh) < 0.42 and parts <= 2 and bw >= 18):
                continue
            fn = f"B_bird_{len(birds)}.png"
            save_rgba(OUT / fn, np.broadcast_to(np.array([58, 52, 60], np.uint8), (Y1 - Y0, X1 - X0, 3)).copy(), ba)
            birds.append({"file": fn, "w": int(X1 - X0), "h": int(Y1 - Y0), "at_px": [int((X0 + X1) // 2 + PAD), int((Y0 + Y1) // 2 + PAD)]})
            bird_mask[Y0:Y1, X0:X1] |= ba > 0.05
    bird_mask = dil(bird_mask, 5)
    print("sprites", list(sprites), "birds", len(birds), flush=True)

    # 5. fill what each plane hid (the parallax reveal), outpaint the margins, export
    reveal = {"L0": 0, "L1": 360, "L2": 330, "L3": 240, "L4": 0, "L5": 0}
    meta = {"canvas_px": [W + 2 * PAD, H + 2 * PAD], "pad_px": PAD, "plate_px": [W, H], "ppm": PPM, "layers": {}, "sprites": {}}
    CH, CW = H + 2 * PAD, W + 2 * PAD
    padzone = np.ones((CH, CW), bool); padzone[PAD:PAD + H, PAD:PAD + W] = False
    canvas = np.zeros((CH, CW, 3), np.uint8); canvas[PAD:PAD + H, PAD:PAD + W] = clean
    keys = ["L0", "L1", "L2", "L3", "L4", "L5"]
    def placed(k):
        A = np.zeros((CH, CW), np.float32); A[PAD:PAD + H, PAD:PAD + W] = alpha[k]; return A
    sprite_on = {}
    for name, sp in sprites.items():
        mm = np.zeros((CH, CW), bool); mm[PAD:PAD + H, PAD:PAD + W] = dil(m(name), 6)
        sprite_on[name] = mm
    for i, k in enumerate(keys):
        A = placed(k)
        own = A > 0.5
        if k in ("L1", "L2", "L3"):          # a back plane reaches a little under the soft edges of what stands in front
            own = dil(A > 0.3, 3)
        # what stands in front of this plane (nearer planes, the sprites they host); the outpaint margin counts too
        front = padzone.copy()
        for kk in keys[i + 1:]:
            front |= placed(kk) > 0.02
        for name, sp in sprites.items():
            if keys.index(sp["host"]) > i or sp["host"] == k:
                front |= sprite_on[name]
        holes = np.zeros_like(own)
        for name, sp in sprites.items():
            if sp["host"] == k:
                holes |= sprite_on[name]
        if k == "L1":                      # the ships sail in front of the mountains: their place is filled here
            holes |= sprite_on["ship_big"] | sprite_on["ship_small"]
        if k in ("L1", "L2"):              # the painted birds fly now: their marks are painted out of the far planes
            bm = np.zeros_like(own); bm[PAD:PAD + H, PAD:PAD + W] = bird_mask & (alpha[k] > 0.3)
            holes |= bm
        if k == "L0":                      # the sky: a smooth continuation of its own colour everywhere else (no texture invented)
            skyown = own & ~(sprite_on["ship_big"] | sprite_on["ship_small"])
            img = pushpull(canvas, skyown)
            img = np.where(skyown[..., None], canvas, cv2.GaussianBlur(img, (0, 0), 3))
            A = np.ones((CH, CW), np.float32)
        elif k in ("L1", "L2", "L3"):
            # the reveal: everything hidden behind nearer planes below this plane's skyline (the world is walked for
            # 22 m now, so the back planes slide far from where the painting set them)
            ctx = pushpull(canvas, own & ~holes)
            keep = own & ~holes
            sky_cap = dil(below_skyline(own), 12)               # a back plane never paints above its own skyline
            near_band = (((dil(own, reveal[k]) & front) & sky_cap) | holes) & ~keep
            img = lama_global(ctx, near_band) if k == "L1" else pl.lama_tiled(ctx, near_band.astype(np.uint8))
            img, band = haze_beyond(img, keep, near_band, below_skyline(own) & front)
            A = np.maximum((own & ~holes).astype(np.float32), band)            # opaque across own + reveal, haze feathered
            A = cv2.GaussianBlur(A, (0, 0), 1.0)
        elif k == "L4":
            lv = np.zeros_like(own); lv[PAD:PAD + H, PAD:PAD + W] = dil(leaves, 8)
            holes |= lv                       # the stone under the framing leaves, so their soft edges show bridge, not sky
            ctx = pushpull(canvas, own & ~holes)
            img = pl.lama_tiled(ctx, holes.astype(np.uint8)) if holes.any() else canvas
            A = np.maximum(A, holes.astype(np.float32))
        else:
            img = canvas
            A = np.zeros_like(A)               # L5 lives in its leaf sprites (each sways from its own base)
        save_rgba(OUT / f"{k}.png", img, A)
        dn = np.zeros(A.shape, np.float32); dn[PAD:PAD + H, PAD:PAD + W] = d
        Image.fromarray(normal_map(img, A, dn if k in ("L3", "L4") else None), "RGBA").save(OUT / f"{k}_n.png", optimize=True)
        meta["layers"][k] = {"file": f"{k}.png", "normal": f"{k}_n.png", "scroll": SCROLL[k]}
        print("layer", k, flush=True)
    for name, sp in sprites.items():
        x0, y0, x1, y1 = sp["rect_px"]
        meta["sprites"][name] = {"file": f"S_{name}.png", "host": sp["host"], "rect_px": [x0 + PAD, y0 + PAD, x1 + PAD, y1 + PAD]}
    # gameplay geometry, measured on the plate (reference px x 2): the bridge walkway, the stair, the Door's landing
    meta["birds"] = birds
    meta["walk"] = {"bridge_top_px": 716 * S, "stair": [[1290 * S, 716 * S], [1505 * S, 565 * S]], "landing_top_px": 565 * S,
                    "landing_x_px": [1505 * S, 1774 * S], "door_px": [1545 * S, 310 * S, 1702 * S, 562 * S],
                    "lantern_px": [117 * S, 360 * S], "chimney_px": [575 * S, 238 * S], "workshop_px": [60 * S, 380 * S, 580 * S, 716 * S]}
    (OUT / "hero_frame.json").write_text(json.dumps(meta, indent=1))
    print("done", OUT)


if __name__ == "__main__":
    main()
