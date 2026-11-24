"""The far planes' unseen paint, repainted (owner, 24 Nov 2026: "zero Gaussian blur, smear or stretched fills on ANY
visible part of ANY parallax layer; repaint it in our ChatGPT art thread and wire it into plane_patch.py").

The far backdrop (far_backdrop.py) splits the ChatGPT panorama strip into sky (L0), hills (L1) and city (L2). Where the
split's classifier took the pale blue peaks for sky, the hills plane lost its mountains, and the sky plane and the
hills' valley were filled with a Gaussian-blurred field: on the walk that read as a flat, burnt sky with a hard vertical
cut over cams 10-13 (tools/qa/reveal_map.py: L0 wash 371k px, L1 wash 124k px). Here every such region is repainted from
ChatGPT "twins" of the strip itself, the twin method of the giants:

    in_X.png   the strip's crop (global px box in boxes.json), sent to a fresh ChatGPT chat
    out_X_sky  the same painting with ALL land removed: the painted sky alone   -> the sky plane (L0)
    out_X_land the same painting with every building removed: mountains, foothills, groves down to the bottom -> L1

ChatGPT keeps the framing (each answer is the crop at 1448 x 1086: a uniform 1400/1448 scale, SIFT offset < 1.5 px), so
the twins are laid by a plain resize. The hills' cut-out is the difference between the land twin and the sky twin (the
land is where they differ). Results go out as plane_patch fills (ArtDirection/fill/patch_<name>_fill.png + _hole.npy),
so living_extras.patches() lays them in with every other repaint; the paintings' own views stay exact (the holes never
touch what the opening view shows of a plane, nor what it shows through it).

    ~/.venvs/ochrebound/bin/python -I tools/art/far_twins.py        (writes the fills; then run living_extras.py)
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
TW = ROOT / "ArtDirection/far/twin"
FILL = ROOT / "ArtDirection/fill"
WORK = ROOT / "ArtDirection/work/pad4"
RV = ROOT / "captures/qa/reveal_v5"
CW, CH = 3948, 2174
P2_OX = 3488


def load(p):
    return np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255


def twin(name, box):
    """A twin at its box's size (canvas px)."""
    x0, y0, x1, y1 = box
    a = Image.open(TW / name).convert("RGB").resize((x1 - x0, y1 - y0), Image.LANCZOS)
    return np.asarray(a).astype(np.float32) / 255


def grid(name):
    """A reveal map (4 px grid, global canvas px) at full size."""
    g = np.load(RV / name)
    return cv2.resize(g.astype(np.float32), (g.shape[1] * 4, g.shape[0] * 4), interpolation=cv2.INTER_NEAREST)


def tone(src, ref, ring):
    """Per channel, the source's mean/spread moved onto the reference's over a ring of known paint."""
    out = src.copy()
    if ring.sum() < 500:
        return out
    for c in range(3):
        a, b = src[..., c][ring], ref[..., c][ring]
        k = float(np.clip(b.std() / max(a.std(), 1e-4), 0.75, 1.3))
        out[..., c] = (src[..., c] - a.mean()) * k + b.mean()
    return np.clip(out, 0, 1)


_HERO = None


def hero():
    """What Panel 1's opening view shows of the sky plane (vis0) and of the hills plane (vis1), canvas px: the only
    pixels of these planes the twins may never touch (the reveal map's "original" also counts the other panels'
    cameras, which keeps blurred fill those cameras happen to see; the owner bans that fill outright)."""
    global _HERO
    if _HERO is None:
        sys.path.insert(0, str(Path(__file__).resolve().parent))
        import far_backdrop as fb
        _, seen, _, L1o, L2o = fb.hero_far()
        vis0 = seen & (fb.NEAR_VIS * (1 - L1o[..., 3]) * (1 - L2o[..., 3]) > 0.004)
        vis1 = seen & (fb.NEAR_VIS * (1 - L2o[..., 3]) > 0.004) & (L1o[..., 3] > 0.05)
        _HERO = (vis0, vis1)
    return _HERO


def save(name, plane, box, fill, alpha, hole, note):
    FILL.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.dstack([np.clip(fill, 0, 1), np.clip(alpha, 0, 1)]) * 255 + 0.5).astype(np.uint8)).save(
        FILL / f"patch_{name}_fill.png")
    np.save(FILL / f"patch_{name}_hole.npy", hole)
    (FILL / f"patch_{name}.json").write_text(json.dumps({"plane": plane, "box": box, "painting": note,
                                                         "registration": "same framing (ChatGPT twin), resized"}, indent=1))
    print(f"{name}: {plane} box {box}: {int((alpha * hole > 0.5).sum())} px laid of a {int(hole.sum())} px hole", flush=True)


