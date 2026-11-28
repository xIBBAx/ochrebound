"""Mend the aqueduct where the King and the Queen stand behind it (owner, 28 Nov 2026: "that scorched/eroded brownish gap in
the middle of the aqueduct bridge where King (G1) and Queen (G2) stand is NOT scripted lore ... fix ALL four defects").

What was wrong (measured on the planes as they ship, tools/qa/plane_view.py and the giants' far views):
  * L2, panel 1, under the King's right side: the plane is the original painting left of the King's twin (the clean
    plate his clips were matted against) and the twin to its right; the join left a broken, dropped coping, golden
    crumbs stuck along it, a pale streak down the pier and a red pennant painted as a block lying on the coping. Where
    the coping dropped below the line the King's clips were cut to, a gap opened between his robe and the stone, and the
    far plane's palace houses (L1, which slides behind him) showed through it: the "buildings across his chest".
  * L2, panel 2, over the Queen's span: thin pale slivers left above the coping by the pennants painted out of it.
  * L1, panel 2: the flat valley-haze fill behind the far hills ends in hard straight edges; where it rises above the
    aqueduct (the Queen's span, camera ~39 m) it reads as pale boxes in the sky.

The mend (deterministic, idempotent; runs after seam_seal in living_extras.main, or alone):
  king_seam   the twin's coping band laid over the broken stretch (pier centre to pier centre, feathered), tone-matched
              to the stone on each side; the game's arch openings, its piers below the band and its flag poles are never
              touched (the clips' robes were fitted to those openings, the pennant sprites to those poles); above the
              twin's coping the plane is cleared to air (the crumbs, the streak's top, the pennant block).
  queen_slivers  pale slivers above the Queen's twin coping cleared to air (poles kept).
  haze_edges  the haze fill's hard top and side edges rolled off to air over 140 / 90 px (linear alpha ramps).

    ~/.venvs/ochrebound/bin/python -I tools/art/aqueduct_mend.py [--dry] [--debug DIR]
Writes the planes in place (pad4.json "done" hashes and the living marks follow, as seam_seal does) and a record in
ArtDirection/giants/aqueduct_mend.json. --dry writes nothing but the debug crops.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
GI = ROOT / "ArtDirection/giants"
MARKS = ROOT / "ArtDirection/work/living"
FB = ART / "flipbooks"


def sha(p: Path) -> str:
    return hashlib.sha256(p.read_bytes()).hexdigest()


def scale() -> float:
    return json.loads((ART / "pad4.json").read_text()).get("scale", 1.0)


def load(rel: str) -> np.ndarray:
    return np.asarray(Image.open(ART / rel).convert("RGBA")).astype(np.float32) / 255


def save(rel: str, a: np.ndarray, log: list):
    p = ART / rel
    before = sha(p)
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(p, compress_level=6)
    after = sha(p)
    side = json.loads((ART / "pad4.json").read_text())
    if rel in side.get("files", {}) and side["files"][rel]["done"] == before:
        side["files"][rel]["done"] = after
        (ART / "pad4.json").write_text(json.dumps(side, indent=1))
    mark = MARKS / f"{p.parent.name}_{p.name}.written"
    if mark.exists() and mark.read_text() == before:
        mark.write_text(after)
    log.append({"file": rel, "before": before, "after": after})


def twin_view(g: str) -> np.ndarray:
    """The giant's clean twin (ChatGPT's plate without him) registered onto his far view, as giants.video() does."""
    pj = json.loads((GI / f"{g}_pair.json").read_text())
    Bc = np.asarray(Image.open(GI / f"{g}_clean_reg.png").convert("RGB"))
    M1 = np.float32(pj["to_input"]["M"]); IW, IH = pj["size"]
    return cv2.warpAffine(Bc, M1, (IW, IH), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_REFLECT).astype(np.float32) / 255


def video_json(g: str) -> dict:
    return json.loads((FB / f"giant_{g}" / f"giant_{g}_video.json").read_text())


def sky_mask(img: np.ndarray) -> np.ndarray:
    """Open sky in a painted view: blue and light, or a pale cloud (low saturation, very light, bluish or neutral)."""
    hsv = cv2.cvtColor((img * 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32)
    h, s, v = hsv[..., 0], hsv[..., 1] / 255, hsv[..., 2] / 255
    blue = (h > 90) & (h < 130) & (s > 0.12) & (v > 0.55)
    cloud = (v > 0.86) & (s < 0.16)
    return blue | cloud


def coping_top(img: np.ndarray) -> np.ndarray:
    """Per column, the first row of the aqueduct's long top deck (giants.aqueduct_parts' rule), smoothed over 41 px."""
    f = img
    L = f @ np.float32([0.299, 0.587, 0.114])
    hsv = cv2.cvtColor((img * 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32) / 255
    st = ((L > 0.55) & (f[..., 2] - f[..., 0] < 0.06) & (hsv[..., 1] < 0.3)).astype(np.uint8)
    st = cv2.morphologyEx(st, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    hor = cv2.morphologyEx(cv2.morphologyEx(st, cv2.MORPH_OPEN, np.ones((1, 301), np.uint8)), cv2.MORPH_OPEN, np.ones((9, 9), np.uint8))
    n, lb, sts, _ = cv2.connectedComponentsWithStats(hor, 8)
    deck = np.isin(lb, [i for i in range(1, n) if sts[i, 2] > 0.4 * hor.shape[1]])
    h = deck.shape[0]
    top = np.where(deck.any(0), deck.argmax(0), h).astype(np.float32)
    return cv2.erode(top.reshape(1, -1), np.ones((1, 41), np.uint8)).ravel()


def lab(img):
    return cv2.cvtColor(np.clip(img, 0, 1).astype(np.float32), cv2.COLOR_RGB2LAB)


def unlab(l):
    return np.clip(cv2.cvtColor(l.astype(np.float32), cv2.COLOR_LAB2RGB), 0, 1)


def tone_to(src, sel_src, ref, sel_ref):
    """Reinhard transfer in Lab: src's selected pixels take ref's selected pixels' mean and spread (per channel)."""
    ls, lr = lab(src), lab(ref)
    out = ls.copy()
    for c in range(3):
        ms, ss = ls[..., c][sel_src].mean(), ls[..., c][sel_src].std() + 1e-4
        mr, sr = lr[..., c][sel_ref].mean(), lr[..., c][sel_ref].std() + 1e-4
        out[..., c] = (ls[..., c] - ms) * (sr / ss) + mr
    return unlab(out)


