"""The big people of the cruel upper city (owner, 24 Nov 2026: "the city across the valley is a cruel city of large
people; now and then they notice Ishia and Kai, look at them and laugh"). Staged as the Revamp brief asks (Tier 3,
plane sandwiching): they stand in the valley BEHIND the aqueduct, on the city's own depth (L2, scroll 0.24), so the
stone arches cut their bodies and their shoulders rise over the deck; the hills and sky slide behind them.

    ~/.venvs/ochrebound/bin/python -I tools/art/giants.py input G1     # the far view at the giant's spot -> ChatGPT input
    ~/.venvs/ochrebound/bin/python -I tools/art/giants.py key G1 PAINTING.png   # register ChatGPT's painting -> Flow first frame
    ~/.venvs/ochrebound/bin/python -I tools/art/giants.py flip G1          # Flow clips -> flipbooks (idle + laugh)

The far view is composed from the SHIPPED planes (L0 sky, L1 hills, L2 city) at the camera where the giant stands
mid-frame, at canvas resolution; every giant pixel is later found as the difference between a clip frame and this
clean plate, so only the giant is drawn (in game over L2, same scroll: the baked occlusion by the aqueduct never slides).
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "qa"))
import plane_view as pv  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
G = ROOT / "ArtDirection/giants"
PPM, PAD = 233.0, 200
# name: L2-local centre (global canvas px) of the crop, and the camera that frames it
GIANTS = {"G1": {"cx": 3150, "cam": 28.6}, "G2": {"cx": 4350, "cam": 39.0}}
CW, CH = 1600, 900                       # 16:9 crop at canvas resolution (Flow works in 16:9)
Y0 = 230                                 # canvas row of the crop's top


def far_view(cam):
    """L0+L1+L2 as the camera at `cam` (16:9) sees them, at canvas resolution (233 px per metre)."""
    hf, _ = pv.layers()
    Hm = hf["plate_px"][1] / PPM
    w = int(round(Hm * 16 / 9 * PPM))
    im = pv.render(cam, only=["L0", "L1", "L2"], w=w)
    return im, Hm * 16 / 9 / 2


def crop_box(name):
    g = GIANTS[name]
    hf, _ = pv.layers()
    ref = hf["plate_px"][0] / PPM / 2
    im, half = far_view(g["cam"])
    lx = (g["cx"] - PAD) / PPM
    world = lx + (1 - 0.24) * (g["cam"] - ref)
    sx = int(round((world - (g["cam"] - half)) * PPM))
    x0 = sx - CW // 2
    y0 = Y0 - PAD + int(round((im.shape[0] - hf["plate_px"][1]) / 2))   # screen rows = plate rows
    return im, x0, y0


def make_input(name):
    im, x0, y0 = crop_box(name)
    c = im[y0:y0 + CH, x0:x0 + CW]
    assert c.shape[:2] == (CH, CW), c.shape
    Image.fromarray(c).save(G / f"{name}_input.png")
    json.dump({"screen_x0": x0, "screen_y0": y0, "cam": GIANTS[name]["cam"], "cx": GIANTS[name]["cx"],
               "canvas_x0": GIANTS[name]["cx"] - CW // 2, "canvas_y0": Y0, "size": [CW, CH]},
              open(G / f"{name}_input.json", "w"), indent=1)
    print(f"{name}: {G / f'{name}_input.png'} ({CW}x{CH}), screen x0 {x0}")


def _lab(img):
    return cv2.cvtColor(np.clip(img, 0, 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)


def key(name, painting):
    """ChatGPT's painting (the far view + the giant) registered onto the clean far view; saved as the Flow first frame
    (1280x720, the same framing) and the giant's own matte (what differs from the clean view, one connected body)."""
    inp = np.asarray(Image.open(G / f"{name}_input.png").convert("RGB"))
    p0 = np.asarray(Image.open(painting).convert("RGB"))
    H, W = inp.shape[:2]
    big = cv2.resize(p0, (int(round(p0.shape[1] * H / p0.shape[0])), H), interpolation=cv2.INTER_LANCZOS4)
    sift = cv2.SIFT_create(8000)
    k1, d1 = sift.detectAndCompute(cv2.cvtColor(big, cv2.COLOR_RGB2GRAY), None)
    k0, d0 = sift.detectAndCompute(cv2.cvtColor(inp, cv2.COLOR_RGB2GRAY), None)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.72 * n.distance]
    M, inl = cv2.estimateAffinePartial2D(np.float32([k1[m.queryIdx].pt for m in good]), np.float32([k0[m.trainIdx].pt for m in good]),
                                         method=cv2.RANSAC, ransacReprojThreshold=2.5)
    reg = cv2.warpAffine(big, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT)
    a = giant_matte(reg, inp)
    # outside the giant the frame is the clean view exactly (so the clips start from the game's own pixels)
    out = (reg.astype(np.float32) * a[..., None] + inp.astype(np.float32) * (1 - a[..., None])).astype(np.uint8)
    Image.fromarray(out).save(G / f"{name}_key_full.png")
    Image.fromarray(cv2.resize(out, (1280, 720), interpolation=cv2.INTER_AREA)).save(G / f"{name}_key.png")
    np.save(G / f"{name}_matte.npy", a)
    print(f"{name}: registered {int(inl.sum())}/{len(good)}, scale {np.hypot(M[0, 0], M[0, 1]):.4f}; giant {int((a > 0.5).sum())} px")


def giant_matte(img, clean, thresh=9.0):
    d = np.linalg.norm(_lab(img) - _lab(clean), axis=2)
    d = cv2.GaussianBlur(d, (0, 0), 1.2)
    m = (d > thresh).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    n, lab_, st, _ = cv2.connectedComponentsWithStats(m, 8)
    if n > 1:
        big = 1 + int(np.argmax(st[1:, 4]))
        keep = [i for i in range(1, n) if i == big or st[i, 4] > 0.02 * st[big, 4]]
        m = np.isin(lab_, keep).astype(np.uint8)
    hh, ww = m.shape
    ff = m.copy(); mk = np.zeros((hh + 2, ww + 2), np.uint8); cv2.floodFill(ff, mk, (0, 0), 1)
    m = m | (1 - ff)
    return np.clip(cv2.GaussianBlur(m.astype(np.float32), (0, 0), 1.2) * 1.3, 0, 1)


