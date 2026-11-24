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


if __name__ == "__main__":
    if sys.argv[1] == "input":
        make_input(sys.argv[2])
    elif sys.argv[1] == "key":
        key(sys.argv[2], sys.argv[3])
    elif sys.argv[1] == "flip":
        flip(sys.argv[2], {"idle": G / f"{sys.argv[2]}_idle.mp4", "laugh": G / f"{sys.argv[2]}_laugh.mp4"})