def sky():
    """L0 (Panel 1's sky plane, canvas 0..3948): one painted sky from the three sky twins, feathered where they
    overlap, laid wherever the opening view does not show the sky plane."""
    boxes = json.loads((TW / "boxes.json").read_text())
    y0, y1 = 200, 1250
    acc = np.zeros((y1 - y0, CW, 3), np.float32); wsum = np.zeros((y1 - y0, CW), np.float32)
    for k in ("A", "B", "C"):
        bx0, _, bx1, _ = boxes[k]
        t = twin(f"out_{k}_sky.png", boxes[k])
        w = np.ones(bx1 - bx0, np.float32)
        ramp = np.linspace(0, 1, 100, dtype=np.float32)
        if bx0 > 0:
            w[:100] = ramp
        w[-100:] = np.minimum(w[-100:], ramp[::-1])
        xs0, xs1 = bx0, min(bx1, CW)
        acc[:, xs0:xs1] += t[:, :xs1 - xs0] * w[None, :xs1 - xs0, None]
        wsum[:, xs0:xs1] += w[None, :xs1 - xs0]
    pano = acc / np.maximum(wsum, 1e-6)[..., None]
    L0 = load(WORK / "L0.png")[y0:y1, :CW]
    seen0 = hero()[0][y0:y1, :CW]                               # what the opening view shows of the sky plane: kept
    hole = ~cv2.dilate(seen0.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    ring = cv2.dilate(hole.astype(np.uint8), np.ones((81, 81), np.uint8)).astype(bool) & ~hole
    pano = tone(pano, L0[..., :3], ring)
    dist = cv2.distanceTransform(hole.astype(np.uint8), cv2.DIST_L2, 5)
    alpha = np.clip(dist / 24.0, 0, 1)                         # into the painting's own sky over 24 px
    save("l0_sky_twin", "L0.png", [0, y0, CW, y1], pano, alpha, hole, "out_A/B/C_sky.png")


def land_A():
    """L1 (Panel 1's hills, the far-left range over cams 10-14): the land twin's mountains and foothills where the
    opening view shows neither the hills plane nor the sky through it. The cut-out is ChatGPT's own: the same chat
    repainted its landscape with the sky as flat magenta (out_A_land_key.png), so the ridge is exactly the painter's."""
    boxes = json.loads((TW / "boxes.json").read_text())
    box = boxes["A"]; x0, y0, x1, y1 = box
    land = twin("out_A_land.png", box)
    key = twin("out_A_land_key.png", box)
    mag = np.array([1.0, 0.0, 1.0], np.float32)
    dk = np.sqrt(((key - mag) ** 2).sum(2))
    ground = (dk > 0.35).astype(np.uint8)
    ground = cv2.morphologyEx(ground, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    h, w = ground.shape
    rows = np.arange(h)[:, None]
    # one grounded mass: from each column's ridge down (no magenta pocket inside the range survives)
    run = cv2.erode(ground, np.ones((9, 1), np.uint8))
    top = np.where(run.any(0), run.argmax(0), h)
    solid = (rows >= top[None, :]) | (ground > 0) & (rows >= top[None, :] - 3)
    # colour from the keyed painting itself (its composition is the one the cut-out belongs to), the magenta un-mixed
    # out of the ridge's edge pixels (c = a*paint + (1-a)*magenta)
    ak = np.clip((dk - 0.12) / 0.45, 0, 1)[..., None]
    col = np.clip((key - (1 - ak) * mag) / np.maximum(ak, 0.08), 0, 1)
    col = np.where(ak > 0.02, col, land)
    alpha = cv2.GaussianBlur(solid.astype(np.float32), (0, 0), 0.7)          # a painted edge, never a blur band
    L1 = load(WORK / "L1.png")[y0:y1, x0:x1]
    v0, v1 = hero()
    thin = lambda m: cv2.morphologyEx(m.astype(np.uint8), cv2.MORPH_OPEN, np.ones((1, 15), np.uint8)).astype(bool)
    o1 = thin(v1[y0:y1, x0:x1])          # hairline slivers under a near house's soft rim are not "seen": no sky crack
    o0 = thin(v0[y0:y1, x0:x1])
    s1 = grid("seen_L1.npy")[y0:y1, x0:x1] > 0.04
    s0 = grid("seen_L0.npy")[y0:y1, x0:x1] > 0.04
    keep = cv2.dilate((o1 | o0).astype(np.uint8), np.ones((5, 5), np.uint8))
    n_, lb_, st_, _ = cv2.connectedComponentsWithStats(keep, 8)           # specks are not a view: no pinholes
    keep = np.isin(lb_, [i for i in range(1, n_) if st_[i, 4] >= 2500])
    hole = ~keep & (s1 | s0)
    hole = cv2.morphologyEx(hole.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)).astype(bool) & ~keep
    # a margin past the last pixel the walk sees (the reveal map is a 4 px grid): 40 px down, 12 px round
    down = cv2.dilate(hole.astype(np.uint8), np.ones((81, 1), np.uint8), anchor=(0, 0))
    hole = (cv2.dilate(hole.astype(np.uint8), np.ones((25, 25), np.uint8)) | down).astype(bool) & ~keep
    # tone, in Lab: onto the painting's own painted range (its opening-view mountains above the baked valley band)
    lab = lambda a: cv2.cvtColor((np.clip(a, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    rng = o1 & (L1[..., 3] > 0.95) & (rows < 480)
    near = cv2.dilate(hole.astype(np.uint8), np.ones((241, 241), np.uint8)).astype(bool)
    ref = rng & near
    src = (alpha > 0.99) & (rows < top[None, :] + 260) & hole
    Lc, Lr = lab(col), lab(L1[..., :3])
    if ref.sum() > 800 and src.sum() > 800:
        for c in range(3):
            a_, b_ = Lc[..., c][src], Lr[..., c][ref]
            k_ = float(np.clip(b_.std() / max(a_.std(), 1e-3), 0.7, 1.3))
            Lc[..., c] = (Lc[..., c] - a_.mean()) * k_ + b_.mean()
        print(f"land_A tone: Lab match onto {int(ref.sum())} px of the painting's own range", flush=True)
    landt = cv2.cvtColor(np.clip(Lc, 0, 255).astype(np.uint8), cv2.COLOR_LAB2RGB).astype(np.float32) / 255
    # far air down the slopes: the twin's groves are painted near; on the hills plane they sink into the range's haze
    hz = np.percentile(L1[..., :3][o1 & (L1[..., 3] > 0.9)], 70, axis=0) if (o1 & (L1[..., 3] > 0.9)).sum() > 500 \
        else np.array([0.80, 0.85, 0.92], np.float32)
    depth = np.clip((rows - top[None, :]) / 420.0, 0, 1)[..., None]
    landt = landt * (1 - 0.3 * depth) + hz * 0.3 * depth
    # across the seam with the kept painting: 40 px cross-fade inside the hole
    # the cross-fades only where there is painted range to fade into (over open sky a fade is a soft, see-through edge)
    old = L1[..., 3] > 0.5
    dist = cv2.distanceTransform((~keep).astype(np.uint8), cv2.DIST_L2, 5)
    fade = np.clip(dist / 40.0, 0, 1) * np.clip((w - 1 - np.arange(w)) / 60.0, 0, 1)[None, :]
    alpha = np.where(old, alpha * fade, alpha)
    # no pinholes: a transparent pocket the finished plane encloses (sky showing through rock) is filled solid
    after = alpha * hole + L1[..., 3] * (1 - alpha * hole)
    clear = (after < 0.5).astype(np.uint8)
    n_, lb_, st_, _ = cv2.connectedComponentsWithStats(clear, 4)
    pocket = np.zeros_like(hole)
    for i in range(1, n_):
        x_, y_, ww_, hh_, ar_ = st_[i]
        if ar_ < 4000 and x_ > 0 and y_ > 0 and x_ + ww_ < w and y_ + hh_ < h:
            pocket |= lb_ == i
    if pocket.any():
        pk = cv2.dilate(pocket.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
        hole = hole | pk; alpha = np.where(pk, 1.0, alpha)
        print(f"land_A: {int(pocket.sum())} px of enclosed sky pockets filled", flush=True)
    save("l1_land_twin_a", "L1.png", box, landt, alpha, hole, "out_A_land.png, cut by out_A_land_key.png")


def land_D():
    """Panel 2's hills plane behind the aqueduct's east end (cam ~34): it holds its own sky (Panel 2 has no sky
    plane), so the land twin goes in whole, sky and all, wherever the opening view did not see this plane."""
    boxes = json.loads((TW / "boxes.json").read_text())
    gx0, y0, gx1, y1 = boxes["D"]
    x0, x1 = gx0 - P2_OX, gx1 - P2_OX
    full = load(WORK / "Panel2/L1.png")
    x1c = min(x1, full.shape[1])
    land = twin("out_D_land.png", boxes["D"])[:, :x1c - x0]
    L1 = full[y0:y1, x0:x1c]
    o1 = grid("orig_L1.npy")[y0:y1, gx0:gx0 + (x1c - x0)] >= 0.04
    s1 = grid("seen_L1.npy")[y0:y1, gx0:gx0 + (x1c - x0)] > 0.04
    keep = cv2.dilate(o1.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    hole = ~keep & s1 & (L1[..., 3] > 0.5)
    hole = cv2.morphologyEx(hole.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)).astype(bool) & ~keep
    hole = cv2.dilate(hole.astype(np.uint8), np.ones((25, 25), np.uint8)).astype(bool) & ~keep & (L1[..., 3] > 0.5)
    ring = cv2.dilate(hole.astype(np.uint8), np.ones((61, 61), np.uint8)).astype(bool) & ~hole & (L1[..., 3] > 0.9) & o1
    landt = tone(land, L1[..., :3], ring)
    dist = cv2.distanceTransform(hole.astype(np.uint8), cv2.DIST_L2, 5)
    alpha = np.clip(dist / 16.0, 0, 1)
    save("l1_land_twin_d", "Panel2/L1.png", [x0, y0, x1c, y1], landt, alpha, hole, "out_D_land.png")


if __name__ == "__main__":
    which = sys.argv[1:] or ["sky", "land_A", "land_D"]
    for w in which:
        globals()[w]()
