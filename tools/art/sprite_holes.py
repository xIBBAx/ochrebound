"""Clean paint under the street's moving sprites (owner, 24 Nov 2026: "when walking ahead the background is getting torn;
that burn or blur effect must absolutely be resolved").

The hero frame's ships, birds, chimney smoke, balcony and market folk and laundry were cut out of the owner's painting as
sprites that move (SkyDrift ships cross the whole horizon, birds fly their own path, smoke breathes, rigs gesture, cloth
blows). The planes under them held an inpainted guess: ghost rigging, a hull outline, a brown smoke ghost, people's
silhouettes, smears. Play uncovers all of it, and tools/qa/reveal_map.py cannot see it (to the map those pixels are
the painting's own). Here ChatGPT removes only the moving object from the PAINTING's own crop (so it repaints with the
real context), the result is registered back onto the crop by SIFT and tone-matched on the untouched paint, then laid
into every plane at or behind the sprite's host inside the sprite's footprint (its alpha, widened) and wherever the
removal changed the paint next to it (loose rigging, the birds). Each plane gets the repaint through its own grade
(hero_frame_grade GRADES), so at the opening camera the composite in a hole is the clean painting.

    ~/.venvs/ochrebound/bin/python -I tools/art/sprite_holes.py place NAME CHATGPT.png   # register + check sheet
    living_extras.main() calls apply() after the patches.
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
D = ROOT / "ArtDirection/fill/sprite_holes"
SRC = ROOT / "ArtDirection/hero_frame"
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
ORDER = ["L0", "L1", "L2", "L3", "L4"]
# crop -> {host plane: [sprites whose footprint is a hole]}; "*dark" = every dark speck the removal took out (birds)
# the cut-outs that carried background with them (a wall blob and see-through cloth on laundry_a, the shadowed arch on
# laundry_b, see-through bodies and halos on the balcony and market folk): rebuilt as the painting where the removal
# changed it, solid, nothing behind; crop -> sprite
REMAKE = {"laundry": "laundry_a", "laundry_b": "laundry_b", "balcony": "balcony", "market": "market"}
LIMIT = {"laundry_a": (54, 0, 387, 178)}                  # sprite px box a remade cut-out may use
SPEC = {
    "ships": {"L1": ["ship_big", "ship_small"], "L2": ["*dark", "ship_big"]},   # the hull overlapped the deck (L2)
    "smoke": {"L2": ["smoke"]},
    "balcony": {"L3": ["balcony"]},
    "market": {"L3": ["market"]},
    "laundry": {"L4": ["laundry_a"]},
    "laundry_b": {},                    # the plane behind already holds a coherent repaint (plane_patch l3_under_b)
}
GROW = {"ship_big": 10, "ship_small": 8, "smoke": 14, "balcony": 8, "market": 8, "laundry_a": 8, "laundry_b": 8}
NEAR = {"ship_big": 60, "ship_small": 40, "smoke": 56, "balcony": 12, "market": 12, "laundry_a": 16, "laundry_b": 12}


def boxes():
    return json.loads((D / "boxes.json").read_text())


def rgb(p):
    return np.asarray(Image.open(p).convert("RGB")).astype(np.float32) / 255


def place(name, painting):
    orig = rgb(D / f"{name}_orig.png")
    H, W = orig.shape[:2]
    p0 = np.asarray(Image.open(painting).convert("RGB"))
    big = cv2.resize(p0, (int(round(p0.shape[1] * H / p0.shape[0])), H), interpolation=cv2.INTER_AREA)
    o8 = (orig * 255).astype(np.uint8)
    sift = cv2.SIFT_create(10000)
    k1, d1 = sift.detectAndCompute(cv2.cvtColor(big, cv2.COLOR_RGB2GRAY), None)
    k0, d0 = sift.detectAndCompute(cv2.cvtColor(o8, cv2.COLOR_RGB2GRAY), None)
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.72 * n.distance]
    M, inl = cv2.estimateAffine2D(np.float32([k1[m.queryIdx].pt for m in good]), np.float32([k0[m.trainIdx].pt for m in good]),
                                  method=cv2.RANSAC, ransacReprojThreshold=2.0)
    reg = cv2.warpAffine(big, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT).astype(np.float32) / 255
    # tone: per channel, a straight line fitted where the removal left the paint alone
    d = np.abs(reg - orig).max(2)
    same = cv2.erode((d < 0.08).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    for c in range(3):
        A = np.stack([reg[..., c][same], np.ones(int(same.sum()))], 1)
        k, b = np.linalg.lstsq(A, orig[..., c][same], rcond=None)[0]
        reg[..., c] = reg[..., c] * k + b
    reg = np.clip(reg, 0, 1)
    err = np.abs(reg - orig).mean(2)[same].mean() * 255
    Image.fromarray((reg * 255 + 0.5).astype(np.uint8)).save(D / f"{name}_clean.png")
    (D / f"{name}.json").write_text(json.dumps({"painting": str(painting), "inliers": int(inl.sum()), "matches": len(good),
                                                "affine": M.tolist(), "mean_error_untouched": round(float(err), 2)}, indent=1))
    hole, _ = holes(name)
    show = np.concatenate([orig, np.where(hole[..., None], reg, orig), reg], 1)
    Image.fromarray((show * 255).astype(np.uint8)).save(D / f"{name}_check.jpg", quality=90)
    print(f"{name}: {int(inl.sum())}/{len(good)} inliers, scale {np.hypot(M[0, 0], M[1, 0]):.4f}, "
          f"untouched error {err:.2f}/255, hole {int(hole.sum())} px -> {D / f'{name}_check.jpg'}")


def footprint(sprite, box):
    """The sprite's alpha placed on the crop (canvas px)."""
    meta = json.loads((SRC / "hero_frame.json").read_text())
    sp = meta["sprites"][sprite]
    x0, y0, x1, y1 = sp["rect_px"]
    a = np.asarray(Image.open(SRC / sp["file"]).convert("RGBA"))[..., 3].astype(np.float32) / 255
    if a.shape != (y1 - y0, x1 - x0):
        a = cv2.resize(a, (x1 - x0, y1 - y0), interpolation=cv2.INTER_AREA)
    bx0, by0, bx1, by1 = box
    out = np.zeros((by1 - by0, bx1 - bx0), np.float32)
    ix0, iy0, ix1, iy1 = max(x0, bx0), max(y0, by0), min(x1, bx1), min(y1, by1)
    out[iy0 - by0:iy1 - by0, ix0 - bx0:ix1 - bx0] = a[iy0 - y0:iy1 - y0, ix0 - x0:ix1 - x0]
    return out


