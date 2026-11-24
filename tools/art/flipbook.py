"""A painted actor's motion as a hand-made-looking flipbook (owner, 23 Nov: only the stiff rigs; Omni 1.2 Flash in Google
Flow, first frame = last frame = the actor's own crop, so the clip loops):

    ~/.venvs/ochrebound/bin/python -I tools/art/flipbook.py smith  CLIP.mp4
    ~/.venvs/ochrebound/bin/python -I tools/art/flipbook.py porter CLIP.mp4

  1. frames at 12 fps over the clip; the last one dropped when it repeats the first (the loop never stutters)
  2. every frame stabilised onto frame 0 (OpenCV ECC, euclidean, on the static region), so the background never swims
  3. colour locked: a per-channel linear fit of each frame's static region onto the graded plate (or frame 0)
  4. the matte:
       smith  - the clip is his own corner of the painting: the moving region (the largest temporal change against
                frame 0 over the loop), grown, closed and feathered, united with his painted silhouette, so only he and
                what he moves (hammer, sparks, apron) is drawn over the plate; the rest stays the plate's own pixels
       porter - the clip is him on a plain backdrop: keyed off the backdrop colour (soft Lab distance, guided-filtered)
  5. edge bleed + premultiplied alpha in linear light (hero_frame_grade.edge_premultiply: no halo, no shimmer)
  6. Art/HeroFrame/flipbooks/<name>/f_NN.png + <name>.json (fps, frame count, where it sits on the plate, feet)
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hero_frame_grade as hg  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
FPS = 12


def frames_of(clip):
    cap = cv2.VideoCapture(str(clip)); src_fps = cap.get(cv2.CAP_PROP_FPS) or 24.0
    n = int(cap.get(cv2.CAP_PROP_FRAME_COUNT)); dur = n / src_fps
    want = [int(round(i * src_fps / FPS)) for i in range(int(dur * FPS))]
    out, i, k = [], 0, 0
    while True:
        ok, f = cap.read()
        if not ok:
            break
        if k < len(want) and i == want[k]:
            out.append(cv2.cvtColor(f, cv2.COLOR_BGR2RGB)); k += 1
        i += 1
    if len(out) > 2 and np.abs(out[-1].astype(np.float32) - out[0].astype(np.float32)).mean() < 6.0:
        out = out[:-1]                                   # the clip ends on its first frame: drop the repeat
    return out


def stabilise(fr, static):
    ref = cv2.cvtColor(fr[0], cv2.COLOR_RGB2GRAY).astype(np.float32) / 255
    out = [fr[0]]
    for f in fr[1:]:
        g = cv2.cvtColor(f, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255
        M = np.eye(2, 3, dtype=np.float32)
        try:
            _, M = cv2.findTransformECC(ref, g, M, cv2.MOTION_EUCLIDEAN, (cv2.TERM_CRITERIA_EPS | cv2.TERM_CRITERIA_COUNT, 80, 1e-5), static.astype(np.uint8), 5)
        except cv2.error:
            pass
        out.append(cv2.warpAffine(f, M, (f.shape[1], f.shape[0]), flags=cv2.INTER_LINEAR + cv2.WARP_INVERSE_MAP, borderMode=cv2.BORDER_REFLECT))
    return out


def colour_lock(fr, target, static):
    res = []
    for f in fr:
        o = f.astype(np.float32).copy()
        for c in range(3):
            x, y = f[..., c][static].astype(np.float32), target[..., c][static].astype(np.float32)
            a = np.cov(x, y)[0, 1] / max(np.var(x), 1e-3)
            a = float(np.clip(a, 0.8, 1.25))
            o[..., c] = f[..., c] * a + (y.mean() - a * x.mean())
        res.append(np.clip(o, 0, 255).astype(np.uint8))
    return res


def guided(I, p, r=6, eps=1e-3):
    mI = cv2.boxFilter(I, -1, (r, r)); mp = cv2.boxFilter(p, -1, (r, r))
    a = (cv2.boxFilter(I * p, -1, (r, r)) - mI * mp) / (cv2.boxFilter(I * I, -1, (r, r)) - mI * mI + eps)
    b = mp - a * mI
    return np.clip(cv2.boxFilter(a, -1, (r, r)) * I + cv2.boxFilter(b, -1, (r, r)), 0, 1)


def pad_to_4(d, meta):
    """Frames padded with empty pixels to sides in multiples of 4 (right and top: the bottom-left anchor and the feet
    stay put), so the GPU block-compresses them (the frames import without mipmaps: they are shown near their own
    size, and a mip chain of odd sizes would keep them raw RGBA32)."""
    for f in sorted(d.glob("f_*.png")):
        a = np.asarray(Image.open(f).convert("RGBA")); h, w = a.shape[:2]
        H, W = -(-h // 4) * 4, -(-w // 4) * 4
        if (H, W) == (h, w):
            continue
        out = np.zeros((H, W, 4), np.uint8); out[H - h:, :w] = a
        Image.fromarray(out).save(f)
    if "size_px" in meta and meta.get("size_px"):
        w, h = meta["size_px"]; H, W = -(-h // 4) * 4, -(-w // 4) * 4
        if "feet_px" in meta:
            meta["feet_px"] = float(meta["feet_px"]) + (H - h)
        meta["size_px"] = [W, H]


def save(name, fr, alpha, meta):
    d = ART / "flipbooks" / name; d.mkdir(parents=True, exist_ok=True)
    for f in d.glob("f_*.png"):
        f.unlink()
    for i, (f, a) in enumerate(zip(fr, alpha)):
        p = d / f"f_{i:02d}.png"
        Image.fromarray(np.dstack([f, (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)])).save(p)
        hg.edge_premultiply(p)
    meta.update({"fps": FPS, "frames": len(fr), "files": [f"f_{i:02d}.png" for i in range(len(fr))]})
    pad_to_4(d, meta)
    (d / f"{name}.json").write_text(json.dumps(meta, indent=1))
    print(name, len(fr), "frames", meta)


def smith(clip):
    box = json.loads((ROOT / "cinematic/opening/flip_smith_frame.json").read_text())["box_plate_px"]
    bw, bh = box[2] - box[0], box[3] - box[1]
    plate = np.asarray(Image.open(ROOT / "ArtDirection/plate_12_x2.png").convert("RGB"))[box[1]:box[3], box[0]:box[2]]
    fr = [cv2.resize(f, (bw, bh), interpolation=cv2.INTER_AREA) for f in frames_of(clip)]
    # the moving region over the whole loop (against frame 0), before stabilising (it only grows the static set's margin)
    diff = np.max([np.abs(f.astype(np.int16) - fr[0].astype(np.int16)).max(2) for f in fr], 0)
    moving = cv2.morphologyEx((diff > 22).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(moving, 8)
    moving = np.isin(lab, [i for i in range(1, n) if st[i, 4] > 60]).astype(np.uint8)
    # his painted silhouette (the cut-out from the split) on this crop
    p2 = json.loads((ART / "Panel2/panel2.json").read_text())
    r = p2["sprites"]["blacksmith"]["rect_px"]; sx0, sy0 = r[0] - 200 - box[0], r[1] - 200 - box[1]
    s = np.asarray(Image.open(ROOT / "ArtDirection/panel2/S_blacksmith.png").convert("RGBA"))[..., 3] > 40
    sil = np.zeros((bh, bw), np.uint8)
    y0, x0 = max(0, sy0), max(0, sx0); y1, x1 = min(bh, sy0 + s.shape[0]), min(bw, sx0 + s.shape[1])
    sil[y0:y1, x0:x1] = s[y0 - sy0:y1 - sy0, x0 - sx0:x1 - sx0]
    env = cv2.dilate(np.maximum(moving, sil), np.ones((15, 15), np.uint8))
    env = cv2.morphologyEx(env, cv2.MORPH_CLOSE, np.ones((31, 31), np.uint8))
    static = (cv2.dilate(env, np.ones((41, 41), np.uint8)) == 0)
    fr = stabilise(fr, static)
    fr = colour_lock(fr, plate, static)
    a = cv2.GaussianBlur(env.astype(np.float32), (0, 0), 6)
    a = np.clip((a - 0.15) / 0.7, 0, 1)
    # the blows: the frames where the moving region suddenly brightens (the sparks off the iron); the forge light
    # flashes on them (the clip draws its own sparks, so no particles are added)
    lum = np.array([(cv2.cvtColor(f, cv2.COLOR_RGB2GRAY).astype(np.float32) * (env > 0)).sum() / max(1, (env > 0).sum()) for f in fr])
    jump = np.r_[0, np.diff(lum)]
    bursts = []
    for i in np.argsort(-jump):
        if jump[i] <= 1.0 or len(bursts) >= 4:
            break
        if all(abs(int(i) - b) >= 6 for b in bursts):
            bursts.append(int(i))
    # only what the matte covers is kept (texture memory in the browser): every frame cropped to the matte's box
    ys, xs = np.nonzero(a > 0.01)
    cx0, cy0, cx1, cy1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
    fr = [f[cy0:cy1, cx0:cx1] for f in fr]; a = a[cy0:cy1, cx0:cx1]
    box = [box[0] + cx0, box[1] + cy0, box[0] + cx1, box[1] + cy1]
    save("smith", fr, [a] * len(fr), {"plate_box_px": box, "kind": "in_place", "bursts": sorted(bursts)})


def porter(clip):
    fr = frames_of(clip)
    H, W = fr[0].shape[:2]
    bgc = np.array([196, 182, 160], np.float32)
    # the backdrop as the clip renders it: the median of the frame border
    border = np.concatenate([fr[0][:20].reshape(-1, 3), fr[0][-6:].reshape(-1, 3), fr[0][:, :20].reshape(-1, 3), fr[0][:, -20:].reshape(-1, 3)])
    bgc = np.median(border, 0).astype(np.float32)
    lab_bg = cv2.cvtColor(bgc.reshape(1, 1, 3).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)[0, 0]
    alphas, cut = [], []
    for f in fr:
        lab = cv2.cvtColor(f, cv2.COLOR_RGB2LAB).astype(np.float32)
        d = np.linalg.norm(lab - lab_bg, axis=2)
        a = np.clip((d - 10.0) / 16.0, 0, 1)
        a = cv2.morphologyEx((a > 0.5).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(np.float32) * 0.5 + a * 0.5
        n, lab_, st, _ = cv2.connectedComponentsWithStats((a > 0.5).astype(np.uint8), 8)
        if n > 1:
            keep = 1 + int(np.argmax(st[1:, 4])); a = a * cv2.dilate((lab_ == keep).astype(np.uint8), np.ones((9, 9), np.uint8))
        a = guided(cv2.cvtColor(f, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255, a.astype(np.float32), 4, 1e-3)
        alphas.append(a); cut.append(f)
    # one box for all frames, his feet on its bottom edge
    ys, xs = np.nonzero(np.max(alphas, 0) > 0.1)
    x0, x1, y0, y1 = max(0, xs.min() - 6), min(W, xs.max() + 7), max(0, ys.min() - 6), min(H, ys.max() + 3)
    feet = []
    for a in alphas:
        yy, xx = np.nonzero(a[y0:y1, x0:x1] > 0.5)
        feet.append(float(yy.max()) if len(yy) else float(y1 - y0))
    # scale back to plate px: the porter stood 520 px tall in the 720p source frame for his painted height
    p2 = json.loads((ART / "Panel2/panel2.json").read_text()); r = p2["sprites"]["porter"]["rect_px"]
    painted_h = r[3] - r[1]; scale = painted_h / (520.0 * H / 720.0)
    fr2 = [cv2.resize(f[y0:y1, x0:x1], None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA) for f in cut]
    al2 = [cv2.resize(a[y0:y1, x0:x1], None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA) for a in alphas]
    save("porter", fr2, al2, {"kind": "walk_in_place", "feet_px": float(np.median(feet) * scale), "size_px": [fr2[0].shape[1], fr2[0].shape[0]], "speed": 1.0})


# in-place actors (owner, 24 Nov: "use the video generation for some actions; some action in the background should be
# done"): each clip is a Flow loop made from the actor's own corner of the owner's painting
# (cinematic/actors/<name>_frame.png + .json, first frame = last frame), processed exactly like the smith's
P1J, P2J, P3J = "hero_frame.json", "Panel2/panel2.json", "Panel3/panel3.json"
IN_PLACE = {"baker": ("cinematic/actors/baker_frame.json", [(P2J, "baker", "ArtDirection/panel2/S_baker.png")]),
            "carpenter": ("cinematic/actors/carpenter_frame.json", [(P2J, "carpenter", "ArtDirection/panel2/S_carpenter.png")]),
            "potter": ("cinematic/actors/potter_frame.json", [(P3J, "potter", "ArtDirection/panel3/S_potter.png")]),
            "scribe": ("cinematic/actors/scribe_frame.json", [(P3J, "scribe", "ArtDirection/panel3/S_scribe.png")]),
            # the printer at his press and the woman reading a fresh sheet (Panel 1, the opening view): one clip
            "press": ("cinematic/actors/press_frame.json", [(P1J, "pressman", "ArtDirection/hero_frame/S_pressman.png"),
                                                             (P1J, "platen", "ArtDirection/hero_frame/S_platen.png"),
                                                             (P1J, "woman", "ArtDirection/hero_frame/S_woman.png")])}


def l4_crop(box):
    """The street's near plane (L4, graded, painted size: ArtDirection/work/pad4) as the game draws it, cut to a plate
    box (plate px; canvas = plate + 200): every panel's L4 laid at its origin, later panels over earlier ones."""
    x0, y0, x1, y1 = box
    out = np.zeros((y1 - y0, x1 - x0, 4), np.float32)
    for pj, sub in ((ART / "hero_frame.json", ""), (ART / "Panel2/panel2.json", "Panel2/"), (ART / "Panel3/panel3.json", "Panel3/")):
        ox = json.loads(pj.read_text()).get("origin_px", [0, 0])[0]
        p = ROOT / "ArtDirection/work/pad4" / sub / "L4.png"
        a = np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255
        cx0, cy0 = x0 + 200 - ox, y0 + 200
        sx0, sy0 = max(0, cx0), max(0, cy0); sx1, sy1 = min(a.shape[1], cx0 + (x1 - x0)), min(a.shape[0], cy0 + (y1 - y0))
        if sx1 <= sx0 or sy1 <= sy0:
            continue
        part = a[sy0:sy1, sx0:sx1]
        dst = out[sy0 - cy0:sy1 - cy0, sx0 - cx0:sx1 - cx0]
        al = part[..., 3:4]
        dst[..., :3] = part[..., :3] * al + dst[..., :3] * (1 - al)
        dst[..., 3:4] = al + dst[..., 3:4] * (1 - al)
    out[..., :3] = out[..., :3] / np.maximum(out[..., 3:4], 1e-6)
    return out


