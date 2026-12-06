"""Night of the Basin, round 6: the daylight sky painted inside the street's trees and ironwork, taken out at night.

    ~/.venvs/ochrebound/bin/python -I tools/art/night_sky_cut.py [--check DIR]

The street plates (L4) were painted on a daylight sky, and inside a canopy or an iron scrollwork that sky is opaque paint:
the gaps between the Door's fig leaves, the stair tree's leaves, the wall lantern's bracket and the vines on the wall are
near-white haze or pale day-blue. By day the day sky behind is the same light, so nobody sees it. At night those gaps
glowed as pale day-blue holes in a moonlit tree, and every leaf next to one kept a pale rim.

Here, for each plate, every pixel's share of painted sky is measured, the way a matte is pulled:
  - the sky is told by colour (the clear day-blue: CIE L* above 64 and b* below -1.5; the near-white haze: L* above 86,
    b* below 6; leaves, branches, iron, brick and a wall's pale mortar are all warmer or darker), and only sky reached
    from inside a few hand-picked boxes counts
  - a pixel next to that sky is a mix of the sky and whatever it borders, so its sky share is unmixed against the local
    sky colour and the local colour of the leaf or iron beside it (both measured within a few pixels)
  - the night copy keeps (1 - share) of the coverage and the leaf's own colour with the sky taken out of it; pure sky
    becomes fully transparent and takes the neighbouring leaf colour, so filtering never brings the pale back
  - the sun's glints painted on the leaves (small soft pale flecks, cream, white, grey or mint, standing out of the leaf
    all round them) fade into the leaf's own colour: there is no sun at night, and under the moon they read as white dots
Pixels with no sky share keep the plate's exact bytes. Every crop is aligned to 32 plate pixels and padded with unchanged
paint, so the plate and its night copy have the same texels and mips up to 32 px: the crop's border can never show.

The crops of a plate are stacked into one atlas: Art/Night/skycut/<key>.png, and skycut.json lists, per plate, the
renderer, the plate's size, and each crop's box in the plate and in the atlas (pixels, top-left origin). NightBuilder
binds them (WorldLit _NightTex, _NightCut0..2, _NightAt0..2); WorldLit swaps the paint for the night copy by the night's
weight, so by day nothing changes.
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
HF = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Night/skycut"
PPM = 4096 / 18.68          # the street plates: 4096 px over 18.68 m (Panel4's 8192 px over 37.36 m)
ALIGN = 32                  # plate and atlas alignment: identical texels and mips up to 32 px
PAD = 40                    # unchanged paint round the last cut pixel, before alignment

WARM = 1                    # a box whose painted sky is the sunlit cream haze (the stair tree's): b* up to 16 counts there
SMUDGE = 2                  # a leftover sunlit background haze smear outside foreground foliage (the Press plant pot edge)
# plate: (file, renderer, the plate's lower-left corner in the world as built, seed boxes in world metres x0, y0, x1, y1
# [, mode])
PLATES = {
    "p1_fig": ("L4.png", "L4", (-0.86, -0.86), [(13.0, 5.3, 17.9, 8.6), (5.26, 1.48, 5.78, 2.58, SMUDGE)]),
    "p2_fig": ("Panel2/L4.png", "L4 (panel 2)", (14.11, -0.86), [(14.0, 5.3, 21.4, 8.6), (21.4, 4.6, 27.2, 7.2)]),
    "p3_tree": ("Panel3/L4.png", "L4 (panel 3)", (28.46, -0.86), [(40.0, 5.4, 45.2, 8.6, WARM)]),
    "p4_crown": ("Panel4/crown_top.png", "Fig crown (top)", (40.49, 5.30), [(40.4, 5.2, 48.6, 9.8, WARM)]),
    "p4_tree": ("Panel4/L4.png", "L4 (panel 4)", (40.95, -0.86), [(40.9, 5.4, 48.4, 8.6, WARM), (53.2, 5.1, 55.95, 6.7),
                                                                  (55.8, 5.8, 61.6, 8.6)]),
}


def lab_of(rgb8):
    lab = cv2.cvtColor(rgb8, cv2.COLOR_RGB2LAB).astype(np.float32)
    return lab[..., 0] * 100.0 / 255.0, lab[..., 1] - 128.0, lab[..., 2] - 128.0


def local_mean(rgb, w, sigma):
    ww = cv2.GaussianBlur(w, (0, 0), sigma)
    cc = cv2.GaussianBlur(rgb * w[..., None], (0, 0), sigma)
    return cc / np.maximum(ww, 1e-6)[..., None], ww


def sky_share(rgba8, seeds, warm, smudge):
    """rgba8: the work area (uint8). seeds: bool, where sky may be taken; warm: bool, where the sky is the cream haze;
    smudge: bool, leftover pale background wall smear outside foreground edges (strictly bordered by open alpha).
    Returns (share 0..1, local sky, local solid, the sky itself, the sun's glints)."""
    rgb = rgba8[..., :3].astype(np.float32) / 255.0
    a = rgba8[..., 3].astype(np.float32) / 255.0
    L, A, B = lab_of(np.ascontiguousarray(rgba8[..., :3]))
    chroma = np.hypot(A, B)
    blue = (L > 64.0) & (B < -1.5) & (np.abs(A) < 7.0) & (chroma < 19.0)      # the clear day-blue
    haze = (L > 86.0) & (B < 6.0) & (np.abs(A) < 6.0) & (chroma < 12.0)       # the near-white haze (a wall's pale mortar is
    core = (a > 0.1) & (blue | haze)                                           # darker and warmer: L* 74-84, b* +2..+6)
    # the stair tree's sky is the sunlit cream haze (b* +6..+14 between its leaves); only in its own boxes, where nothing
    # else is pale (its leaves are yellow, b* 20 and more, its chimneys brick)
    core |= (a > 0.1) & warm & (L > 75.0) & (np.abs(A) < 8.0) & (B < 16.0) & (chroma < 18.0)
    # leftover pale sunlit background smear sticking past the Press potted plant (touches open alpha; pot/leaves are darker or greener)
    sm_cand = (a > 0.02) & smudge & (L > 70.0) & (A < 13.5) & (B < 30.0)
    if sm_cand.any():
        open_edge = cv2.dilate((a < 0.05).astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
        ns, ls_ = cv2.connectedComponents(sm_cand.astype(np.uint8), connectivity=8)
        sids = np.unique(ls_[sm_cand & open_edge])
        core |= np.isin(ls_, sids[sids > 0])
    n, lab_ = cv2.connectedComponents(core.astype(np.uint8), connectivity=8)
    ids = np.unique(lab_[core & seeds])
    core = np.isin(lab_, ids[ids > 0])
    skyish = (L > 58.0) & (np.abs(A) < 9.0) & (B < 10.0)
    near = cv2.dilate(core.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0
    solid = ((a > 0.9) & ~near & ~skyish).astype(np.float32)
    S, _ = local_mean(rgb, core.astype(np.float32), 6.0)
    Lc, wl = local_mean(rgb, solid, 3.0)
    Lf, _ = local_mean(rgb, solid, 9.0)
    Lc = np.where((wl < 0.02)[..., None], Lf, Lc)
    band = (cv2.dilate(core.astype(np.uint8), np.ones((11, 11), np.uint8)) > 0) & ~core
    d = S - Lc
    dd = (d * d).sum(-1)
    f = np.clip(((rgb - Lc) * d).sum(-1) / np.maximum(dd, 1e-4), 0.0, 1.0)
    f = np.where(band & (dd > 0.02), f, 0.0)
    f = np.where(core, 1.0, f)
    # the sun's glints: small pale flecks painted on the leaves (sunlight through the canopy: cream, white, grey or a pale
    # mint on the stair tree's crown, soft-edged). There is no sun at night; under the moon they read as white dots in a
    # dark tree. A fleck is found as what a 9 px opening takes away (a morphological top-hat on CIE L*): a compact spot
    # (10 px across at most, so a leaf's vein, a long thin line, is never one) standing 15 above the leaf round it, not the
    # leaves' own lit yellow (b* 32 and more), with leaf all round (opaque, and not pale paint: a fleck on a pale wall
    # stays). It and its soft edge fade, by how far they stand out, into the colour of the leaf right round it
    k9 = cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (9, 9))
    th = L - cv2.morphologyEx(L, cv2.MORPH_OPEN, k9)
    peak = (th > 15.0) & (a > 0.75) & ~core & seeds & (B < 32.0) & (np.abs(A) < 26.0)
    leafy = (a > 0.75) & ~core & ~((L > 60.0) & (B < 10.0) & (np.abs(A) < 9.0))
    nb, lb_, st, _ = cv2.connectedComponentsWithStats(peak.astype(np.uint8), connectivity=8)
    kept = np.zeros_like(peak)
    for k in range(1, nb):
        x, y, w, h, area = st[k]
        if area > 40 or w > 10 or h > 10:
            continue
        y0, y1, x0, x1 = max(0, y - 5), min(peak.shape[0], y + h + 5), max(0, x - 5), min(peak.shape[1], x + w + 5)
        me = lb_[y0:y1, x0:x1] == k
        ring = (cv2.dilate(me.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0) & ~(cv2.dilate(me.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0)
        if ring.sum() == 0 or leafy[y0:y1, x0:x1][ring].mean() < 0.6:
            continue
        kept[y0:y1, x0:x1] |= me
    region = (cv2.dilate(kept.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0) & (th > 2.0)
    glint_w = np.where(region, np.clip((th - 2.0) / 8.0, 0.0, 1.0), 0.0).astype(np.float32)
    glint_w = np.minimum(cv2.GaussianBlur(glint_w, (0, 0), 0.7) * 1.4, 1.0) * (cv2.dilate(region.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0)
    around = ((a > 0.75) & ~(cv2.dilate(region.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0)).astype(np.float32)
    glint_col, _ = local_mean(rgb, around, 2.5)                     # the leaf right round it, on average
    glint = (glint_w.astype(np.float32), glint_col)
    return f.astype(np.float32), S, Lc, core, glint


def aligned_box(ys, xs, H, W):
    """The box round these pixels, padded, on 32 texture pixels. A texture's rows count from its BOTTOM (Unity stores the
    PNG's last row first), so the rows are aligned from the bottom edge: the same 4x4 blocks and mips as the plate even
    when its height is not a multiple of 32."""
    x0 = max(0, (int(xs.min()) - PAD) // ALIGN * ALIGN)
    x1 = min(W, -(-(int(xs.max()) + 1 + PAD) // ALIGN) * ALIGN)
    b0 = max(0, (H - (int(ys.max()) + 1 + PAD)) // ALIGN * ALIGN)          # bottom-based rows
    b1 = min(H, -(-(H - (int(ys.min()) - PAD)) // ALIGN) * ALIGN)
    return x0, H - b1, x1, H - b0


def overlap(p, q):
    return not (p[2] <= q[0] or q[2] <= p[0] or p[3] <= q[1] or q[3] <= p[1])


def next_pow2(n):
    return 1 << (max(1, int(n)) - 1).bit_length()


def pack_crops_pot(crops):
    """Pack up to 3 crops onto a power-of-two atlas (unlocks hardware WebGL BC7 compression WITH full trilinear mipmaps),
    preserving ALIGN-pixel (32 px) alignment from the texture bottom-left for every crop and at least ALIGN px of padding
    between crops. Chooses whichever of vertical stacking or horizontal side-by-side yields the smallest POT area."""
    sizes = [(c[2] - c[0], c[3] - c[1]) for c in crops]
    # Candidate A: vertical stack
    v_aw = next_pow2(-(-max(w for w, _ in sizes) // ALIGN) * ALIGN)
    v_pos, b = [], 0
    for w, h in sizes:
        v_pos.append((0, b))
        b = -(-(b + h) // ALIGN) * ALIGN + ALIGN
    v_ah = next_pow2(-(-(v_pos[-1][1] + sizes[-1][1]) // ALIGN) * ALIGN)

    # Candidate B: horizontal row (best when crops have wide + small pieces like p2_fig -> 4096x1024 instead of 4096x2048)
    h_ah = next_pow2(-(-max(h for _, h in sizes) // ALIGN) * ALIGN)
    h_pos, x = [], 0
    for w, h in sizes:
        h_pos.append((x, 0))
        x = -(-(x + w) // ALIGN) * ALIGN + ALIGN
    h_aw = next_pow2(-(-(h_pos[-1][0] + sizes[-1][0]) // ALIGN) * ALIGN)

    if h_aw <= 4096 and h_ah <= 4096 and (h_aw * h_ah < v_aw * v_ah):
        return h_aw, h_ah, h_pos
    return v_aw, v_ah, v_pos


def run(key, check=None):
    file, renderer, (mx, my), boxes = PLATES[key]
    im = np.asarray(Image.open(HF / file).convert("RGBA"))
    H, W = im.shape[:2]
    seeds = np.zeros((H, W), bool); warm = np.zeros((H, W), bool); smudge = np.zeros((H, W), bool)
    for box in boxes:
        x0, y0, x1, y1 = box[:4]
        c0, c1 = int((x0 - mx) * PPM), int(np.ceil((x1 - mx) * PPM))
        r0, r1 = int(H - (y1 - my) * PPM), int(np.ceil(H - (y0 - my) * PPM))
        seeds[max(0, r0):min(H, r1), max(0, c0):min(W, c1)] = True
        mode = box[4] if len(box) > 4 else 0
        if mode == WARM:
            warm[max(0, r0):min(H, r1), max(0, c0):min(W, c1)] = True
        elif mode == SMUDGE:
            smudge[max(0, r0):min(H, r1), max(0, c0):min(W, c1)] = True
    ys, xs = np.nonzero(seeds)
    wx0, wy0, wx1, wy1 = aligned_box(ys, xs, H, W)
    wx0, wy0 = max(0, wx0 - 64), max(0, wy0 - 64)
    wx1, wy1 = min(W, wx1 + 64), min(H, wy1 + 64)
    work = im[wy0:wy1, wx0:wx1]
    f, S, Lc, core, glint = sky_share(work, seeds[wy0:wy1, wx0:wx1], warm[wy0:wy1, wx0:wx1], smudge[wy0:wy1, wx0:wx1])
    rgb = work[..., :3].astype(np.float32) / 255.0
    a = work[..., 3].astype(np.float32) / 255.0
    # the night copy: coverage without the sky, colour without the sky (towards the leaf's own as the share grows)
    keep = 1.0 - f
    dec = np.clip((rgb - f[..., None] * S) / np.maximum(keep, 1e-3)[..., None], 0.0, 1.0)
    t = np.clip((f - 0.55) / 0.4, 0.0, 1.0)[..., None]
    col = dec * (1.0 - t) + Lc * t
    na = a * keep
    night = work.copy()
    changed = f > 1.0 / 255.0
    night[changed, :3] = (np.clip(col[changed], 0, 1) * 255.0 + 0.5).astype(np.uint8)
    night[changed, 3] = (np.clip(na[changed], 0, 1) * 255.0 + 0.5).astype(np.uint8)
    gw, gcol = glint                                               # a glint keeps its coverage and fades into the leaf
    gl = (gw > 0.5 / 255.0) & ~changed & ~smudge[wy0:wy1, wx0:wx1]
    mix = rgb[gl] * (1.0 - gw[gl, None]) + gcol[gl] * gw[gl, None]
    night[gl, :3] = (np.clip(mix, 0, 1) * 255.0 + 0.5).astype(np.uint8)
    changed |= gl & np.any(night[..., :3] != work[..., :3], axis=-1)
    # the crops: one per group of changed pixels, aligned, merged where they touch
    lab_n, lab_ = cv2.connectedComponents((cv2.dilate(changed.astype(np.uint8), np.ones((97, 97), np.uint8)) > 0).astype(np.uint8), connectivity=8)
    crops = []
    for i in range(1, lab_n):
        yy, xx = np.nonzero((lab_ == i) & changed)
        if len(yy) == 0:
            continue
        crops.append(aligned_box(yy + wy0, xx + wx0, H, W))
    merged = True
    while merged:
        merged = False
        for i in range(len(crops)):
            for j in range(i + 1, len(crops)):
                if overlap(crops[i], crops[j]):
                    p, q = crops[i], crops[j]
                    crops[i] = (min(p[0], q[0]), min(p[1], q[1]), max(p[2], q[2]), max(p[3], q[3]))
                    del crops[j]; merged = True; break
            if merged:
                break
    if len(crops) > 3:
        raise SystemExit(f"{key}: {len(crops)} crops (WorldLit takes three): {crops}")
    full = im.copy()
    full[wy0:wy1, wx0:wx1] = night
    # Power-of-two atlas packing so WebGL hardware BC7 compresses with full trilinear mipmaps (~21 MB VRAM saved).
    # Every crop starts on 32-px multiples from texture bottom-left with >= 32 px replicated border between crops.
    aw, ah, placements = pack_crops_pot(crops)
    atlas = np.zeros((ah, aw, 4), np.uint8)
    at = []
    for (x0, y0, x1, y1), (ax, base) in zip(crops, placements):
        piece = full[y0:y1, x0:x1]
        h, w = piece.shape[:2]
        top = ah - base - h                                          # the piece's top as a PNG row
        up = min(ALIGN, top)
        right = min(ALIGN, aw - (ax + w))
        padded = cv2.copyMakeBorder(piece, up, 0, 0, right, cv2.BORDER_REPLICATE)
        atlas[top - up:top + h, ax:ax + w + right] = padded
        at.append((ax, top, ax + w, top + h))
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(atlas, "RGBA").save(OUT / f"{key}.png", optimize=True)
    cut = int(changed.sum()); sky = int(core.sum())
    print(f"{key}: {file} {W}x{H}; sky {sky} px, changed {cut} px; crops {crops}; atlas {aw}x{ah}")
    if check is not None:
        Path(check).mkdir(parents=True, exist_ok=True)
        bg = np.float32([0.10, 0.13, 0.24])
        for k, (x0, y0, x1, y1) in enumerate(crops):
            def comp(img):
                p = img[y0:y1, x0:x1].astype(np.float32) / 255.0
                return p[..., :3] * p[..., 3:4] + bg * (1 - p[..., 3:4])
            pair = np.concatenate([comp(im), comp(full)], 0)
            Image.fromarray((np.clip(pair, 0, 1) * 255).astype(np.uint8)).save(Path(check) / f"{key}_{k}.png")
    return {"key": key, "plate": f"Assets/Ochrebound/Art/HeroFrame/{file}", "renderer": renderer, "atlas": f"{key}.png",
            "plate_px": [W, H], "atlas_px": [aw, ah], "crops": [int(v) for c in crops for v in c], "at": [int(v) for c in at for v in c]}


def main(check=None):
    meta = {"note": "Night of the Basin: the daylight sky painted inside the street's trees and ironwork, cut for the night "
                    "(tools/art/night_sky_cut.py). Boxes in pixels, top-left origin, four numbers each: x0, y0, x1, y1.", "plates": []}
    for key in PLATES:
        meta["plates"].append(run(key, check))
    (OUT / "skycut.json").write_text(json.dumps(meta, indent=1))


if __name__ == "__main__":
    a = sys.argv[1:]
    main(a[a.index("--check") + 1] if "--check" in a else None)