def holes(name):
    """{host plane: hole mask on the crop} and the union."""
    box = boxes()[name]
    orig = rgb(D / f"{name}_orig.png")
    reg = rgb(D / f"{name}_clean.png")
    lum = lambda x: x @ np.float32([0.299, 0.587, 0.114])
    diff = np.abs(reg - orig).max(2)
    out = {}
    for host, sprites in SPEC[name].items():
        h = np.zeros(orig.shape[:2], bool)
        for s in sprites:
            if s == "*dark":                      # birds: small dark marks the removal took away, in open sky only
                L = lum(reg)
                mu = cv2.blur(L, (31, 31)); sd = np.sqrt(np.maximum(cv2.blur(L * L, (31, 31)) - mu * mu, 0))
                sky = (L > 0.58) & (sd < 0.10)                                      # bright and smooth: open air
                dk = L - lum(orig)
                m = (dk > 0.06).astype(np.uint8)
                n, lab, st, _ = cv2.connectedComponentsWithStats(m, 8)
                keep = [i for i in range(1, n) if 6 <= st[i, 4] <= 4000 and st[i, 2] <= 60 and st[i, 3] <= 36
                        and sky[lab == i].mean() > 0.4 and dk[lab == i].max() > 0.3]   # bird-sized ink, not a redrawn edge
                h |= cv2.dilate(np.isin(lab, keep).astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
                continue
            f = footprint(s, box) > 0.02
            for nm, spr in REMAKE.items():
                if spr == s and nm == name and (D / f"{name}_clean.png").exists():
                    a_, _, sl_ = remake_matte(name, s)
                    f[sl_] |= a_ > 0.02
            g = GROW.get(s, 8)
            core = cv2.dilate(f.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * g + 1, 2 * g + 1))).astype(bool)
            near = cv2.dilate(f.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * NEAR[s] + 1,) * 2)).astype(bool)
            loose = cv2.dilate((diff > 0.07).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool) & near
            h |= core | loose
        h = cv2.morphologyEx(h.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8)).astype(bool)
        out[host] = h
    u = np.zeros(orig.shape[:2], bool)
    for h in out.values():
        u |= h
    return u, out