class Plane:
    """A giant's far view (u, v) mapped onto one shipped plane texture: painted px = (u + cx0, v + cy0), texture px =
    painted px x pad4 scale (the registration tools/qa reproduces: G1 -> panel 1 L2, G2 -> panel 2 L2)."""

    def __init__(self, g: str, rel: str, origin_x: int):
        j = video_json(g)
        self.cx0 = j["canvas_x0"] - origin_x
        self.cy0 = j["canvas_y0"] + 2        # measured: the far views sit 2 rows above canvas_y0 (median error 4.0 -> 1.4/255)
        self.s = scale()
        self.rel = rel
        self.tex = load(rel)

    def view(self) -> np.ndarray:
        """The plane's RGBA over the view's 1600 x 900 (bilinear from the texture)."""
        u, v = np.meshgrid(np.arange(1600, dtype=np.float32), np.arange(900, dtype=np.float32))
        mx, my = (u + self.cx0) * self.s, (v + self.cy0) * self.s
        return cv2.remap(self.tex, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)

    def paste(self, rgba_view: np.ndarray, weight_view: np.ndarray):
        """Lays rgba_view over the texture with weight_view (0..1), both in view coordinates."""
        H, W = self.tex.shape[:2]
        ys, xs = np.nonzero(weight_view > 0)
        if len(xs) == 0:
            return 0
        tx0 = int(np.floor((xs.min() + self.cx0) * self.s)) - 2; tx1 = int(np.ceil((xs.max() + self.cx0) * self.s)) + 3
        ty0 = int(np.floor((ys.min() + self.cy0) * self.s)) - 2; ty1 = int(np.ceil((ys.max() + self.cy0) * self.s)) + 3
        tx0, ty0 = max(0, tx0), max(0, ty0); tx1, ty1 = min(W, tx1), min(H, ty1)
        tx, ty = np.meshgrid(np.arange(tx0, tx1, dtype=np.float32), np.arange(ty0, ty1, dtype=np.float32))
        mu, mv = tx / self.s - self.cx0, ty / self.s - self.cy0
        src = cv2.remap(rgba_view.astype(np.float32), mu, mv, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
        w = cv2.remap(weight_view.astype(np.float32), mu, mv, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)[..., None]
        reg = self.tex[ty0:ty1, tx0:tx1]
        # straight colour: blend colour where the result is opaque enough, alpha linearly
        a_new = reg[..., 3:4] * (1 - w) + src[..., 3:4] * w
        rgb = np.where(a_new > 1e-4, (reg[..., :3] * reg[..., 3:4] * (1 - w) + src[..., :3] * src[..., 3:4] * w) / np.maximum(a_new, 1e-4), reg[..., :3])
        self.tex[ty0:ty1, tx0:tx1] = np.concatenate([rgb, a_new], -1)
        return int((w[..., 0] > 0.01).sum())


def poles(rgba: np.ndarray, above: np.ndarray) -> np.ndarray:
    """Flag poles standing on the coping: thin (<= 5 px), tall (>= 14 px), darker than the sky, opaque, above it."""
    a = rgba[..., 3] > 0.5
    L = rgba[..., :3] @ np.float32([0.299, 0.587, 0.114])
    thin = (a & (L < 0.62) & above).astype(np.uint8)
    vert = cv2.morphologyEx(thin, cv2.MORPH_OPEN, np.ones((14, 1), np.uint8))
    wide = cv2.morphologyEx(thin, cv2.MORPH_OPEN, np.ones((1, 6), np.uint8))
    m = (vert > 0) & ~(cv2.dilate(wide, np.ones((3, 3), np.uint8)) > 0)
    return cv2.dilate(m.astype(np.uint8), np.ones((5, 9), np.uint8)) > 0


def pier_centres(openm: np.ndarray, band: tuple) -> np.ndarray:
    """Columns at the middle of each pier: runs of columns with no arch opening in the given row band."""
    cols = openm[band[0]:band[1]].any(0)
    out, x = [], 0
    while x < len(cols):
        if not cols[x]:
            s = x
            while x < len(cols) and not cols[x]:
                x += 1
            if x - s >= 8:
                out.append((s + x - 1) // 2)
        x += 1
    return np.array(out)


KING_CROP = (760, 1420, 170, 665)          # u0, u1, v0, v1 of the King's far view sent to ChatGPT (4:3, x2 = 1320 x 990)
KING_INPUT = ROOT / "ArtDirection/fill/patch_l2_kingseam_hole_input.png"
KING_FILL = ROOT / "ArtDirection/fill/cleanup/l2_kingseam_hole_chatgpt.png"


def king_hole(tt: np.ndarray, shape) -> np.ndarray:
    """The repainted area (view coordinates): the coping band and the spandrel under it across the broken join, the sky hole
    in the left spandrel, the streak down the pier. The same rule made the grey hole of KING_INPUT."""
    hole = np.zeros(shape, bool)
    for u in range(985, 1216):
        hole[int(tt[u]) - 26:int(tt[u]) + 58, u] = True
    hole[376:404, 955:1026] = True
    hole[int(tt[1197]) + 10:int(tt[1197]) + 75, 1188:1210] = True
    return cv2.morphologyEx(hole.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)) > 0


def register(src: np.ndarray, ref: np.ndarray) -> tuple[np.ndarray, int]:
    """Similarity transform taking src onto ref (SIFT + RANSAC), and its inlier count."""
    g1 = cv2.cvtColor(ref, cv2.COLOR_RGB2GRAY); g2 = cv2.cvtColor(src, cv2.COLOR_RGB2GRAY)
    sift = cv2.SIFT_create(6000)
    k1, d1 = sift.detectAndCompute(g1, None); k2, d2 = sift.detectAndCompute(g2, None)
    good = [a for a, b in cv2.BFMatcher().knnMatch(d2, d1, k=2) if a.distance < 0.75 * b.distance]
    s_ = np.float32([k2[a.queryIdx].pt for a in good]); d_ = np.float32([k1[a.trainIdx].pt for a in good])
    M, inl = cv2.estimateAffinePartial2D(s_, d_, method=cv2.RANSAC, ransacReprojThreshold=3.0, maxIters=5000)
    return M, int(inl.sum())


def king_seam(debug: Path | None, log: list, dry: bool):
    g = "G1"
    P = Plane(g, "L2.png", 0)
    gv = P.view()
    tt = coping_top(twin_view(g))
    H, W = gv.shape[:2]
    u0, u1, v0, v1 = KING_CROP
    inp = np.asarray(Image.open(KING_INPUT).convert("RGB"))
    fill = np.asarray(Image.open(KING_FILL).convert("RGB"))
    M, inliers = register(fill, inp)
    if inliers < 60:
        raise SystemExit(f"king_seam: the repaint registered with only {inliers} inliers (need 60): not laid")
    reg = cv2.warpAffine(fill, M, (inp.shape[1], inp.shape[0]), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT)
    # back to view scale (the input was the crop x 2)
    reg_v = cv2.resize(reg, (u1 - u0, v1 - v0), interpolation=cv2.INTER_AREA).astype(np.float32) / 255
    fillv = np.zeros((H, W, 3), np.float32); fillv[v0:v1, u0:u1] = reg_v
    hole = king_hole(tt, (H, W))
    openm = np.load(GI / f"{g}_robe_open.npy")
    openg = cv2.dilate(openm.astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    KEY = np.float32([0.80, 0.86, 0.93])
    game_rgb = gv[..., :3] * gv[..., 3:4] + KEY * (1 - gv[..., 3:4])
    # tone: the fill matched to the game's stone on a ring round the hole (stone only: opaque, not key-like)
    ring = (cv2.dilate(hole.astype(np.uint8), np.ones((31, 31), np.uint8)) > 0) & ~hole & (gv[..., 3] > 0.95) & ~openg
    ring &= np.abs(game_rgb - KEY).max(2) > 0.06
    # (left of the join the plane is the original painting, right of it the twin: each end takes its own side's tone)
    cols = np.arange(W, dtype=np.float32)[None, :]
    ringL, ringR = ring & (cols < 1000), ring & (cols > 1150)
    toL, toR = tone_to(fillv, ringL, game_rgb, ringL), tone_to(fillv, ringR, game_rgb, ringR)
    k = np.clip((cols - 985) / (1215 - 985), 0, 1)[..., None]
    fill_t = toL * (1 - k) + toR * k
    # key the fill: open air (the flat key colour it was asked to keep) vs stone
    d = np.abs(fillv - KEY).max(2)
    stone = np.clip((d - 0.035) / 0.05, 0, 1)
    rows = np.arange(H, dtype=np.float32)[:, None]
    below = rows >= tt[None, :] + 12                          # under the coping's top: never a new hole in the stone
    a_fill = np.where(below & (gv[..., 3] > 0.5), np.maximum(stone, 1.0), stone)
    w = (hole & ~openg).astype(np.float32)
    patch = (rows >= tt[None, :] + 60).astype(np.float32)      # the spandrel and pier patches (under the coping band)
    w = (cv2.GaussianBlur(w * (1 - patch), (0, 0), 1.6) + cv2.GaussianBlur(w * patch, (0, 0), 4.0)) * (~openg)   # soft joins
    band = rows < tt[None, :] + 60                              # the coping band only (not the spandrel and pier patches)
    w *= np.where(band, np.clip((cols - 985) / 30.0, 0, 1), 1.0)   # and a 30 px join where the coping meets the original's
    rgba = np.dstack([fill_t, a_fill])
    rec = {"fill": str(KING_FILL.relative_to(ROOT)), "inliers": inliers, "hole_px": int(hole.sum()), "ring_px": int(ring.sum())}
    if debug:
        a_new = gv[..., 3:4] * (1 - w[..., None]) + rgba[..., 3:4] * w[..., None]
        new_rgb = np.where(a_new > 1e-4, (gv[..., :3] * gv[..., 3:4] * (1 - w[..., None]) + rgba[..., :3] * rgba[..., 3:4] * w[..., None]) / np.maximum(a_new, 1e-4), gv[..., :3])
        after = new_rgb * a_new + KEY * (1 - a_new)
        y0, y1, x0, x1 = 230, 460, 880, 1290
        strip = np.concatenate([game_rgb[y0:y1, x0:x1], np.ones((y1 - y0, 6, 3)), after[y0:y1, x0:x1]], 1)
        Image.fromarray((np.clip(strip, 0, 1) * 255).astype(np.uint8)).resize((strip.shape[1] * 2, (y1 - y0) * 2), Image.LANCZOS).save(debug / "king_seam.png")
    if not dry:
        rec["texture_px_changed"] = P.paste(rgba, w)
        save(P.rel, P.tex, log)
    return rec


def queen_slivers(debug: Path | None, log: list, dry: bool):
    """Above the Queen's coping (her twin's line, the line her clips were cut to) the city's plane is open air: pale slivers
    the painted-out pennants left there are cleared; flag poles and any flag still painted stay."""
    g = "G2"
    P = Plane(g, "Panel2/L2.png", 3488)
    gv = P.view()
    tt = coping_top(twin_view(g))
    H, W = gv.shape[:2]
    rows = np.arange(H, dtype=np.float32)[:, None]
    above = rows < tt[None, :] - 3
    hsv = cv2.cvtColor((np.clip(gv[..., :3], 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2HSV)
    red = cv2.dilate((((hsv[..., 0] <= 12) | (hsv[..., 0] >= 170)) & (hsv[..., 1] > 90)).astype(np.uint8), np.ones((7, 7), np.uint8)) > 0
    keep = poles(gv, above) | red
    clear = above & (gv[..., 3] > 0.02) & ~keep
    w = cv2.GaussianBlur(clear.astype(np.float32), (0, 0), 0.8)
    rgba = np.dstack([gv[..., :3], np.zeros((H, W), np.float32)])
    rec = {"cleared_px": int(clear.sum()), "kept_px": int((above & keep & (gv[..., 3] > 0.02)).sum())}
    if not dry and clear.any():
        rec["texture_px_changed"] = P.paste(rgba, w)
        save(P.rel, P.tex, log)
    return rec, P


def haze_edges(rel: str, debug: Path | None, log: list, dry: bool, ramp: float = 140.0):
    """The far plane's flat valley-haze fill (pale, flat, opaque) rolled off to air where it meets open air, over `ramp` px:
    no straight haze box edge can stand in the sky. The painted hills on the same plane are not touched."""
    a = load(rel)
    rgb, al = a[..., :3], a[..., 3]
    L = rgb @ np.float32([0.299, 0.587, 0.114])
    sat = rgb.max(2) - rgb.min(2)
    m = cv2.blur(L, (15, 15)); v = cv2.blur(L * L, (15, 15)) - m * m
    flat = (al > 0.9) & (L > 0.72) & (sat < 0.12) & (v < 0.0004)
    flat = cv2.morphologyEx(flat.astype(np.uint8), cv2.MORPH_OPEN, np.ones((9, 9), np.uint8)) > 0
    air = (al < 0.1).astype(np.uint8)
    d = cv2.distanceTransform(1 - air, cv2.DIST_L2, 5)
    f = np.where(flat, np.clip(d / ramp, 0, 1), 1.0)
    f = f * f * (3 - 2 * f)
    new_al = al * f
    rec = {"file": rel, "flat_px": int(flat.sum()), "faded_px": int(((al - new_al) > 0.01).sum())}
    a2 = a.copy(); a2[..., 3] = new_al
    if not dry and rec["faded_px"]:
        save(rel, a2, log)
    return rec, a2


def hills_drips(rel: str, a: np.ndarray, log: list, dry: bool, width: int = 31):
    """Narrow vertical slivers of air torn down into the far hills' top edge (the depth split's drips): closed across
    (`width` px) and their colour inpainted from the hill paint either side."""
    al = a[..., 3]
    solid = (al > 0.5).astype(np.uint8)
    closed = cv2.morphologyEx(solid, cv2.MORPH_CLOSE, np.ones((1, width), np.uint8))
    hole = (closed > 0) & (solid == 0)
    # only gaps with paint under them (a drip into the hills, not the open sky beside a hill's end)
    below_paint = np.zeros_like(hole)
    below_paint[:-6] = solid[6:] > 0
    hole &= cv2.dilate(below_paint.astype(np.uint8), np.ones((40, 1), np.uint8)) > 0
    rec = {"file": rel, "drip_px": int(hole.sum())}
    if hole.any():
        rgb8 = (np.clip(a[..., :3], 0, 1) * 255).astype(np.uint8)
        fill = cv2.inpaint(rgb8, hole.astype(np.uint8) * 255, 6, cv2.INPAINT_TELEA).astype(np.float32) / 255
        a = a.copy()
        a[..., :3] = np.where(hole[..., None], fill, a[..., :3])
        a[..., 3] = np.where(hole, 1.0, al)
        if not dry:
            save(rel, a, log)
    return rec, a


def awning_beam(log: list, dry: bool, at=(1565, 777)):
    """Found in the same audit (camera ~5): the top crosspiece of the printer's awning frame was split onto the street's
    plane (L4) while its post went to the mid-town plane (L3), so away from the painting's own camera it floated free, a
    brown block in front of a cypress. At the reference camera every plane of a panel maps a world point to the same
    texel, so the crosspiece is laid over L3 at its own texels (where it is drawn over the post, as it was) and taken off
    L4: the painting's view is unchanged and the beam now stays on its post at every camera."""
    l4, l3 = load("L4.png"), load("L3.png")
    x, y = at
    y0, y1, x0, x1 = y - 120, y + 120, x - 200, x + 200
    al = (l4[y0:y1, x0:x1, 3] > 40 / 255).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(al, 8)
    i = lab[y - y0, x - x0]
    if i == 0:
        return {"skipped": "no beam at the expected texel (already moved?)"}
    if st[i, 4] > 4000:
        raise SystemExit(f"awning_beam: the component at {at} is {st[i, 4]} px, not the 66 x 41 crosspiece: not moved")
    m = cv2.dilate((lab == i).astype(np.uint8), np.ones((3, 3), np.uint8)) > 0
    sub4, sub3 = l4[y0:y1, x0:x1].copy(), l3[y0:y1, x0:x1].copy()
    fa = np.where(m, sub4[..., 3], 0.0)[..., None]
    out_a = fa + sub3[..., 3:4] * (1 - fa)
    out_rgb = np.where(out_a > 1e-4, (sub4[..., :3] * fa + sub3[..., :3] * sub3[..., 3:4] * (1 - fa)) / np.maximum(out_a, 1e-4), sub3[..., :3])
    sub3[...] = np.concatenate([out_rgb, out_a], -1)
    sub4[..., 3] = np.where(m, 0.0, sub4[..., 3])
    rec = {"texel": list(at), "beam_px": int(m.sum())}
    if not dry:
        l3[y0:y1, x0:x1] = sub3; l4[y0:y1, x0:x1] = sub4
        save("L3.png", l3, log); save("L4.png", l4, log)
    return rec


RECORD = GI / "aqueduct_mend.json"


def main(argv=None):
    """Runs the King's seam mend (the one the shipped planes need: the Queen's span and the far haze were checked in the
    game at cameras 39 and 44 and are clean there; queen_slivers / haze_edges / hills_drips stay available, not run)."""
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry", action="store_true")
    ap.add_argument("--debug", default=None)
    a = ap.parse_args(argv)
    dbg = Path(a.debug) if a.debug else None
    if dbg:
        dbg.mkdir(parents=True, exist_ok=True)
    rec = json.loads(RECORD.read_text()) if RECORD.exists() else {}
    cur = sha(ART / "L2.png")
    if rec.get("king_seam", {}).get("after") == cur:
        print("aqueduct_mend: the King's seam is already mended in this L2.png: nothing to do", flush=True)
        return
    log = []
    r = king_seam(dbg, log, a.dry)
    print("aqueduct_mend king_seam:", r, flush=True)
    if not a.dry:
        rec["king_seam"] = {**r, "before": log[0]["before"], "after": log[0]["after"]}
        RECORD.write_text(json.dumps(rec, indent=1))


def beam_main(dry=False):
    rec = json.loads(RECORD.read_text()) if RECORD.exists() else {}
    if rec.get("awning_beam", {}).get("l4_after") == sha(ART / "L4.png"):
        print("aqueduct_mend: the awning beam is already on L3: nothing to do", flush=True)
        return
    log = []
    r = awning_beam(log, dry)
    print("aqueduct_mend awning_beam:", r, flush=True)
    if not dry and log:
        rec["awning_beam"] = {**r, "l3_after": log[0]["after"], "l4_after": log[1]["after"]}
        RECORD.write_text(json.dumps(rec, indent=1))


if __name__ == "__main__":
    main()
    beam_main()