def in_place(name, clip):
    fj, sprites = IN_PLACE[name]
    box = json.loads((ROOT / fj).read_text())["box_plate_px"]
    bw, bh = box[2] - box[0], box[3] - box[1]
    plate = np.asarray(Image.open(ROOT / "ArtDirection/plate_123_x2.png").convert("RGB"))[box[1]:box[3], box[0]:box[2]]
    fr = [cv2.resize(f, (bw, bh), interpolation=cv2.INTER_AREA) for f in frames_of(clip)]
    if len(fr) > 2 and np.abs(fr[-1].astype(np.int16) - fr[0].astype(np.int16)).mean() < 2.0:
        fr = fr[:-1]                                     # the last frame repeats the first: drop it so the loop never stalls
    diff = np.max([np.abs(f.astype(np.int16) - fr[0].astype(np.int16)).max(2) for f in fr], 0)
    moving = cv2.morphologyEx((diff > 22).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(moving, 8)
    moving = np.isin(lab, [i for i in range(1, n) if st[i, 4] > 60]).astype(np.uint8)
    sil = np.zeros((bh, bw), np.uint8)
    for pj, skey, spng in sprites:                        # every cut-out the clip animates (their painted silhouettes)
        r = json.loads((ART / pj).read_text())["sprites"][skey]["rect_px"]; sx0, sy0 = r[0] - 200 - box[0], r[1] - 200 - box[1]
        sp = np.asarray(Image.open(ROOT / spng).convert("RGBA"))[..., 3] > 40
        y0, x0 = max(0, sy0), max(0, sx0); y1, x1 = min(bh, sy0 + sp.shape[0]), min(bw, sx0 + sp.shape[1])
        if y1 > y0 and x1 > x0:
            sil[y0:y1, x0:x1] = np.maximum(sil[y0:y1, x0:x1], sp[y0 - sy0:y1 - sy0, x0 - sx0:x1 - sx0])
    # the actor's own reach: what moves near his silhouette (a far corner's flicker - a lantern, the fire - is not him)
    reach = cv2.dilate(sil, np.ones((int(bh * 0.35), int(bh * 0.35)), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(moving, 8)
    moving = np.isin(lab, [i for i in range(1, n) if (reach[lab == i] > 0).mean() > 0.3]).astype(np.uint8)
    env = cv2.dilate(np.maximum(moving, sil), np.ones((15, 15), np.uint8))
    env = cv2.morphologyEx(env, cv2.MORPH_CLOSE, np.ones((31, 31), np.uint8))
    static = (cv2.dilate(env, np.ones((41, 41), np.uint8)) == 0)
    fr = stabilise(fr, static)
    # the street as the game draws it here (graded L4): the clip's colours are locked to it, not to the raw painting,
    # so where the matte ends the two agree
    L4 = l4_crop(box)
    solid = L4[..., 3] > 0.9
    tgt = (np.clip(L4[..., :3], 0, 1) * 255).astype(np.uint8)
    fr = colour_lock(fr, tgt if (static & solid).sum() > 2000 else plate, static & solid if (static & solid).sum() > 2000 else static)
    # under the actor the near plane holds an inpainted guess (the painting's real background was behind him): the
    # matte is solid over all of it, wherever the clip's own background differs from the plane near the actor, and
    # feathers only a few px where the two already agree; it never paints over the plane's open (see-through) parts
    d = np.abs(fr[0].astype(np.float32) / 255 - L4[..., :3]).mean(2)
    near_actor = cv2.dilate(env, np.ones((81, 81), np.uint8)).astype(bool)
    d = cv2.GaussianBlur(d, (0, 0), 1.5)
    differs = cv2.morphologyEx(((d > 0.045) & near_actor & solid).astype(np.uint8), cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    n2, lab2, st2, _ = cv2.connectedComponentsWithStats(differs, 8)
    touch = np.isin(lab2, [i for i in range(1, n2) if (cv2.dilate(env, np.ones((5, 5), np.uint8))[lab2 == i] > 0).any()])
    core = cv2.morphologyEx((env.astype(bool) | touch).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((15, 15), np.uint8))
    hh, ww = core.shape
    ff = core.copy(); mask = np.zeros((hh + 2, ww + 2), np.uint8); cv2.floodFill(ff, mask, (0, 0), 1)
    core = core | (1 - ff)                                       # its enclosed holes too
    a = np.clip(cv2.GaussianBlur(core.astype(np.float32), (0, 0), 1.6) * 1.35, 0, 1)
    a = np.where(core > 0, 1.0, a)
    keep_open = solid | (cv2.dilate(np.maximum(moving, sil), np.ones((5, 5), np.uint8)) > 0)
    a = a * cv2.GaussianBlur(keep_open.astype(np.float32), (0, 0), 1.0)
    ys, xs = np.nonzero(a > 0.01)
    cx0, cy0, cx1, cy1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
    fr = [f[cy0:cy1, cx0:cx1] for f in fr]; a = a[cy0:cy1, cx0:cx1]
    box = [box[0] + cx0, box[1] + cy0, box[0] + cx1, box[1] + cy1]
    save(name, fr, [a] * len(fr), {"plate_box_px": box, "kind": "in_place", "bursts": []})
    print(f"{name}: {len(fr)} frames at {FPS} fps, matte {cx1 - cx0}x{cy1 - cy0} px, plate box {box}")


if __name__ == "__main__":
    if sys.argv[1] in IN_PLACE:
        in_place(sys.argv[1], Path(sys.argv[2]))
    else:
        {"smith": smith, "porter": porter}[sys.argv[1]](Path(sys.argv[2]))