def graded(name, grade):
    """The clean crop through a plane grade (PhotoCraft, exactly as hero_frame_grade grades the planes)."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import hero_frame_grade as hg
    out = D / f"{name}_clean_{grade}.png"
    src = D / f"{name}_clean.png"
    if not out.exists() or out.stat().st_mtime < src.stat().st_mtime:
        hg.pc(src, out, hg.GRADES[grade])
    return rgb(out)


def apply(planes):
    """planes: {"L0": RGBA uint8 array at painted size, ...} for Panel 1 (modified in place). Returns a log."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import hero_frame_grade as hg
    log = []
    for name, (x0, y0, x1, y1) in boxes().items():
        if not (D / f"{name}_clean.png").exists():
            continue
        _, per = holes(name)
        for host, h in per.items():
            w = np.clip(cv2.distanceTransform(h.astype(np.uint8), cv2.DIST_L2, 5) / 5.0, 0, 1)   # 5 px easing inside
            for k in ORDER[:ORDER.index(host) + 1]:
                if k not in planes:
                    continue
                c = graded(name, hg.PLANE_GRADE[k])
                P = planes[k][y0:y1, x0:x1].astype(np.float32) / 255
                touched = h & (P[..., 3] > 0.004)
                P[..., :3] = np.where(touched[..., None], c * w[..., None] + P[..., :3] * (1 - w[..., None]), P[..., :3])
                planes[k][y0:y1, x0:x1] = (np.clip(P, 0, 1) * 255 + 0.5).astype(np.uint8)
                log.append(f"{name}:{host}->{k} {int(touched.sum())} px")
        if name in DEBRIS:
            log += debris(planes, name)
    return log


DEBRIS = {"ships": "L2"}