def flip(name, clips, scale=0.6, fps=24):
    """Flow clips (each starting and ending on the key) -> the giant's flipbook: frames at 24 fps, stabilised on the
    clean view, the giant alone (difference from the clean view: the aqueduct painted in front of him stays the
    plane's), premultiplied, tightly cropped with offsets, at `scale` (he is far and hazy)."""
    import sys as _s
    _s.path.insert(0, str(Path(__file__).resolve().parent))
    import flipbook as fb
    import hero_frame_grade as hg
    clean = np.asarray(Image.open(G / f"{name}_input.png").convert("RGB"))
    H, W = clean.shape[:2]
    meta = json.loads((G / f"{name}_input.json").read_text())
    out_dir = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks" / f"giant_{name}"
    if out_dir.exists():
        for f in out_dir.rglob("*.png"):
            f.unlink()
    out_dir.mkdir(parents=True, exist_ok=True)
    keym = np.load(G / f"{name}_matte.npy") > 0.5
    static = ~cv2.dilate(keym.astype(np.uint8), np.ones((121, 121), np.uint8)).astype(bool)
    res = {"version": 2, "fps": fps, "kind": "giant", "scale": scale, "size_px": [W, H],
           "canvas_x0": meta["canvas_x0"], "canvas_y0": meta["canvas_y0"], "loops": [], "seams": {}}
    for k, clip in clips.items():
        fr = [cv2.resize(f, (W, H), interpolation=cv2.INTER_CUBIC) for f in fb.frames_of(clip, fps)]
        if len(fr) > 2 and np.abs(fr[-1].astype(np.int16) - fr[0].astype(np.int16)).mean() < 2.0:
            fr = fr[:-1]
        fr = fb.stabilise_to(fr, clean, static)
        fr = fb.colour_lock(fr, clean, static)
        files, offs, sizes, comps = [], [], [], []
        (out_dir / k).mkdir(exist_ok=True)
        for i, f in enumerate(fr):
            a = giant_matte(f, clean)
            comps.append(f.astype(np.float32) * a[..., None] + clean.astype(np.float32) * (1 - a[..., None]))
            ys, xs = np.nonzero(a > 0.004)
            x0, y0, x1, y1 = max(0, xs.min() - 2), max(0, ys.min() - 2), min(W, xs.max() + 3), min(H, ys.max() + 3)
            c = f[y0:y1, x0:x1].astype(np.float32); al = a[y0:y1, x0:x1]
            w_, h_ = max(4, int(round((x1 - x0) * scale))), max(4, int(round((y1 - y0) * scale)))
            cs = cv2.resize(c * al[..., None], (w_, h_), interpolation=cv2.INTER_AREA)
            as_ = cv2.resize(al, (w_, h_), interpolation=cv2.INTER_AREA)
            col = cs / np.maximum(as_[..., None], 1e-4)
            wp, hp = -(-w_ // 4) * 4, -(-h_ // 4) * 4
            img = np.zeros((hp, wp, 4), np.uint8)
            img[hp - h_:, :w_] = np.dstack([np.clip(col, 0, 255), np.clip(as_ * 255, 0, 255)]).astype(np.uint8)
            fn = f"{k}/f_{i:03d}.png"
            Image.fromarray(img).save(out_dir / fn)
            hg.edge_premultiply(out_dir / fn)
            files.append(fn); offs += [int(x0), int(y0)]; sizes += [int(wp), int(hp), int(w_), int(h_)]
        steps = [np.abs(comps[i + 1] - comps[i]).mean() for i in range(len(comps) - 1)]
        res["seams"][k] = {"frames": len(comps), "seam": round(float(np.abs(comps[0] - comps[-1]).mean()), 3),
                           "median_step": round(float(np.median(steps)), 3), "max_step": round(float(np.max(steps)), 3)}
        res["loops"].append({"key": k, "files": files, "offsets": offs, "sizes": sizes})
    (out_dir / f"giant_{name}.json").write_text(json.dumps(res, indent=1))
    print(f"{name}: " + ", ".join(f"{k}: {v['frames']} frames, seam {v['seam']} vs step {v['median_step']}" for k, v in res["seams"].items()))


def _shift_min(lo, lc, r):
    d = np.linalg.norm(lo - lc, axis=2)
    for dy in (-r, 0, r):
        for dx in (-r, 0, r):
            if dx or dy:
                d = np.minimum(d, np.linalg.norm(lo - np.roll(np.roll(lc, dy, 0), dx, 1), axis=2))
    return d


def matte_pair(img, clean, region=None, thr=16, keep_frac=0.02, reach=60):
    """The giant alone from a frame and his clean twin (ChatGPT's same painting without him): strong change (allowing
    the redraw's 3 px nudges), the biggest body plus the pieces seen through the arches under it, holes filled, edges
    following the finer change. Returns (hard matte, change map)."""
    lo, lc = _lab(img), _lab(clean)
    d = _shift_min(lo, lc, 3)
    strong = (cv2.GaussianBlur(d, (0, 0), 2.0) > thr).astype(np.uint8)
    if region is not None:
        strong &= region.astype(np.uint8)
    strong = cv2.morphologyEx(strong, cv2.MORPH_OPEN, np.ones((9, 9), np.uint8))
    n, lb, st, _ = cv2.connectedComponentsWithStats(strong, 8)
    if n < 2:
        return np.zeros(img.shape[:2], np.uint8), d
    big = 1 + int(np.argmax(st[1:, 4]))
    bx0, by0, bw, _ = st[big, :4]
    keep = [big] + [i for i in range(1, n) if i != big and st[i, 4] > max(40, keep_frac * st[big, 4])
                    and st[i, 0] + st[i, 2] > bx0 - reach and st[i, 0] < bx0 + bw + reach and st[i, 1] >= by0 - reach // 2]
    core = np.isin(lb, keep).astype(np.uint8)
    core = cv2.morphologyEx(core, cv2.MORPH_CLOSE, np.ones((15, 15), np.uint8))
    nn, lb2, st2, _ = cv2.connectedComponentsWithStats(1 - core, 8)
    for i in range(1, nn):                               # enclosed holes (not the open sky round him)
        x, y, w, h, ar = st2[i]
        if x > 0 and y > 0 and x + w < core.shape[1] and y + h < core.shape[0] and ar < 0.05 * core.size:
            core[lb2 == i] = 1
    edge = cv2.dilate(core, np.ones((13, 13), np.uint8)).astype(bool) & (cv2.GaussianBlur(d, (0, 0), 1.0) > 10)
    m = cv2.erode(core, np.ones((5, 5), np.uint8)).astype(bool) | edge
    return cv2.morphologyEx(m.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)), d


def decloud(m, img, min_frac=0.01):
    """The Titan only: no cloud in his matte. Cloud is bright, unsaturated and bluish-white; his skin and cloak are a
    warm grey. Then only his body and the pieces of real size."""
    f = img.astype(np.float32) / 255
    L = f @ np.float32([0.299, 0.587, 0.114])
    mx, mn = f.max(2), f.min(2)
    sat = (mx - mn) / np.maximum(mx, 1e-4)
    cloud = (L > 0.74) & (sat < 0.2) & (f[..., 2] >= f[..., 0] - 0.015)
    m = (m > 0) & ~cloud
    m = cv2.morphologyEx(m.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, lb, st, _ = cv2.connectedComponentsWithStats(m, 8)
    if n < 2:
        return m
    big = st[1:, 4].max()
    return np.isin(lb, [i for i in range(1, n) if st[i, 4] >= min_frac * big]).astype(np.uint8)


def _register(src, dst, affine=True):
    sift = cv2.SIFT_create(10000)
    k1, d1 = sift.detectAndCompute(cv2.cvtColor(src, cv2.COLOR_RGB2GRAY), None)
    k0, d0 = sift.detectAndCompute(cv2.cvtColor(dst, cv2.COLOR_RGB2GRAY), None)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.72 * n.distance]
    f = cv2.estimateAffine2D if affine else cv2.estimateAffinePartial2D
    M, inl = f(np.float32([k1[m.queryIdx].pt for m in good]), np.float32([k0[m.trainIdx].pt for m in good]),
               method=cv2.RANSAC, ransacReprojThreshold=2.0)
    return M, int(inl.sum()), len(good)


TD = ROOT / "ArtDirection/titan"
TITAN = {"cam": 22.0, "view_w": 1600, "view_h": 900, "half_h": 3.807, "ref": 3548 / 233.0 / 2, "factor": 0.88}   # ref: the plate's centre x


def _dir(name):
    return TD if name == "T" else G


def pair(name):
    """ChatGPT's giant painting + its clean twin: twin registered onto the painting, the key matte, the painting's
    registration onto the game's own far view (the input), and the colour map from ChatGPT's palette to the game's.
    The Titan ("T") is painted into the whole game view at cam 22 (ArtDirection/titan/T_view22.png)."""
    G = _dir(name)
    A = np.asarray(Image.open(G / f"{name}_chatgpt1.png").convert("RGB"))
    B = np.asarray(Image.open(G / f"{name}_clean1.png").convert("RGB"))
    if B.shape != A.shape:
        B = cv2.resize(B, (A.shape[1], A.shape[0]), interpolation=cv2.INTER_AREA)
    M2, i2, n2 = _register(B, A)
    Bc = cv2.warpAffine(B, M2, (A.shape[1], A.shape[0]), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT)
    Image.fromarray(Bc).save(G / f"{name}_clean_reg.png")
    K, _ = matte_pair(A, Bc, reach=60, keep_frac=0.05 if name == "T" else 0.02)
    if name == "T":
        K = decloud(K, A, 0.05)
    np.save(G / f"{name}_key_matte.npy", K)
    inp = np.asarray(Image.open(G / (f"{name}_view22.png" if name == "T" else f"{name}_input.png")).convert("RGB"))
    big = cv2.resize(A, (int(round(A.shape[1] * inp.shape[0] / A.shape[0])), inp.shape[0]), interpolation=cv2.INTER_AREA)
    S = np.float32([[big.shape[1] / A.shape[1], 0, 0], [0, inp.shape[0] / A.shape[0], 0]])
    M1s, i1, n1 = _register(big, inp, affine=False)
    M1 = (np.vstack([M1s, [0, 0, 1]]) @ np.vstack([S, [0, 0, 1]]))[:2]          # chat frame -> input frame
    Bw = cv2.warpAffine(Bc, M1, (inp.shape[1], inp.shape[0]), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT)
    Kw = cv2.warpAffine(K.astype(np.float32), M1, (inp.shape[1], inp.shape[0])) > 0.5
    # colour: per channel straight line, twin (ChatGPT palette) -> the game's far view, fitted away from the giant
    # on pixels where the two agree in structure, twice with outliers dropped
    far = ~cv2.dilate(Kw.astype(np.uint8), np.ones((41, 41), np.uint8)).astype(bool)
    d = np.linalg.norm(_lab(Bw) - _lab(inp), axis=2)
    use = far & (d < np.percentile(d[far], 60))
    T = []
    for c in range(3):
        x, y = Bw[..., c][use].astype(np.float32), inp[..., c][use].astype(np.float32)
        k, b = np.polyfit(x, y, 1)
        r = np.abs(x * k + b - y); ok = r < 2.5 * r.std()
        k, b = np.polyfit(x[ok], y[ok], 1)
        if k < 0.62:                                     # the haze, but never so flat that his laugh stops reading
            k = 0.62; b = float(y[ok].mean() - k * x[ok].mean())
        T.append([float(k), float(b)])
    meta = json.loads((G / f"{name}_input.json").read_text()) if name != "T" else {"canvas_x0": 0, "canvas_y0": 0, **TITAN}
    meta["size"] = [inp.shape[1], inp.shape[0]]
    meta.update({"twin": {"inliers": i2, "matches": n2}, "to_input": {"inliers": i1, "matches": n1, "M": M1.tolist()},
                 "colour": T, "key_px": int(K.sum())})
    (G / f"{name}_pair.json").write_text(json.dumps(meta, indent=1))
    show = Bw.copy(); show[Kw] = (cv2.warpAffine(A, M1, (inp.shape[1], inp.shape[0]), flags=cv2.INTER_LANCZOS4)[Kw].astype(np.float32)
                                  * np.float32([k for k, _ in T]) + np.float32([b for _, b in T])).clip(0, 255).astype(np.uint8)
    comp = inp.copy(); comp[Kw] = show[Kw]
    Image.fromarray(np.concatenate([inp, comp], 1)).save(G / f"{name}_pair_check.jpg", quality=90)
    print(f"{name}: twin {i2}/{n2}, to game {i1}/{n1}, giant {int(K.sum())} px, colour {T}")


def occluder(inp):
    """The game's own aqueduct in front of a giant, from the game's far view: pale-to-shaded neutral stone in long
    vertical runs (piers, >= 121 px) or long horizontal runs (decks, >= 301 px), at least 5 px thick, below the top
    deck's upper edge (+12 px, so hands resting on the parapet stay in front). Clouds never qualify."""
    f = inp.astype(np.float32) / 255
    L = f @ np.float32([0.299, 0.587, 0.114])
    hsv = cv2.cvtColor(inp, cv2.COLOR_RGB2HSV).astype(np.float32) / 255
    st = ((L > 0.55) & (f[..., 2] - f[..., 0] < 0.06) & (hsv[..., 1] < 0.3)).astype(np.uint8)
    st = cv2.morphologyEx(st, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    sq = np.ones((5, 5), np.uint8)
    vert = cv2.morphologyEx(cv2.morphologyEx(st, cv2.MORPH_OPEN, np.ones((121, 1), np.uint8)), cv2.MORPH_OPEN, sq)
    hor = cv2.morphologyEx(cv2.morphologyEx(st, cv2.MORPH_OPEN, np.ones((1, 301), np.uint8)), cv2.MORPH_OPEN, np.ones((9, 9), np.uint8))
    n, lb, sts, _ = cv2.connectedComponentsWithStats(hor, 8)
    deck = np.isin(lb, [i for i in range(1, n) if sts[i, 2] > 0.4 * hor.shape[1]])        # decks span the view
    top = np.where(deck.any(0), deck.argmax(0), hor.shape[0]).astype(np.float32)
    top = cv2.erode(top.reshape(1, -1), np.ones((1, 41), np.uint8)).ravel()
    rows = np.arange(st.shape[0])[:, None]
    occ = ((vert > 0) | deck) & (rows > top[None, :] + 12)
    return cv2.GaussianBlur(occ.astype(np.float32), (0, 0), 0.8)


def flip2(name, clips, scale=0.5, fps=24):
    """Flow loops (each starting and ending on the ChatGPT painting) -> the giant's flipbook for the builder's
    AddGiants: frames stabilised and colour-locked onto the painting, the giant matted against his clean twin per frame
    (inside a band round the key matte), the matte smoothed over neighbouring frames (no edge flicker), moved into the
    game's far view, graded into its palette, tightly cropped at `scale`."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import flipbook as fb
    import hero_frame_grade as hg
    pj = json.loads((G / f"{name}_pair.json").read_text())
    A = np.asarray(Image.open(G / f"{name}_chatgpt1.png").convert("RGB"))
    Bc = np.asarray(Image.open(G / f"{name}_clean_reg.png").convert("RGB"))
    K = np.load(G / f"{name}_key_matte.npy").astype(np.uint8)
    H, W = A.shape[:2]
    M1 = np.float32(pj["to_input"]["M"]); T = np.float32(pj["colour"])
    IW, IH = pj["size"]
    out_dir = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks" / f"giant_{name}"
    if out_dir.exists():
        for f in out_dir.rglob("*.png"):
            f.unlink()
    out_dir.mkdir(parents=True, exist_ok=True)
    occ = occluder(np.asarray(Image.open(G / f"{name}_input.png").convert("RGB")))
    # only where ChatGPT's own aqueduct also has stone within 9 px: occlusion corrects small misfits, never invents
    Bw = cv2.warpAffine(Bc, M1, (IW, IH), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    fb_ = Bw.astype(np.float32) / 255
    hsv_ = cv2.cvtColor(Bw, cv2.COLOR_RGB2HSV).astype(np.float32) / 255
    tw = ((fb_ @ np.float32([0.299, 0.587, 0.114]) > 0.55) & (fb_[..., 2] - fb_[..., 0] < 0.06) & (hsv_[..., 1] < 0.3))
    occ = occ * cv2.dilate(tw.astype(np.uint8), np.ones((19, 19), np.uint8))
    # and only round the resting silhouette: a hand reaching over the parapet stays in front of it
    Kw = cv2.warpAffine(K.astype(np.float32), M1, (IW, IH)) > 0.5
    occ = occ * cv2.dilate(Kw.astype(np.uint8), np.ones((19, 19), np.uint8))
    region = cv2.dilate(K, np.ones((121, 121), np.uint8)).astype(bool)
    static = ~region
    res = {"version": 2, "fps": fps, "kind": "giant", "scale": scale, "size_px": [IW, IH],
           "canvas_x0": pj["canvas_x0"], "canvas_y0": pj["canvas_y0"], "loops": [], "seams": {}}
    for k, clip in clips.items():
        fr = [cv2.resize(f, (W, H), interpolation=cv2.INTER_AREA) for f in fb.frames_of(clip, fps)]
        fr = fb.stabilise_to(fr, A, static)
        fr = fb.colour_lock(fr, A, static)
        al = []
        for f in fr:
            m, d = matte_pair(f, Bc, region)
            soft = np.clip((cv2.GaussianBlur(d, (0, 0), 0.8) - 7.0) / 9.0, 0, 1)
            a = np.where(cv2.erode(m, np.ones((5, 5), np.uint8)) > 0, 1.0, soft * cv2.dilate(m, np.ones((5, 5), np.uint8)))
            al.append(a.astype(np.float32))
        n = len(al)
        al = [np.median(np.stack([al[(i - 1) % n], al[i], al[(i + 1) % n]]), 0) for i in range(n)]   # the loop wraps
        files, offs, sizes, comps = [], [], [], []
        (out_dir / k).mkdir(exist_ok=True)
        for i, (f, a) in enumerate(zip(fr, al)):
            fw = cv2.warpAffine(f.astype(np.float32), M1, (IW, IH), flags=cv2.INTER_LANCZOS4)
            aw = np.clip(cv2.warpAffine(a, M1, (IW, IH), flags=cv2.INTER_LINEAR), 0, 1) * (1 - occ)
            fw = np.clip(fw * T[:, 0] + T[:, 1], 0, 255)
            comps.append(fw * aw[..., None])
            ys, xs = np.nonzero(aw > 0.004)
            x0, y0, x1, y1 = max(0, xs.min() - 2), max(0, ys.min() - 2), min(IW, xs.max() + 3), min(IH, ys.max() + 3)
            c = fw[y0:y1, x0:x1]; ac = aw[y0:y1, x0:x1]
            w_, h_ = max(4, int(round((x1 - x0) * scale))), max(4, int(round((y1 - y0) * scale)))
            cs = cv2.resize(c * ac[..., None], (w_, h_), interpolation=cv2.INTER_AREA)
            as_ = cv2.resize(ac, (w_, h_), interpolation=cv2.INTER_AREA)
            col = cs / np.maximum(as_[..., None], 1e-4)
            wp, hp = -(-w_ // 4) * 4, -(-h_ // 4) * 4
            img = np.zeros((hp, wp, 4), np.uint8)
            img[hp - h_:, :w_] = np.dstack([np.clip(col, 0, 255), np.clip(as_ * 255, 0, 255)]).astype(np.uint8)
            fn = f"{k}/f_{i:03d}.png"
            Image.fromarray(img).save(out_dir / fn)
            hg.edge_premultiply(out_dir / fn)
            files.append(fn); offs += [int(x0), int(y0)]; sizes += [int(wp), int(hp), int(w_), int(h_)]
        steps = [np.abs(comps[i + 1] - comps[i]).mean() for i in range(len(comps) - 1)]
        res["seams"][k] = {"frames": len(comps), "seam": round(float(np.abs(comps[0] - comps[-1]).mean()), 3),
                           "median_step": round(float(np.median(steps)), 3), "max_step": round(float(np.max(steps)), 3)}
        res["loops"].append({"key": k, "files": files, "offsets": offs, "sizes": sizes})
    (out_dir / f"giant_{name}.json").write_text(json.dumps(res, indent=1))
    print(f"{name}: " + ", ".join(f"{k}: {v['frames']} frames, seam {v['seam']} vs step {v['median_step']} (max {v['max_step']})"
                                  for k, v in res["seams"].items()))


def flip3(name, clips, scale=0.4, key_fps=12, only=None):
    """Flow loops -> keys at `key_fps` + optical flow between consecutive keys, for GiantLit's motion-vector blending
    (owner, 24 Nov: smooth at any frame rate, no bloat). Per loop, every key shares one box (the union of the giant over
    the loop, in the game's far view), so a key, the next key and the flow line up texel for texel. The matte and colour
    work is flip2's. Flow: DIS optical flow on the premultiplied keys, key i -> key i+1 (the last -> the first: the loop
    wraps), at half the key's size, stored as RG (0.5 = still, +-FLOW_MAX key px)."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import flipbook as fb
    import hero_frame_grade as hg
    FLOW_MAX = 24.0
    titan = name == "T"
    G = _dir(name)
    pj = json.loads((G / f"{name}_pair.json").read_text())
    A = np.asarray(Image.open(G / f"{name}_chatgpt1.png").convert("RGB"))
    Bc = np.asarray(Image.open(G / f"{name}_clean_reg.png").convert("RGB"))
    K = np.load(G / f"{name}_key_matte.npy").astype(np.uint8)
    H, W = A.shape[:2]
    M1 = np.float32(pj["to_input"]["M"]); T = np.float32(pj["colour"])
    IW, IH = pj["size"]
    occ = np.zeros((IH, IW), np.float32) if titan else occluder(np.asarray(Image.open(G / f"{name}_input.png").convert("RGB")))
    Bw = cv2.warpAffine(Bc, M1, (IW, IH), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    if not titan:   # only where ChatGPT's own aqueduct ALSO has a pier or deck run there: never a pale patch of sky
        occ = occ * cv2.dilate((occluder(Bw) > 0.5).astype(np.uint8), np.ones((19, 19), np.uint8))
    Kw = cv2.warpAffine(K.astype(np.float32), M1, (IW, IH)) > 0.5
    occ = occ * cv2.dilate(Kw.astype(np.uint8), np.ones((19, 19), np.uint8))
    # the look pivot (neck: the matte's top band's centre, a little down) and the parapet line, in far-view px
    ys, xs = np.nonzero(Kw)
    top = ys.min(); hgt = ys.max() - top
    band = Kw[top:top + max(8, hgt // 6)]
    by, bx = np.nonzero(band)
    neck = (float(bx.mean()), float(top + hgt * 0.28))
    deck_rows = np.nonzero((occ > 0.5).any(1))[0] if not titan else np.array([], int)
    deck_y = float(deck_rows.min()) if len(deck_rows) else float(ys.max())
    out_dir = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks" / f"giant_{name}"
    old_json = json.loads((out_dir / f"giant_{name}.json").read_text()) if only and (out_dir / f"giant_{name}.json").exists() else None
    if out_dir.exists():
        for f in out_dir.rglob("*.png"):
            if not only or f.parent.name in only:
                f.unlink()
    out_dir.mkdir(parents=True, exist_ok=True)
    twin_pier = (occluder(Bw) > 0.5).astype(np.uint8) if not titan else None
    region = cv2.dilate(K, np.ones((241, 241), np.uint8)).astype(bool)      # room for what he lifts, pours, drops
    if titan:   # never below the ridge he leans on: there the near roofs begin, and Flow redraws them every frame
        kyb = np.nonzero(K.any(1))[0].max()
        region[kyb + 15:] = False
    fade = np.ones((IH, IW), np.float32)
    if titan:   # his lower body sinks into the valley's mist: no hard lower edge for the near roofs to slide over
        kt, kb = float(ys.min()), float(ys.max())
        y = np.arange(IH, dtype=np.float32)[:, None]
        r = np.clip((kb - 6 - y) / max(1.0, 0.4 * (kb - kt)), 0, 1)
        fade = np.broadcast_to(r * r * (3 - 2 * r), (IH, IW)).astype(np.float32)
    static = ~region
    if titan:                                         # the Titan's own deep layer: placement in its local metres
        ppm_v = TITAN["view_w"] / (2 * TITAN["half_h"] * TITAN["view_w"] / TITAN["view_h"])
    res = {"version": 3, "fps": key_fps, "kind": "titan" if titan else "giant", "scale": scale,
           "plane": "titan" if titan else "L2", "name": {"G1": "the King", "G2": "the Queen", "T": "the Titan"}.get(name, name), "size_px": [IW, IH], "flow_max_px": FLOW_MAX,
           "canvas_x0": pj["canvas_x0"], "canvas_y0": pj["canvas_y0"], "neck_px": neck, "deck_y_px": deck_y,
           "loops": [], "seams": {}}
    dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    for k, clip in clips.items():
        if only and k not in only:
            continue
        allf = fb.frames_of(clip, 24)
        n = len(allf)
        step = max(1, int(round(24 / key_fps)))
        keys = list(range(0, n, step))
        mids = [keys[j] + step // 2 for j in range(0, len(keys) - 1, 4) if step > 1 and keys[j] + step // 2 < n]
        use = sorted(set(keys) | set(mids))
        fr = {i: f for i, f in zip(use, fb.colour_lock(fb.stabilise_to(
            [cv2.resize(allf[i], (W, H), interpolation=cv2.INTER_AREA) for i in use], A, static), A, static))}
        del allf
        al = {}
        seen = {}                                     # where this frame shows ChatGPT's own stone (the giant is behind it)
        hw, hh = W // 2, H // 2                       # the matte at half size: the keys are drawn at 0.4 anyway
        Bs = cv2.resize(Bc, (hw, hh), interpolation=cv2.INTER_AREA)
        Rs = cv2.resize(region.astype(np.uint8), (hw, hh), interpolation=cv2.INTER_NEAREST).astype(bool)
        for i, f in fr.items():
            fs = cv2.resize(f, (hw, hh), interpolation=cv2.INTER_AREA)
            m, d = matte_pair(fs, Bs, Rs, keep_frac=0.004, reach=150 if titan else 100)
            if titan:
                m = decloud(m, fs)
            soft = np.clip((cv2.GaussianBlur(d, (0, 0), 0.6) - 7.0) / 9.0, 0, 1)
            a = np.where(cv2.erode(m, np.ones((3, 3), np.uint8)) > 0, 1.0, soft * cv2.dilate(m, np.ones((3, 3), np.uint8))).astype(np.float32)
            al[i] = cv2.resize(a, (W, H), interpolation=cv2.INTER_LINEAR)
            seen[i] = cv2.resize((d < 10).astype(np.uint8), (W, H), interpolation=cv2.INTER_NEAREST)
        nk_ = len(keys)                                   # the matte smoothed over neighbouring keys (the loop wraps)
        smooth = {keys[j]: np.median(np.stack([al[keys[(j - 1) % nk_]], al[keys[j]], al[keys[(j + 1) % nk_]]]), 0) for j in range(nk_)}
        al.update(smooth)
        cols, alps = [], []
        for i in keys:
            fw = cv2.warpAffine(fr[i].astype(np.float32), M1, (IW, IH), flags=cv2.INTER_LANCZOS4)
            if titan:
                occ_i = occ
            else:   # the game's pier hides him only where ChatGPT's own pier still shows in this frame (he is behind it)
                sw = cv2.warpAffine(seen[i], M1, (IW, IH), flags=cv2.INTER_NEAREST)
                occ_i = occ * cv2.dilate(sw & twin_pier, np.ones((19, 19), np.uint8))
            aw = np.clip(cv2.warpAffine(al[i], M1, (IW, IH), flags=cv2.INTER_LINEAR), 0, 1) * (1 - occ_i) * fade
            cols.append(np.clip(fw * T[:, 0] + T[:, 1], 0, 255)); alps.append(aw)
        union = np.max(np.stack(alps), 0) > 0.004
        yy, xx = np.nonzero(union)
        x0, y0, x1, y1 = max(0, xx.min() - 3), max(0, yy.min() - 3), min(IW, xx.max() + 4), min(IH, yy.max() + 4)
        w_, h_ = int(round((x1 - x0) * scale)), int(round((y1 - y0) * scale))
        wp, hp = -(-w_ // 4) * 4, -(-h_ // 4) * 4
        (out_dir / k).mkdir(exist_ok=True)
        files, flows, small = [], [], []
        for j, (c, a) in enumerate(zip(cols, alps)):
            cc = c[y0:y1, x0:x1]; ac = a[y0:y1, x0:x1]
            cs = cv2.resize(cc * ac[..., None], (w_, h_), interpolation=cv2.INTER_AREA)
            as_ = cv2.resize(ac, (w_, h_), interpolation=cv2.INTER_AREA)
            col = cs / np.maximum(as_[..., None], 1e-4)
            img = np.zeros((hp, wp, 4), np.uint8)
            img[hp - h_:, :w_] = np.dstack([np.clip(col, 0, 255), np.clip(as_ * 255, 0, 255)]).astype(np.uint8)
            fn = f"{k}/k_{j:03d}.png"
            Image.fromarray(img).save(out_dir / fn)
            hg.edge_premultiply(out_dir / fn)
            files.append(fn)
            small.append(img.astype(np.float32))
        nk = len(small)
        for j in range(nk):
            a_, b_ = small[j], small[(j + 1) % nk]
            ga = cv2.cvtColor(np.clip(a_[..., :3] * a_[..., 3:] / 255, 0, 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
            gb = cv2.cvtColor(np.clip(b_[..., :3] * b_[..., 3:] / 255, 0, 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
            flow = dis.calc(ga, gb, None)                                        # key px, a -> b
            fh = cv2.resize(flow, (wp // 2, hp // 2), interpolation=cv2.INTER_AREA)
            enc = np.clip(fh / FLOW_MAX * 0.5 + 0.5, 0, 1)
            rg = np.zeros((hp // 2, wp // 2, 4), np.uint8)
            rg[..., 0] = (enc[..., 0] * 255 + 0.5).astype(np.uint8)
            rg[..., 1] = (255 - (enc[..., 1] * 255 + 0.5)).astype(np.uint8)     # texture v runs up, image rows down
            rg[..., 3] = 255
            fn = f"{k}/f_{j:03d}.png"
            Image.fromarray(rg).save(out_dir / fn)
            flows.append(fn)
        # quality: the blended midpoint of each pair against the true in-between frame (24 fps), per pixel mean
        errs = []
        for j in range(nk - 1):
            mid = keys[j] + step // 2
            if step < 2 or mid >= n or mid not in fr:
                continue
            fw = cv2.warpAffine(fr[mid].astype(np.float32), M1, (IW, IH), flags=cv2.INTER_LANCZOS4)
            if titan:
                occ_m = occ
            else:
                sw = cv2.warpAffine(seen[mid], M1, (IW, IH), flags=cv2.INTER_NEAREST)
                occ_m = occ * cv2.dilate(sw & twin_pier, np.ones((19, 19), np.uint8))
            aw = np.clip(cv2.warpAffine(al[mid], M1, (IW, IH), flags=cv2.INTER_LINEAR), 0, 1) * (1 - occ_m) * fade
            truth = cv2.resize(np.clip(fw * T[:, 0] + T[:, 1], 0, 255)[y0:y1, x0:x1] * aw[y0:y1, x0:x1, None], (w_, h_), interpolation=cv2.INTER_AREA)
            a_, b_ = small[j], small[j + 1]
            ga = cv2.cvtColor(np.clip(a_[..., :3] * a_[..., 3:] / 255, 0, 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
            gb = cv2.cvtColor(np.clip(b_[..., :3] * b_[..., 3:] / 255, 0, 255).astype(np.uint8), cv2.COLOR_RGB2GRAY)
            fl = dis.calc(ga, gb, None)
            gx, gy = np.meshgrid(np.arange(wp, dtype=np.float32), np.arange(hp, dtype=np.float32))
            pa = a_[..., :3] * a_[..., 3:] / 255; pb = b_[..., :3] * b_[..., 3:] / 255
            wa = cv2.remap(pa, gx - fl[..., 0] * 0.5, gy - fl[..., 1] * 0.5, cv2.INTER_LINEAR)
            wb = cv2.remap(pb, gx + fl[..., 0] * 0.5, gy + fl[..., 1] * 0.5, cv2.INTER_LINEAR)
            blend = (wa + wb) / 2; naive = (pa + pb) / 2
            tr = np.zeros_like(blend); tr[hp - h_:, :w_] = truth
            errs.append((float(np.abs(blend - tr).mean()), float(np.abs(naive - tr).mean())))
        e = np.array(errs) if errs else np.zeros((1, 2))
        res["seams"][k] = {"keys": nk, "frames_24": n, "flow_mid_error": round(float(e[:, 0].mean()), 3),
                           "crossfade_mid_error": round(float(e[:, 1].mean()), 3)}
        entry = {"key": k, "laugh": k.startswith("laugh"), "files": files, "flows": flows,
                 "box": [int(x0), int(y0), int(x1 - x0), int(y1 - y0)], "tex": [int(wp), int(hp), int(w_), int(h_)]}
        if titan:   # the box's top-left: where the view at cam 22 shows it, minus where the layer sits then
            half_w = TITAN["half_h"] * TITAN["view_w"] / TITAN["view_h"]
            xw = TITAN["cam"] - half_w + x0 / ppm_v
            yw = 2 * TITAN["half_h"] - y0 / ppm_v
            entry["local_m"] = [xw - TITAN["factor"] * (TITAN["cam"] - TITAN["ref"]), yw]
        res["loops"].append(entry)
        print(f"{name} {k}: {nk} keys of {n} frames, box {x1 - x0}x{y1 - y0} -> {wp}x{hp}; mid-frame error flow "
              f"{res['seams'][k]['flow_mid_error']} vs crossfade {res['seams'][k]['crossfade_mid_error']}", flush=True)
    if titan:
        res.update({"layer_factor": TITAN["factor"], "ppm_tex": ppm_v * scale})
    if old_json:                                      # a partial rebuild keeps the other loops as they were
        keep = [lp for lp in old_json["loops"] if lp["key"] not in only]
        res["loops"] = sorted(keep + res["loops"], key=lambda lp: lp["key"])
        res["seams"] = {**{k: v for k, v in old_json.get("seams", {}).items() if k not in only}, **res["seams"]}
    (out_dir / f"giant_{name}.json").write_text(json.dumps(res, indent=1))


def piers(inp):
    """The aqueduct's piers alone (the vertical stone runs below its deck, as occluder() finds them)."""
    f = inp.astype(np.float32) / 255
    L = f @ np.float32([0.299, 0.587, 0.114])
    hsv = cv2.cvtColor(inp, cv2.COLOR_RGB2HSV).astype(np.float32) / 255
    st = ((L > 0.55) & (f[..., 2] - f[..., 0] < 0.06) & (hsv[..., 1] < 0.3)).astype(np.uint8)
    st = cv2.morphologyEx(st, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    vert = cv2.morphologyEx(cv2.morphologyEx(st, cv2.MORPH_OPEN, np.ones((121, 1), np.uint8)), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    return vert > 0


def aqueduct_parts(inp):
    """The aqueduct in front of a giant, split by what may ever pass in front of it (owner, 25 Nov 2026: zero rigid or
    impossible overlaps). A giant stands BEHIND the aqueduct: its piers and every deck below the top one ALWAYS hide him
    (nothing he does can bring him through the arcade). Only the top deck, the parapet he leans on, may have his hands,
    forearms or what he pours lying over it, and only where the clip itself shows them there. The 12 rows above the
    parapet's upper edge never occlude (fingers on the coping). Returns (always, band) as soft masks."""
    f = inp.astype(np.float32) / 255
    L = f @ np.float32([0.299, 0.587, 0.114])
    hsv = cv2.cvtColor(inp, cv2.COLOR_RGB2HSV).astype(np.float32) / 255
    st = ((L > 0.55) & (f[..., 2] - f[..., 0] < 0.06) & (hsv[..., 1] < 0.3)).astype(np.uint8)
    st = cv2.morphologyEx(st, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    vert = cv2.morphologyEx(cv2.morphologyEx(st, cv2.MORPH_OPEN, np.ones((121, 1), np.uint8)), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8)) > 0
    hor = cv2.morphologyEx(cv2.morphologyEx(st, cv2.MORPH_OPEN, np.ones((1, 301), np.uint8)), cv2.MORPH_OPEN, np.ones((9, 9), np.uint8))
    n, lb, sts, _ = cv2.connectedComponentsWithStats(hor, 8)
    deck = np.isin(lb, [i for i in range(1, n) if sts[i, 2] > 0.4 * hor.shape[1]])
    h, w = deck.shape
    top = np.where(deck.any(0), deck.argmax(0), h)
    top = cv2.erode(top.astype(np.float32).reshape(1, -1), np.ones((1, 41), np.uint8)).ravel().astype(int)
    rows = np.arange(h)[:, None]
    # the top deck: from its upper edge down through the contiguous deck run (with a 6 px tolerance for mortar lines)
    run = deck.astype(np.uint8)
    run = cv2.morphologyEx(run, cv2.MORPH_CLOSE, np.ones((7, 1), np.uint8)).astype(bool)
    below_top = rows >= top[None, :]
    first_gap = np.where((~run & below_top).any(0), np.argmax(~run & below_top, 0), h)
    band = (rows >= top[None, :]) & (rows < first_gap[None, :]) & deck.any(0)[None, :]
    keep = rows > top[None, :] + 12
    always = (vert | deck) & ~band & keep           # piers and lower decks: always in front of him
    band = band & keep                              # the top deck (piers' heads included): only where the clip says
    soft = lambda m: cv2.GaussianBlur(m.astype(np.float32), (0, 0), 0.8)
    return soft(always), soft(band)


def aqueduct_depth(img, tag):
    """The aqueduct (and anything else as near) in a far view, from Depth Anything V2 (small, ONNX, local): the arcade
    a giant stands behind reads near and flat; the hills, the town and the sky seen through its arches read far (owner,
    25 Nov 2026: zero impossible overlaps; the pale-and-neutral stone test also took the pale clouds for stone, so the
    King's robe had square bites where clouds were). Split by Otsu above the sky; the near masses only (no specks).
    Returns (always, band) like aqueduct_parts: the top deck band (from the parapet's upper edge down through the deck's
    thickness) may show his hands or what he pours where the clip says so; everything else near always hides him."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import plate_layers as pl
    tmp = G / f"_depth_{tag}.png"; out = G / f"_depth_{tag}.npy"
    Image.fromarray(img).save(tmp)
    pl.depth(str(tmp), out)
    d = np.load(out); tmp.unlink()
    v = d[d > 0.2]
    t, _ = cv2.threshold((v * 255).astype(np.uint8).reshape(-1, 1), 0, 255, cv2.THRESH_BINARY + cv2.THRESH_OTSU)
    near = (d > t / 255.0).astype(np.uint8)
    near = cv2.morphologyEx(near, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n, lb, st, _ = cv2.connectedComponentsWithStats(near, 8)
    near = np.isin(lb, [i for i in range(1, n) if st[i, 4] > 0.002 * near.size])
    h, w = near.shape
    rows = np.arange(h)[:, None]
    has = near.any(0)
    top = np.where(has, near.argmax(0), h)
    # the deck's thickness: in columns with an opening under the deck, from the top edge to the first far row below it
    below = rows >= top[None, :]
    gap = np.where((~near & below).any(0), np.argmax(~near & below, 0), h)
    th = gap - top
    ok = has & (th > 4) & (th < h // 3)
    deck = int(np.median(th[ok])) if ok.any() else 40
    # only the highest deck is his parapet: a column whose near top is a lower deck (the upper arcade there recedes
    # behind him or is absent) gets no band, its lower deck always hides him
    top_ref = float(np.percentile(top[has], 20)) if has.any() else 0.0
    at_top = has & (top < top_ref + 30)
    band = near & (rows >= top[None, :]) & (rows < top[None, :] + deck + 3) & at_top[None, :]
    keep = rows > top[None, :] + 12
    soft = lambda m: cv2.GaussianBlur(m.astype(np.float32), (0, 0), 0.8)
    return soft(near & ~band & keep), soft(band & keep)


def _bleed(rgb, a, thr=0.5):
    """Straight colour carried outward from the solid interior (push-pull: normalised blurs at growing radii), so a 4:2:0
    video never fringes a soft edge with the colour of nothing. With thr near 1 it also replaces the colour of every
    partly covered edge pixel (a matte edge keeps the clip's own sky mixed in: decontaminated, 25 Nov 2026)."""
    have = (a > thr).astype(np.float32)
    out = rgb.copy(); filled = have > 0
    H_, W_ = have.shape
    for sg in (1.5, 3, 6, 12, 24, 48, 96):
        if sg <= 6:      # the edge band, where 4:2:0 chroma actually reads: exact
            w = cv2.GaussianBlur(have, (0, 0), sg)
            c = cv2.GaussianBlur(rgb * have[..., None], (0, 0), sg)
        else:            # the far fill only ever lies under zero coverage: computed small (25 Nov 2026: 1.8 s -> 0.2 s a frame)
            f = 4 if sg <= 12 else 8
            sm = lambda x: cv2.resize(x, (max(1, W_ // f), max(1, H_ // f)), interpolation=cv2.INTER_AREA)
            w = cv2.resize(cv2.GaussianBlur(sm(have), (0, 0), sg / f), (W_, H_), interpolation=cv2.INTER_LINEAR)
            c = cv2.resize(cv2.GaussianBlur(sm(rgb * have[..., None]), (0, 0), sg / f), (W_, H_), interpolation=cv2.INTER_LINEAR)
        ok = (~filled) & (w > 1e-3)
        out[ok] = c[ok] / w[ok, None]
        filled |= ok
    if not filled.all():
        out[~filled] = out[filled].mean(0) if filled.any() else 0.5
    return out


def extend_hem(aw, fw, always, deck_y, y_lim, rows_src=48, ref=None):
    """The King's and Queen's robes reach the lower deck (25 Nov 2026, the live audit D-02/D-03): Flow faded their hems
    into mist halfway down the top tier's openings, so through the arches they ended in mid-air over the far valley.
    They stand on the aqueduct's lower deck behind the top tier: in every column of a frame where the robe is solid in
    the openings, the robe is carried down from its lowest solid rows to the first stone below (the lower deck or a pier,
    `always`), which then hides the end. Returns (alpha, colour).

    How it is carried (25 Nov 2026, owner's QA: "Queen lower-hem blue specks/zigzag"): below the knees a robe falls
    straight, so each column keeps its own robe colour (a median along its fold, 8-40 rows above the hem: the last rows
    are Flow's mist) straight down: the folds keep their slant for ~12 rows and then hang vertically, softening a little
    with depth and shading toward the deck. The carrying starts 10 rows above the hem and eases in over 14 rows. Only the
    paper's fine grain (a 0.7 px high-pass, clipped) comes from the rows above. The first version mirrored the last 48
    rows back and forth, which turned every slanted fold and border band into a zigzag of chevrons. A piece's outermost
    columns take the colour a few px inside it, so the clip's sky at a robe's outline can never run down as a blue streak.

    `ref` (a dict, empty on the loops' first frame, the rest pose): that frame's carried robe is kept per column; in a later
    frame, a column where something hangs lower than the robe's own hem (the King's bucket on its rope, a hand, poured
    water) keeps that thing and shows the resting robe behind it, instead of carrying the thing's own colour down to the
    deck as a dark slab (25 Nov 2026, seen in the King's water loop)."""
    IH, IW = aw.shape
    rows = np.arange(IH)[:, None]
    s = (aw > 0.97) & (rows > deck_y + 40)
    has = s.any(0)
    if has.sum() < 8:
        return aw, fw
    hem = np.where(has, IH - 1 - np.argmax(s[::-1], 0), -1)
    alw = always > 0.5
    out_a, out_c = aw.copy(), fw.copy()
    # every column: what hangs in front of the robe has robe below it, so the lowest solid row is the hem (or a thing
    # lying lower, such as a fallen loaf, which then only reaches the deck it lies on)
    cols, spans = [], {}
    for x in np.nonzero(has)[0]:
        h = int(hem[x])
        if h - 4 - rows_src < deck_y:
            continue
        col = alw[h + 1:y_lim, x]
        stop = h + 1 + (int(np.argmax(col)) + 4 if col.any() else y_lim - h - 1)
        stop = min(stop, y_lim)
        if stop - (h - 3) <= 0:
            continue
        cols.append(int(x)); spans[int(x)] = (h, stop)
    if not cols:
        return aw, fw
    cols = np.array(cols)
    # runs of neighbouring columns = one piece of robe seen through one opening
    runs, start = [], cols[0]
    for a_, b_ in zip(cols[:-1], cols[1:]):
        if b_ != a_ + 1:
            runs.append((start, a_)); start = b_
    runs.append((start, cols[-1]))
    ff = fw.astype(np.float32)
    # each piece's folds slant: the horizontal shift that best maps the piece's row 12 above the hem onto its last row
    slope = np.zeros(IW, np.float32)
    for r0, r1 in runs:
        if r1 - r0 < 12:
            continue
        hs = [spans[int(x)][0] for x in range(r0, r1 + 1) if int(x) in spans]
        hr = int(np.median(hs))
        a_row = ff[hr - 4, r0:r1 + 1].mean(1); b_row = ff[hr - 16, r0:r1 + 1].mean(1)
        best = (1e18, 0)
        for d in range(-10, 11):
            if abs(d) >= len(a_row) - 4:
                continue
            e_ = np.mean((a_row[d:] - b_row[:len(b_row) - d]) ** 2) if d >= 0 else np.mean((a_row[:d] - b_row[-d:]) ** 2)
            if e_ < best[0]:
                best = (e_, d)
        slope[r0:r1 + 1] = best[1] / 12.0
    # the robe's colour for a column: a robust mean ALONG its fold over rows 8-40 above the hem (the last rows are Flow's
    # mist: carried from there, the robe went pale below one line and read as see-through)
    base = np.zeros((IW, 3), np.float32); hemc = np.zeros((IW, 3), np.float32); w = np.zeros(IW, np.float32)
    for x in cols:
        h = spans[int(x)][0]
        js = np.arange(8, 41)
        ys_ = h - 4 - js; xs_ = np.clip(np.round(x - slope[x] * js).astype(int), 0, IW - 1)
        okj = (ys_ > deck_y + 2) & (aw[ys_, xs_] > 0.97)
        if okj.sum() >= 6:
            base[x] = np.median(ff[ys_[okj], xs_[okj]], 0)
        else:
            base[x] = np.median(ff[max(0, h - 15):h - 3, x], 0)
        hemc[x] = np.median(ff[max(0, h - 7):h - 3, x], 0); w[x] = 1.0
    # a piece's 6 outermost columns on each side take the colour 7 px inside (the outline can carry the clip's sky)
    for r0, r1 in runs:
        if r1 - r0 >= 20:
            for arr in (base, hemc):
                arr[r0:r0 + 6] = arr[r0 + 7]; arr[r1 - 5:r1 + 1] = arr[r1 - 7]
    def smooth(sig):
        k = cv2.getGaussianKernel(int(sig * 6) | 1, sig).ravel()
        num = np.stack([np.convolve(base[:, c] * w, k, "same") for c in range(3)], 1)
        den = np.convolve(w, k, "same")[:, None]
        return num / np.maximum(den, 1e-6)
    b_near, b_far = smooth(1.0), smooth(3.0)
    top = 255.0 if float(fw.max()) > 1.5 else 1.0
    # the paper's fine grain only (a 0.7 px high-pass, clipped to +-2 %): no fold line or border band survives in it, so
    # carrying it back and forth makes no pattern
    grain = np.clip(ff - cv2.GaussianBlur(ff, (0, 0), 0.7), -0.02 * top, 0.02 * top)
    # each piece's folds keep their slant for a few rows and then fall straight (no kink at the hem)
    lo_, hi_ = np.zeros(IW, int), np.full(IW, IW - 1)
    for r0, r1 in runs:
        lo_[r0:r1 + 1] = r0; hi_[r0:r1 + 1] = r1
    L = 12.0
    UP = 10                      # the carrying begins this many rows above the hem: the robe's last rows are Flow's mist
    first = ref is not None and not ref
    for x in cols:
        h, stop = spans[int(x)]
        if ref and int(x) in ref and h > ref[int(x)][0] + 6:
            # something hangs below the robe's own hem here: it stays, and the resting robe is behind it
            rh, r0, rc = ref[int(x)]
            r1 = min(r0 + len(rc), stop, IH)
            if r1 > r0:
                ah = np.clip(aw[r0:r1, x], 0, 1)[:, None]
                out_c[r0:r1, x] = ff[r0:r1, x] * ah + rc[:r1 - r0] * (1 - ah)
                out_a[r0:r1, x] = 1.0
            continue
        h = max(int(deck_y) + 8 + UP, h - UP)
        n = stop - (h - 3)
        k = np.arange(n); t = (k / max(1, n))[:, None]
        m = k % (2 * rows_src); m = np.where(m < rows_src, m, 2 * rows_src - 1 - m)
        shade = 1.0 - 0.12 * t
        # where this row's fold came from at the hem: x minus the slant run out over ~L rows
        xs = np.clip(x - slope[x] * L * (1 - np.exp(-k / L)), lo_[x], hi_[x])      # never outside its own piece
        x0_ = np.floor(xs).astype(int); x1_ = np.minimum(x0_ + 1, IW - 1); fx = (xs - x0_)[:, None]
        bn = b_near[x0_] * (1 - fx) + b_near[x1_] * fx
        bf = b_far[x0_] * (1 - fx) + b_far[x1_] * fx
        c = (bn * (1 - t) + bf * t) * shade + grain[(h - 4) - m, x]
        # the painted robe eases into the carried one over 14 rows (smoothstep), so no line marks where it begins and
        # the hem's band of mist is gone
        e = np.clip((k + 1) / 14.0, 0, 1); e = (e * e * (3 - 2 * e))[:, None]
        orig = np.where((aw[h - 3:stop, x] > 0.97)[:, None], ff[h - 3:stop, x], c)
        c = orig * (1 - e) + c * e
        out_c[h - 3:stop, x] = np.clip(c, 0, top)
        out_a[h - 3:stop, x] = 1.0
        if first:
            ref[int(x)] = (spans[int(x)][0], h - 3, out_c[h - 3:stop, x].astype(np.float32).copy())
    return out_a, out_c


def body_only(m, core):
    """The Titan only (25 Nov 2026, owner: "no floating objects in the sky"): keep the pieces of a frame's matte that
    belong to his body (a component, after a 5 px opening breaks hair-thin bridges, that touches his resting core);
    a sail, a leaf, a speck of cloud or anything else the clip changed away from him is dropped."""
    o = cv2.morphologyEx(m.astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n, lb, _, _ = cv2.connectedComponentsWithStats(o, 8)
    keep = np.zeros(n, bool)
    keep[np.unique(lb[(core > 0) & (o > 0)])] = True
    keep[0] = False
    body = cv2.dilate(keep[lb].astype(np.uint8), np.ones((7, 7), np.uint8))
    return (m.astype(np.uint8) & body).astype(np.uint8)


def giant_tidy(m, core, region_h):
    """The King and the Queen (25 Nov 2026, owner: "no quad box borders, no floating objects"): keep the body (pieces
    touching his resting core) and the real things held out or let fall (pieces of 120+ px within 60 px of the body);
    drop specks, and any piece the region's rim cuts (a sliver of a prop half outside reads as a straight-edged shard)."""
    m = m.astype(np.uint8)
    n, lb, st, _ = cv2.connectedComponentsWithStats(m, 8)
    if n < 2:
        return m
    body_ids = set(np.unique(lb[(core > 0) & (m > 0)]).tolist()) - {0}
    body = np.isin(lb, list(body_ids)).astype(np.uint8)
    near = cv2.dilate(body, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (121, 121))) > 0
    rim = region_h & ~(cv2.erode(region_h.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0)
    keep = np.zeros(n, bool)
    for i in range(1, n):
        if i in body_ids:
            keep[i] = True
            continue
        if st[i, 4] < 120:
            continue
        x, y, w, h = st[i, :4]
        comp = lb[y:y + h, x:x + w] == i
        if near[y:y + h, x:x + w][comp].any() and not rim[y:y + h, x:x + w][comp].any():
            keep[i] = True
    return keep[lb].astype(np.uint8)


def box_guard(IH, IW, box, ramp=10.0):
    """Coverage 0 on a video box's own border rows and columns, 1 from `ramp` px inside: nothing he does can ever end
    on a straight box line (25 Nov 2026)."""
    x0, y0, x1, y1 = box
    g = np.zeros((IH, IW), np.float32)
    yy, xx = np.mgrid[y0:y1, x0:x1].astype(np.float32)
    d = np.minimum.reduce([xx - x0, x1 - 1 - xx, yy - y0, y1 - 1 - yy])
    g[y0:y1, x0:x1] = np.clip(d / ramp, 0, 1)
    return g


def titan_gate(m0, K):
    """The Titan's silhouette gate at the matte's half resolution (25 Nov 2026), from his resting matte m0: his outline
    descends from the crown on both sides like the massif it is, so any spike standing above that descent (the tip of
    a cloud Flow redrew against his shoulder, a sail) is outside him. Measured on every shipped loop: nothing of him
    ever rises above the resting outline except the head (21 px when he roars), so the shoulders get 3 px of play and
    the head band 20 px (40 at full size). Returns a soft 0..1 map."""
    H, W = m0.shape
    cols = m0.any(0)
    top = np.where(cols, m0.argmax(0), H).astype(np.float32)
    xs = np.nonzero(cols)[0]
    apex = int(xs[np.argmin(top[xs])])
    prof = top.copy()
    prof[apex:] = np.maximum.accumulate(prof[apex:])                  # descending to the right
    prof[:apex + 1] = np.maximum.accumulate(prof[:apex + 1][::-1])[::-1]   # ... and to the left
    # and no bump narrower than 41 columns (82 px at full size) stands on that descent: a grey opening of his height
    # keeps the head (150+ columns) and every slope, and drops a plateau of cloud resting on a shoulder
    import scipy.ndimage as nd
    prof = H - nd.grey_opening(H - prof, size=41, mode="nearest")
    Kh = cv2.resize(K, (W, H), interpolation=cv2.INTER_NEAREST)
    ky = np.nonzero(Kh.any(1))[0]; kt, kb = ky.min(), ky.max()
    ktop = np.where(Kh.any(0), Kh.argmax(0), H)
    # and never above the KEY matte's outline where it has one (25 Nov 2026): the twin has bare sky beside his
    # shoulders and Flow repaints that sky in another texture, so a frame's own difference can take in a strip of sky
    # and cloud as a flat ledge on a shoulder; the key matte (painting vs twin, both ChatGPT's) follows the real slope.
    # Its narrow dips (a few columns the twin happened to match) are closed first, so it never cuts real cloak.
    kc = Kh.any(0)
    kprof = (H - nd.grey_closing(H - ktop.astype(np.float32), size=9, mode="nearest")).astype(np.float32)
    prof = np.where(kc & cols, np.maximum(prof, kprof), prof)
    hx = np.nonzero(ktop < kt + 0.35 * (kb - kt))[0]
    x = np.arange(W)
    margin = np.where((x >= hx.min() - 10) & (x <= hx.max() + 10), 20.0, 2.0).astype(np.float32)
    margin = cv2.GaussianBlur(margin.reshape(1, -1), (0, 0), 6).ravel()
    lim = prof - margin
    yy = np.arange(H, dtype=np.float32)[:, None]
    gate = np.clip((yy - lim[None, :] + 2.0) / 3.0, 0, 1).astype(np.float32)
    shoulders = (yy < kt + 0.62 * (kb - kt)) & ((x < hx.min() - 10) | (x > hx.max() + 10))[None, :]
    return gate, shoulders


def cloud_px(img):
    """decloud()'s colour test on its own: bright, unsaturated, not warmer than blue (a cloud; his cloak is a blue-grey
    of L ~0.67, saturation ~0.19, blue 36/255 over red)."""
    f = img.astype(np.float32) / 255
    L = f @ np.float32([0.299, 0.587, 0.114])
    mx, mn = f.max(2), f.min(2)
    return (L > 0.74) & ((mx - mn) / np.maximum(mx, 1e-4) < 0.2) & (f[..., 2] >= f[..., 0] - 0.015)


def titan_tidy(m, shoulders, cloud=None):
    """His matte made whole (25 Nov 2026): hairline cracks closed and enclosed holes filled (the range must never
    flicker through his cloak), and on his shoulder slopes anything thinner than 7 px (14 at full size) opened away
    (a sliver of redrawn cloud lying along the slope). The head band is left exactly as the clip draws it."""
    m = cv2.morphologyEx(m.astype(np.uint8), cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (11, 11)))
    ff = m.copy(); cv2.floodFill(ff, np.zeros((m.shape[0] + 2, m.shape[1] + 2), np.uint8), (0, 0), 1)
    m = m | (ff == 0).astype(np.uint8)
    o = cv2.morphologyEx(m, cv2.MORPH_OPEN, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (7, 7)))
    m = np.where(shoulders, o, m).astype(np.uint8)
    if cloud is not None:
        # after the closing (which re-fills a notch), a cloud lying on a shoulder slope is cut again: a flat pale
        # ledge with a vertical drop stood on his right shoulder in Play mode, 25 Nov 2026 (titan_footprint.py)
        m[shoulders & cloud] = 0
        o = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        o = cv2.morphologyEx(o, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))     # no 1-px crack left in his cloak
        m = np.where(shoulders, o, m).astype(np.uint8)
    return m


def near_roofs(Bw, y_from, y_to):
    """Rows where the painting's NEAR roofs begin, per column of the game's view (25 Nov 2026): terracotta tiles (warm,
    saturated) in the twin between the Titan's mouth and his box's lower edge. Those roofs are the old quarter's, in
    front of him; the game draws its own, so his mist bank must end above them and never carry their tiles."""
    hsv = cv2.cvtColor(Bw, cv2.COLOR_RGB2HSV)
    warm = (hsv[..., 0] < 22) & (hsv[..., 1] > 90) & (hsv[..., 2] > 60)
    warm[:int(y_from)] = False; warm[int(y_to):] = False
    warm = cv2.morphologyEx(warm.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    top = np.where(warm.any(0), warm.argmax(0), Bw.shape[0]).astype(np.float32)
    # a soft hollow, never a notch: the lowest-reaching neighbour within 25 px, then eased along x
    import scipy.ndimage as nd
    top = nd.grey_erosion(top, size=51, mode="nearest")
    return cv2.GaussianBlur(top.reshape(1, -1), (0, 0), 10).ravel()


def titan_body(Kw, box_bottom, seed=11, roof_top=None):
    """The Titan's lower body in the game's view (25 Nov 2026): returns (hull, fade).
    hull: the convex hull of his massif below the mouth, so the band of valley mist his hands rest on is whole (no
    holes where the twin happened to agree, no vertical step where the change map stopped), its slanted sides feathered.
    fade: his coverage, solid down past his chin and hands, dissolving into the valley mist along an uneven cloud-bank
    contour (three octaves along x, a soft 2D field) that only ever pulls the boundary UP: it reaches 0 at least 8 px
    above the box's lower edge, so no straight line can ever show."""
    IH, IW = Kw.shape
    ys, xs = np.nonzero(Kw)
    kt, kb = int(ys.min()), int(ys.max()); h = float(kb - kt)
    rng = np.random.default_rng(seed)
    y0 = int(kt + 0.62 * h)
    pts = np.column_stack(np.nonzero(Kw[y0:]))[:, ::-1].astype(np.int32); pts[:, 1] += y0
    hull = np.zeros((IH, IW), np.uint8); cv2.fillConvexPoly(hull, cv2.convexHull(pts), 1); hull[:y0] = 0
    hull = np.clip(cv2.distanceTransform(hull, cv2.DIST_L2, 5) / 10.0, 0, 1).astype(np.float32)
    x = np.arange(IW, dtype=np.float32)
    n1 = np.zeros(IW, np.float32)
    for wl, a in ((233.0, 0.55), (101.0, 0.3), (47.0, 0.15)):
        n1 += a * np.sin(2 * np.pi * x / wl + rng.uniform(0, 2 * np.pi))
    n1 = (n1 - n1.min()) / max(1e-6, n1.max() - n1.min())                       # 0..1
    N = cv2.GaussianBlur(rng.standard_normal((IH, IW)).astype(np.float32), (0, 0), 6)
    N = (np.clip(N / (N.std() + 1e-6), -2, 2) + 2) / 4                            # 0..1
    yy = np.arange(IH, dtype=np.float32)[:, None]
    zero0 = min(kb + 0.03 * h, box_bottom - 8.0)
    zero = np.full(IW, zero0, np.float32)
    if roof_top is not None:
        zero = np.minimum(zero, roof_top - 2.0)
    full = np.minimum(kb - 0.15 * h, zero - 0.12 * h)
    lift = 0.08 * h * n1[None, :] + 0.05 * h * N                                 # only ever upward
    # above a near roof the bank is already lifted: there the noise may lift it 8 px at most (his hand stays whole)
    cap = np.where(zero < zero0 - 1.0, 8.0, 1e6).astype(np.float32)
    cap = cv2.GaussianBlur(cap.clip(0, 60).reshape(1, -1), (0, 0), 8).ravel()
    lift = np.minimum(lift, cap[None, :])
    t = np.clip((zero[None, :] - lift - yy) / (zero - full)[None, :], 0, 1)
    return hull, (t * t * (3 - 2 * t)).astype(np.float32)


# loops that end better a few frames early: the frame that matches the shared rest drawing best (tools/qa/book_seams.py,
# 25 Nov 2026: Flow's 1080p export of T_laugh_stare ends on an upscaler jump, 1.3x the loop's p95 step)
TRIM = {("T", "laugh_stare"): 182,
        # 25 Nov 2026 (session e5c13219): the new Titan loops settle back onto the key ~20 frames before Flow's 1080p
        # export ends, then its last frames jitter (5-7/255 vs frame 0): each ends on its best-matching frame
        # (0.87-1.03x the loop's own p95 step), and the 0.35 s fade to the rest drawing carries the rest
        ("T", "help_hum"): 169, ("T", "help_listen"): 177, ("T", "help_shelter"): 169, ("T", "help_watch"): 167,
        ("T", "laugh_grin"): 169, ("T", "laugh_roar"): 171}


def video(name, clips, scale=0.94):
    """Flow loops -> the clip's OWN 24 fps frames, matted and occluded, as a packed video (owner, 24-25 Nov 2026:
    "the original video's quality and motion as it is, nothing manipulated"; "crisp 1080p"): colour (straight, edges
    bled) over alpha (sRGB-encoded grey), H.264, one file per loop in StreamingAssets/giants, plus the rest pose (the
    loops' shared first frame) as a sprite in the key convention. At `scale` 0.94 the frames carry the far plane's own
    density (219 px/m), so a 1080p or 1440p screen never upsamples them. The depth rule is aqueduct_parts()."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import subprocess
    import tempfile
    import flipbook as fb
    import hero_frame_grade as hg
    import ink_soften
    titan = name == "T"
    G = _dir(name)
    pj = json.loads((G / f"{name}_pair.json").read_text())
    A = np.asarray(Image.open(G / f"{name}_chatgpt1.png").convert("RGB"))
    Bc = np.asarray(Image.open(G / f"{name}_clean_reg.png").convert("RGB"))
    K = np.load(G / f"{name}_key_matte.npy").astype(np.uint8)
    H, W = A.shape[:2]
    M1 = np.float32(pj["to_input"]["M"]); T = np.float32(pj["colour"])
    IW, IH = pj["size"]
    Bw = cv2.warpAffine(Bc, M1, (IW, IH), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT)
    if titan:
        always = band = np.zeros((IH, IW), np.float32); twin_struct = None
    else:
        # the game's far view as it ships now (the planes after every repaint); the registration is unchanged
        view = G / f"{name}_view_now.png"
        inp = np.asarray(Image.open(view if view.exists() else G / f"{name}_input.png").convert("RGB"))
        always, band = aqueduct_depth(inp, f"{name}_game")
        tw_a, tw_b = aqueduct_depth(Bw, f"{name}_twin")
        twin_struct = ((tw_a + tw_b) > 0.5).astype(np.uint8)
    region = cv2.dilate(K, np.ones((241, 241), np.uint8)).astype(bool)
    if titan:
        kyb = np.nonzero(K.any(1))[0].max(); region[kyb + 15:] = False
    else:   # (25 Nov 2026) a round reach of 180 px: a square one cut the Queen's ewer and fan along straight lines
        region = cv2.dilate(K, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (361, 361))).astype(bool)
    static = ~region
    Kw = cv2.warpAffine(K.astype(np.float32), M1, (IW, IH)) > 0.5
    ys, xs = np.nonzero(Kw)
    top = ys.min(); hgt = ys.max() - top
    by, bx = np.nonzero(Kw[top:top + max(8, hgt // 6)])
    neck = (float(bx.mean()), float(top + hgt * 0.28))
    deck_rows = np.nonzero((always + band > 0.5).any(1))[0] if not titan else np.array([], int)
    deck_y = float(deck_rows.min()) if len(deck_rows) else float(ys.max())
    fade = np.ones((IH, IW), np.float32); hull = None
    # one box for every loop: the giant's whole reach (the matte never leaves `region`), in the game's view
    Rw = cv2.warpAffine(region.astype(np.uint8), M1, (IW, IH), flags=cv2.INTER_NEAREST) > 0
    yy, xx = np.nonzero(Rw)
    x0, y0, x1, y1 = max(0, xx.min()), max(0, yy.min()), min(IW, xx.max() + 1), min(IH, yy.max() + 1)
    gate = None   # the Titan (25 Nov 2026): his silhouette gate, hull and mist-bank fade, made from his resting matte
    guard = box_guard(IH, IW, (x0, y0, x1, y1)) if not titan else None
    w_, h_ = int(round((x1 - x0) * scale)), int(round((y1 - y0) * scale))
    wp, hp = -(-w_ // 16) * 16, -(-h_ // 16) * 16
    sa = ROOT / "unity/Ochrebound/Assets/StreamingAssets/giants"; sa.mkdir(parents=True, exist_ok=True)
    out_dir = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks" / f"giant_{name}"
    out_dir.mkdir(parents=True, exist_ok=True)
    hw, hh = W // 2, H // 2
    Bs = cv2.resize(Bc, (hw, hh), interpolation=cv2.INTER_AREA)
    Rs = cv2.resize(region.astype(np.uint8), (hw, hh), interpolation=cv2.INTER_NEAREST).astype(bool)
    Kcore = cv2.erode(cv2.resize(K, (hw, hh), interpolation=cv2.INTER_NEAREST), np.ones((9, 9), np.uint8))
    srgb = lambda x: np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, 1), 1 / 2.4) - 0.055)
    res = {"version": 4, "kind": "titan" if titan else "giant", "fps": 24, "scale": scale,
           "plane": "titan" if titan else "L2", "name": {"G1": "the King", "G2": "the Queen", "T": "the Titan"}.get(name, name),
           "size_px": [IW, IH], "canvas_x0": pj["canvas_x0"], "canvas_y0": pj["canvas_y0"], "neck_px": neck, "deck_y_px": deck_y,
           "box": [int(x0), int(y0), int(x1 - x0), int(y1 - y0)], "tex": [wp, hp, w_, h_], "loops": []}
    if titan:
        half_w = TITAN["half_h"] * TITAN["view_w"] / TITAN["view_h"]
        ppm_v = TITAN["view_w"] / (2 * half_w)
        res["local_m"] = [TITAN["cam"] - half_w + x0 / ppm_v - TITAN["factor"] * (TITAN["cam"] - TITAN["ref"]), 2 * TITAN["half_h"] - y0 / ppm_v]
        res.update({"layer_factor": TITAN["factor"], "ppm_tex": ppm_v * scale})
    rest_done = False
    hem_ref = {}                  # extend_hem's carried robe on the rest pose (the first loop's first frame)
    for k, clip in clips.items():
        cap = cv2.VideoCapture(str(clip)); src_fps = cap.get(cv2.CAP_PROP_FPS) or 24.0
        raw = []
        while True:
            ok, f = cap.read()
            if not ok:
                break
            raw.append(cv2.cvtColor(f, cv2.COLOR_BGR2RGB))
        cap.release()
        src_w, src_h = raw[0].shape[1], raw[0].shape[0]
        raw = raw[:TRIM.get((name, k), len(raw))]
        fr = [cv2.resize(f, (W, H), interpolation=cv2.INTER_AREA) for f in raw]; del raw
        fr = fb.colour_lock(fb.stabilise_to(fr, A, static), A, static)
        al = []
        for f in fr:
            fs = cv2.resize(f, (hw, hh), interpolation=cv2.INTER_AREA)
            m, d = matte_pair(fs, Bs, Rs, keep_frac=0.004, reach=150 if titan else 100)
            if not titan:
                m = giant_tidy(m, Kcore, Rs)
            if titan:
                m = body_only(decloud(m, fs), Kcore)
                if gate is None:
                    gate, shoulders = titan_gate(m, K)
                m = titan_tidy((m.astype(np.float32) * gate > 0.5).astype(np.uint8), shoulders, cloud_px(fs))
                if hull is None:
                    # solid past his chin and hands, then an uneven bank of valley mist, never a straight line; the
                    # hull spans his resting matte and the key matte, so no vertical step is left at either end
                    m0w = cv2.warpAffine(cv2.resize(m.astype(np.float32), (W, H), interpolation=cv2.INTER_LINEAR), M1, (IW, IH)) > 0.5
                    mouth = float(np.nonzero(Kw.any(1))[0].min() + 0.6 * np.ptp(np.nonzero(Kw.any(1))[0]))
                    hull, fade = titan_body(Kw | m0w, float(y1), roof_top=near_roofs(Bw, mouth, y1))
            soft = np.clip((cv2.GaussianBlur(d, (0, 0), 0.6) - 7.0) / 9.0, 0, 1)
            a = np.where(cv2.erode(m, np.ones((3, 3), np.uint8)) > 0, 1.0, soft * cv2.dilate(m, np.ones((3, 3), np.uint8))).astype(np.float32)
            seen = (d < 10).astype(np.uint8)
            al.append((a, seen))
        n = len(fr)
        tmp = Path(tempfile.mkdtemp(prefix=f"giant_{name}_{k}_", dir="/tmp/claude-1000"))
        covered = []
        for i in range(n):
            a = np.median(np.stack([al[(i - 1) % n][0], al[i][0], al[(i + 1) % n][0]]), 0)
            a = cv2.resize(a, (W, H), interpolation=cv2.INTER_LINEAR)
            fw = cv2.warpAffine(fr[i].astype(np.float32), M1, (IW, IH), flags=cv2.INTER_LANCZOS4)
            aw = np.clip(cv2.warpAffine(a, M1, (IW, IH), flags=cv2.INTER_LINEAR), 0, 1)
            if hull is not None:
                # the hull fills his lower body only under the frame's own outline (25 Nov 2026, the live audit D-01:
                # where a clip's shoulder sat lower than the resting one, the hull's straight side stood above it as an
                # opaque wedge of the clip's sky)
                fm = aw > 0.5
                topc = np.where(fm.any(0), fm.argmax(0), IH)
                under = cv2.GaussianBlur((np.arange(IH)[:, None] >= topc[None, :]).astype(np.float32), (0, 0), 1.0)
                aw = np.maximum(aw, hull * under)
            aw = aw * fade
            if guard is not None:
                aw = aw * guard
            if not titan:
                aw, fw = extend_hem(aw, fw, always, deck_y, y1 - 12, ref=hem_ref)
            if not titan:
                sw = cv2.warpAffine(cv2.resize(al[i][1], (W, H), interpolation=cv2.INTER_NEAREST), M1, (IW, IH), flags=cv2.INTER_NEAREST)
                occ = np.clip(always + band * cv2.dilate(sw & twin_struct, np.ones((19, 19), np.uint8)), 0, 1)
                covered.append(float((aw * always > 0.5).sum()))
                aw = aw * (1 - occ)
            col = np.clip(fw * T[:, 0] + T[:, 1], 0, 255) / 255
            cc, ac = col[y0:y1, x0:x1], aw[y0:y1, x0:x1]
            cs = cv2.resize(cc * ac[..., None], (w_, h_), interpolation=cv2.INTER_AREA)
            as_ = np.clip(cv2.resize(ac, (w_, h_), interpolation=cv2.INTER_AREA), 0, 1)
            straight = cs / np.maximum(as_[..., None], 1e-4)
            # restrained outlines (owner, 24-25 Nov 2026: only Kai and Ishia keep their hero ink)
            straight = ink_soften.soften(np.dstack([np.clip(straight, 0, 1), as_]).astype(np.float32), ink_soften.STRENGTH["giant"])[..., :3]
            # the Titan's edge pixels take his own colour, not the clip's sky (25 Nov 2026, the live audit D-01: a
            # blue-grey band around his crest and shoulders, darker than the game's sky)
            straight = _bleed(np.clip(straight, 0, 1), as_, 0.92)
            pc_ = np.zeros((hp, wp, 3), np.float32); pa_ = np.zeros((hp, wp), np.float32)
            pc_[hp - h_:, :w_] = straight; pa_[hp - h_:, :w_] = as_
            pc_[:hp - h_] = pc_[hp - h_:hp - h_ + 1]; pc_[:, w_:] = pc_[:, w_ - 1:w_]
            packed = np.concatenate([pc_, np.repeat(srgb(pa_)[..., None], 3, 2)], 0)
            Image.fromarray((np.clip(packed, 0, 1) * 255 + 0.5).astype(np.uint8)).save(tmp / f"{i:04d}.png")
            if i == 0 and not rest_done:
                rgba = np.dstack([pc_, pa_])
                rp = out_dir / "rest.png"
                Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(rp)
                hg.edge_premultiply(rp)
                rest_done = True
        del fr, al
        dst = sa / f"{name}_{k}.mp4"
        cmd = ["ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(tmp / "%04d.png"),
               "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
               "-c:v", "libx264", "-preset", "slow", "-crf", "12", "-tune", "animation", "-profile:v", "high",
               "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv",
               "-movflags", "+faststart", "-an", str(dst)]
        subprocess.run(cmd, check=True)
        for p_ in tmp.glob("*.png"):
            p_.unlink()
        tmp.rmdir()
        res["loops"].append({"key": k, "laugh": k.startswith("laugh"), "file": f"giants/{dst.name}", "frames": n,
                             "src": [src_w, src_h], "bytes": dst.stat().st_size})
        print(f"{name} {k}: {n} frames from {src_w}x{src_h} -> {wp}x{hp} (x2 packed), {dst.stat().st_size // 1024} KB; "
              f"pier-covering px removed per frame max {max(covered) if covered else 0:.0f}", flush=True)
    # a run over some of the loops keeps the others (25 Nov 2026: a one-loop repack had left only that loop listed)
    jp = out_dir / f"giant_{name}_video.json"
    if jp.exists():
        old = json.loads(jp.read_text())
        if old.get("box") == res["box"] and old.get("tex") == res["tex"]:
            done = {l["key"] for l in res["loops"]}
            res["loops"] = sorted([l for l in old.get("loops", []) if l["key"] not in done] + res["loops"], key=lambda l: l["key"])
    jp.write_text(json.dumps(res, indent=1))
    return res


def audit(name, clips, every=4):
    """Depth gate (owner, 25 Nov 2026: "the King laughs and comes close while the bridge stays rigid, overlapping in the
    wrong visual relationship: that class of overlap must never happen"). A giant stands BEHIND the aqueduct, so no part
    of him may ever cover one of its piers: per sampled frame, the share of the clip's own piers (inside the giant's
    reach) that his matte covers. A clip whose giant walks through the arcade scores high and is rejected."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import flipbook as fb
    G = _dir(name)
    pj = json.loads((G / f"{name}_pair.json").read_text())
    A = np.asarray(Image.open(G / f"{name}_chatgpt1.png").convert("RGB"))
    Bc = np.asarray(Image.open(G / f"{name}_clean_reg.png").convert("RGB"))
    K = np.load(G / f"{name}_key_matte.npy").astype(np.uint8)
    H, W = A.shape[:2]
    region = cv2.dilate(K, np.ones((241, 241), np.uint8)).astype(bool)
    static = ~region
    hw, hh = W // 2, H // 2
    Bs = cv2.resize(Bc, (hw, hh), interpolation=cv2.INTER_AREA)
    Rs = cv2.resize(region.astype(np.uint8), (hw, hh), interpolation=cv2.INTER_NEAREST).astype(bool)
    P = piers(Bs) & Rs
    out = {}
    sheet = []
    for k, clip in clips.items():
        allf = fb.frames_of(clip, 24)
        use = list(range(0, len(allf), every))
        fr = fb.colour_lock(fb.stabilise_to([cv2.resize(allf[i], (W, H), interpolation=cv2.INTER_AREA) for i in use], A, static), A, static)
        del allf
        worst, wi, wimg = 0.0, 0, None
        cov = []
        for i, f in zip(use, fr):
            fs = cv2.resize(f, (hw, hh), interpolation=cv2.INTER_AREA)
            m, _ = matte_pair(fs, Bs, Rs, keep_frac=0.004, reach=100)
            c = float((m.astype(bool) & P).sum()) / max(1, int(P.sum()))
            cov.append(c)
            if c > worst:
                worst, wi = c, i
                show = fs.copy(); show[m.astype(bool) & P] = (255, 0, 255); wimg = show
        out[k] = {"max": round(worst, 4), "frame": wi, "mean": round(float(np.mean(cov)), 4)}
        print(f"{name} {k}: piers covered max {worst * 100:.1f} % (frame {wi}), mean {np.mean(cov) * 100:.1f} %", flush=True)
        if wimg is not None:
            sheet.append(cv2.resize(wimg, (640, int(640 * hh / hw))))
    if sheet:
        Image.fromarray(np.concatenate(sheet, 0)).save(G / f"{name}_audit.jpg", quality=85)
    (G / f"{name}_audit.json").write_text(json.dumps(out, indent=1))
    return out


if __name__ == "__main__":
    if sys.argv[1] == "audit":
        audit(sys.argv[2], {p.stem.split("_", 1)[1]: p for p in sorted(_dir(sys.argv[2]).glob(f"{sys.argv[2]}_*.mp4"))
                            if len(sys.argv) < 4 or p.stem.split("_", 1)[1] in sys.argv[3].split(",")})
        raise SystemExit
    if sys.argv[1] == "view_now":
        # the giant's far view as the planes ship NOW (after every repaint), same crop as its input: what the
        # depth occluder is cut against, so the stone that hides him is the stone the game draws
        for nm in sys.argv[2].split(","):
            im, x0, y0 = crop_box(nm)
            c = im[y0:y0 + CH, x0:x0 + CW]
            assert c.shape[:2] == (CH, CW), c.shape
            Image.fromarray(c).save(G / f"{nm}_view_now.png")
            print(nm, "view_now", c.shape)
        raise SystemExit
    if sys.argv[1] == "video":
        sel = sys.argv[3].split(",") if len(sys.argv) > 3 else None
        clips = {p.stem.split("_", 1)[1]: p for p in sorted(_dir(sys.argv[2]).glob(f"{sys.argv[2]}_*.mp4"))}
        video(sys.argv[2], {k: v for k, v in clips.items() if not sel or k in sel})
        raise SystemExit
    if sys.argv[1] == "input":
        make_input(sys.argv[2])
    elif sys.argv[1] == "key":
        key(sys.argv[2], sys.argv[3])
    elif sys.argv[1] == "flip":
        flip(sys.argv[2], {"idle": G / f"{sys.argv[2]}_idle.mp4", "laugh": G / f"{sys.argv[2]}_laugh.mp4"})
    elif sys.argv[1] == "pair":
        pair(sys.argv[2])
    elif sys.argv[1] == "flip3":
        flip3(sys.argv[2], {p.stem.split("_", 1)[1]: p for p in sorted(_dir(sys.argv[2]).glob(f"{sys.argv[2]}_*.mp4"))},
              scale=0.8 if sys.argv[2] == "T" else 0.4, only=sys.argv[3].split(",") if len(sys.argv) > 3 else None)
    elif sys.argv[1] == "flip2":
        flip2(sys.argv[2], {"idle": G / f"{sys.argv[2]}_idle.mp4", "laugh": G / f"{sys.argv[2]}_laugh.mp4"})