def debris(planes, name):
    """Split debris in open sky (scraps, specks, a pole stub the layer split left on the far planes): where the far
    planes' own composite at the opening camera differs from the clean painting in bright smooth sky, as small marks
    only (never a whole cloud), repainted on every far plane with the clean sky."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import hero_frame_grade as hg
    x0, y0, x1, y1 = boxes()[name]
    host = DEBRIS[name]
    comp = np.zeros((y1 - y0, x1 - x0, 3), np.float32)
    for k in ORDER[:ORDER.index(host) + 1]:
        P = planes[k][y0:y1, x0:x1].astype(np.float32) / 255
        comp = comp * (1 - P[..., 3:]) + P[..., :3] * P[..., 3:]
    c = graded(name, hg.PLANE_GRADE[host])
    lab = lambda x: cv2.cvtColor((np.clip(x, 0, 1) * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    d = np.linalg.norm(lab(comp) - lab(c), axis=2)
    L = c @ np.float32([0.299, 0.587, 0.114])
    mu = cv2.blur(L, (41, 41)); sd = np.sqrt(np.maximum(cv2.blur(L * L, (41, 41)) - mu * mu, 0))
    sky = (L > 0.55) & (sd < 0.07)
    m = ((cv2.GaussianBlur(d, (0, 0), 0.8) > 12) & sky).astype(np.uint8)
    n, lb, st, _ = cv2.connectedComponentsWithStats(m, 8)
    keep = [i for i in range(1, n) if 4 <= st[i, 4] <= 2500]
    h = cv2.dilate(np.isin(lb, keep).astype(np.uint8), np.ones((7, 7), np.uint8)).astype(bool)
    w = np.clip(cv2.distanceTransform(h.astype(np.uint8), cv2.DIST_L2, 5) / 3.0, 0, 1)
    log = []
    for k in ORDER[:ORDER.index(host) + 1]:
        cg = graded(name, hg.PLANE_GRADE[k])
        P = planes[k][y0:y1, x0:x1].astype(np.float32) / 255
        t = h & (P[..., 3] > 0.004)
        P[..., :3] = np.where(t[..., None], cg * w[..., None] + P[..., :3] * (1 - w[..., None]), P[..., :3])
        planes[k][y0:y1, x0:x1] = (np.clip(P, 0, 1) * 255 + 0.5).astype(np.uint8)
        log.append(f"{name} debris->{k} {int(t.sum())} px ({len(keep)} marks)")
    return log


def remake_matte(name, sprite):
    """The object alone, on its sprite rect: where the painting differs from ChatGPT's clean repaint (Lab distance),
    holes filled, specks dropped, kept near the old cut-out; no bluish shadow-of-the-arch on the cloth lines."""
    meta = json.loads((SRC / "hero_frame.json").read_text())
    sp = meta["sprites"][sprite]
    x0, y0, x1, y1 = sp["rect_px"]
    bx0, by0, _, _ = boxes()[name]
    sl = (slice(y0 - by0, y1 - by0), slice(x0 - bx0, x1 - bx0))
    orig = rgb(D / f"{name}_orig.png")[sl]; clean = rgb(D / f"{name}_clean.png")[sl]
    lab = lambda x: cv2.cvtColor((x * 255).astype(np.uint8), cv2.COLOR_RGB2LAB).astype(np.float32)
    dE = np.linalg.norm(lab(orig) - lab(clean), axis=2)
    if not sprite.startswith("laundry"):
        # structure ChatGPT kept but nudged (an awning post a few px over) is not part of the figure: the smallest
        # distance to the repaint shifted up to 8 px sideways
        lo, lc = lab(orig), lab(clean)
        for dx in range(-8, 9, 2):
            if dx:
                dE = np.minimum(dE, np.linalg.norm(lo - np.roll(lc, dx, axis=1), axis=2))
    old = footprint(sprite, boxes()[name])[sl] > 0.02
    m = (cv2.GaussianBlur(dE, (0, 0), 1.0) > 18).astype(np.uint8)          # people: a clear change, not a wall tint
    if sprite == "laundry_b":
        # the old cut-out carried the arch's blue shade round its two cloths: keep what is not that shade
        o_ = footprint(sprite, boxes()[name])[sl] > 0.5
        warm = ((orig[..., 0] - orig[..., 2]) > -0.005) | ((orig @ np.float32([0.299, 0.587, 0.114])) < 0.3)
        m = cv2.morphologyEx((o_ & warm).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    elif sprite.startswith("laundry"):
        # cloth and line: saturated warm dye or dark ink; never the pale plaster behind, never the arch's blue shade
        hsv = cv2.cvtColor((orig * 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32) / 255
        L = orig @ np.float32([0.299, 0.587, 0.114])
        cloth = ((hsv[..., 1] > 0.2) | (L < 0.36)) & (orig[..., 2] - orig[..., 0] < 0.03)
        gone = cv2.GaussianBlur(dE, (0, 0), 1.0) > 12                       # and ChatGPT took it away (the arch it kept)
        m = cv2.morphologyEx((cloth & gone).astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
        hull = np.zeros_like(m)                                             # each cloth whole: its hull, cloth colours only
        for c_ in cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)[0]:
            if cv2.contourArea(c_) > 300:
                cv2.fillPoly(hull, [cv2.convexHull(c_)], 1)
        m = m | (hull & cloth.astype(np.uint8))
        if sprite in LIMIT:                                                 # inside the arch only (its stones stay plane)
            lx0, ly0, lx1, ly1 = LIMIT[sprite]
            lim = np.zeros_like(m); lim[ly0:ly1, lx0:lx1] = 1; m &= lim
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    near = cv2.dilate(old.astype(np.uint8), np.ones((13, 13), np.uint8))
    n, lb, st, _ = cv2.connectedComponentsWithStats(m & near, 8)
    m = np.isin(lb, [i for i in range(1, n) if st[i, 4] >= (150 if sprite.startswith("laundry") else 400)]).astype(np.uint8)
    ff = m.copy(); mk = np.zeros((m.shape[0] + 2, m.shape[1] + 2), np.uint8)
    for sx, sy in ((0, 0), (m.shape[1] - 1, 0), (0, m.shape[0] - 1), (m.shape[1] - 1, m.shape[0] - 1)):
        if ff[sy, sx] == 0:
            cv2.floodFill(ff, mk, (sx, sy), 1)
    holes_ = (1 - ff).astype(np.uint8)
    if sprite.startswith("laundry"):                                    # cloth: only pinholes (the line encloses plaster)
        nh, lh, sh_, _ = cv2.connectedComponentsWithStats(holes_, 8)
        holes_ = np.isin(lh, [i for i in range(1, nh) if sh_[i, 4] < 200]).astype(np.uint8)
    m = m | holes_                                                      # no see-through holes inside the object
    a = np.clip(cv2.GaussianBlur(m.astype(np.float32), (0, 0), 0.7) * 1.15, 0, 1)
    return a, orig, sl


def remake_sprites():
    """Rebuild the REMAKE cut-outs (graded with their host's grade) from a pristine base each run."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import hero_frame_grade as hg
    meta = json.loads((SRC / "hero_frame.json").read_text())
    log = []
    for name, sprite in REMAKE.items():
        if not (D / f"{name}_clean.png").exists():
            continue
        sp = meta["sprites"][sprite]
        base = D / f"S_{sprite}_base.png"
        if not base.exists():
            base.write_bytes((ART / sp["file"]).read_bytes())
        a, _, sl = remake_matte(name, sprite)
        og = D / f"{name}_orig_{hg.PLANE_GRADE[sp['host']]}.png"
        if not og.exists():
            hg.pc(D / f"{name}_orig.png", og, hg.GRADES[hg.PLANE_GRADE[sp["host"]]])
        c = rgb(og)[sl]
        out = ART / sp["file"]
        Image.fromarray((np.clip(np.dstack([c, a]), 0, 1) * 255 + 0.5).astype(np.uint8)).save(out)
        hg.edge_premultiply(out)
        log.append(f"{sprite} remade: {int((a > 0.5).sum())} px solid")
    return log


def rig_to_ships():
    """The ships' loose rigging (ropes the cut-out left on the plane, which apply() now cleans away) joins each ship's
    own sprite, so the opening frame keeps every rope and the ropes sail with their ship. Built from a pristine copy
    of the graded sprite each run (never compounding)."""
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import hero_frame_grade as hg
    if not (D / "ships_clean.png").exists():
        return []
    meta = json.loads((SRC / "hero_frame.json").read_text())
    bx0, by0, _, _ = boxes()["ships"]
    orig = rgb(D / "ships_orig.png"); clean = rgb(D / "ships_clean.png")
    lum = lambda x: x @ np.float32([0.299, 0.587, 0.114])
    # the painting itself through the grade (the clean crop's grade is a different image): grade the original crop once
    og = D / "ships_orig_upper.png"
    if not og.exists():
        hg.pc(D / "ships_orig.png", og, hg.GRADES["upper"])
    orig_g = rgb(og)
    log = []
    for name in ("ship_big", "ship_small"):
        sp = meta["sprites"][name]
        x0, y0, x1, y1 = sp["rect_px"]
        base = D / f"S_{name}_base.png"
        if not base.exists():
            base.write_bytes((ART / sp["file"]).read_bytes())
        S = np.asarray(Image.open(base).convert("RGBA")).astype(np.float32) / 255
        if S.shape[:2] != (y1 - y0, x1 - x0):
            continue
        sl = (slice(y0 - by0, y1 - by0), slice(x0 - bx0, x1 - bx0))
        dk = lum(clean[sl]) - lum(orig[sl])                              # how much darker the painting is: the ropes
        f = footprint(name, boxes()["ships"])[sl] > 0.02
        near = cv2.dilate(f.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * NEAR[name] + 1,) * 2)).astype(bool)
        la = np.clip((dk - 0.03) / 0.18, 0, 1) * near
        la = np.where(S[..., 3] > 0.9, 0, la)
        # a rope that runs past the sprite's rect thins out into the sky over its last 12 px (27 Nov 2026, the border
        # audit: the rigging met the rect's top, right and bottom at full strength, so as the ship sailed its ropes
        # ended on straight lines)
        hh_, ww_ = la.shape
        yy_, xx_ = np.mgrid[0:hh_, 0:ww_]
        edge = np.minimum(np.minimum(yy_, hh_ - 1 - yy_), np.minimum(xx_, ww_ - 1 - xx_)).astype(np.float32)
        t_ = np.clip((edge - 1) / 12.0, 0, 1)
        la = la * t_ * t_ * (3 - 2 * t_)
        a = S[..., 3] + la * (1 - S[..., 3])
        c = (S[..., :3] * S[..., 3:4] + orig_g[sl] * (la * (1 - S[..., 3]))[..., None]) / np.maximum(a[..., None], 1e-5)
        out = ART / sp["file"]
        Image.fromarray((np.clip(np.dstack([c, a]), 0, 1) * 255 + 0.5).astype(np.uint8)).save(out)
        hg.edge_premultiply(out)
        log.append(f"{name}: +{int((la > 0.3).sum())} px of rigging")
    return log


if __name__ == "__main__":
    if sys.argv[1] == "place":
        place(sys.argv[2], sys.argv[3])
