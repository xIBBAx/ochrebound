"""The living painting's small extras, cut from the owner's own paintings (never invented art):

    ~/.venvs/ochrebound/bin/python -I tools/art/living_extras.py

Run it LAST, after the whole grade chain (hero_frame_grade.py, then panel_grade.py --panel 2, 3, ...): a panel grade
keeps the previous panel's planes as it finds them, so a grade run after this would keep a plane with its pennants out.

  - fx/cloud_noise.png   a soft tileable noise (two octaves are sampled in WorldLit for the drifting cloud shadows)
  - fx/bokeh.png         an out-of-focus disc for the lens pollen in front of everything
  - fx/petal_N.png       jasmine flowers cut from Panel 2's painted vines (they fall from the vines on the wind)
  - flags/flag_*.png     the pennants on the far towers and piers, found by colour against the sky, cut out and painted
                         out of their plane (OpenCV Telea on a few dozen pixels), so the fluttering copy never doubles
  - far/walker_N.png     tiny figures for the high aqueduct decks: the painted townsfolk, downscaled and hazed to the
                         far plane's air
  - living.json          where each goes (canvas px of its panel, plane, panel)
A plane changed here is backed up first and recognised by hash, so a rerun starts from the graded original.
"""
from __future__ import annotations

import hashlib
import json
import shutil
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
WK = ROOT / "ArtDirection/work/living"
OUT = ART / "living"


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def original(p):
    """The graded plane as the grade left it (restored if this script changed it on an earlier run)."""
    WK.mkdir(parents=True, exist_ok=True)
    key = WK / (p.parent.name + "_" + p.name)
    mark = WK / (key.name + ".written")
    if mark.exists() and mark.read_text() == sha(p) and key.exists():
        shutil.copy(key, p)                     # ours: start again from the graded original
    else:
        shutil.copy(p, key)                     # fresh from the grade: keep it
    return key, mark


def tileable_noise(n=256, seed=7):
    rng = np.random.default_rng(seed)
    out = np.zeros((n, n), np.float32)
    f = np.fft.fftfreq(n)[:, None] ** 2 + np.fft.fftfreq(n)[None, :] ** 2
    for scale, w in ((10.0, 0.6), (24.0, 0.3), (60.0, 0.1)):
        g = np.exp(-f * (scale ** 2) * 2.0)
        out += w * np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((n, n))) * g)).astype(np.float32)
    out = (out - out.min()) / (out.max() - out.min())
    return (out * 255 + 0.5).astype(np.uint8)


def bokeh(n=96):
    yy, xx = np.mgrid[0:n, 0:n].astype(np.float32)
    r = np.hypot(xx - n / 2 + 0.5, yy - n / 2 + 0.5) / (n / 2)
    disc = np.clip((1.0 - r) / 0.12, 0, 1)                       # soft-edged disc
    rim = np.exp(-((r - 0.86) / 0.07) ** 2) * 0.35                # the faint bright rim of a real lens's bokeh
    a = np.clip(disc * (0.55 + rim), 0, 1)
    rgba = np.dstack([np.full_like(a, 255), np.full_like(a, 236), np.full_like(a, 190), a * 255]).astype(np.uint8)
    return rgba


def petals():
    """White jasmine flowers on Panel 2's painted vines: near-white, small, round-ish blobs."""
    src = ROOT / "ArtDirection/panel2/S_vines.png"
    a = np.asarray(Image.open(src).convert("RGBA"))
    rgb, al = a[..., :3].astype(np.float32), a[..., 3]
    hsv = cv2.cvtColor(a[..., :3], cv2.COLOR_RGB2HSV)
    white = ((hsv[..., 1] < 60) & (hsv[..., 2] > 200) & (al > 200)).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(white, 8)
    cands = [(st[i, 4], i) for i in range(1, n) if 40 <= st[i, 4] <= 900 and 0.5 < st[i, 2] / max(1, st[i, 3]) < 2.0]
    cands.sort(reverse=True)
    out = []
    for k, (_, i) in enumerate(cands[:3]):
        x, y, w, h = st[i, :4]
        m = (lab == i).astype(np.float32)
        m = cv2.GaussianBlur(cv2.dilate(m, np.ones((3, 3), np.uint8)), (0, 0), 0.8)
        crop = np.dstack([rgb, (m * 255)])[max(0, y - 3):y + h + 3, max(0, x - 3):x + w + 3].astype(np.uint8)
        p = OUT / "fx" / f"petal_{k}.png"; Image.fromarray(crop).save(p); out.append(p.name)
    return out


def planes():
    """(panel, plane name, path, origin x in plate px) for every graded far plane."""
    res = [(1, k, ART / f"{k}.png", 0) for k in ("L1", "L2", "L3")]
    for n in (2, 3, 4, 5):
        d = ART / f"Panel{n}"
        if not (d / f"panel{n}.json").exists():
            break
        ox = json.loads((d / f"panel{n}.json").read_text())["origin_px"][0]
        res += [(n, k, d / f"{k}.png", ox) for k in ("L1", "L2") if (d / f"{k}.png").exists()]
    return res


_PLATE = None
_FAR = None


def far_backdrop_plane(panel, k):
    """The continuous far backdrop (tools/art/far_backdrop.py: one painted strip for the whole street, the opening
    view's own pixels exact) for this panel's L1 / L2, and its normal map written beside the plane. None if the strip
    has not been painted."""
    global _FAR
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import far_backdrop as fb
    if not (fb.FAR / "strip_full.png").exists():
        return None
    if _FAR is None:
        _FAR = fb.canvases()
    c8, n8 = _FAR[(panel, k)]
    d = ART if panel == 1 else ART / f"Panel{panel}"
    Image.fromarray(n8, "RGBA").save(d / f"{k}_n.png", compress_level=6)
    return c8.copy()


def far_sky():
    """The sky plane (L0) from the far backdrop: Panel 1's whole and clean (the opening view's own sky exact),
    Panels 2-3's empty (Panel 1's now covers the whole walk; their torn edges made a seam in the sky)."""
    for panel in (1, 2, 3, 4, 5):
        d = ART if panel == 1 else ART / f"Panel{panel}"
        if not (d / "L0.png").exists():
            continue
        c8 = far_backdrop_plane(panel, "L0")
        if c8 is None:
            return
        Image.fromarray(c8, "RGBA").save(d / "L0.png", compress_level=6)
        print(f"far sky: panel {panel} L0: {(c8[..., 3] > 127).mean():.0%} solid", flush=True)


def painted_only(a, panel, k, ox):
    """A far plane keeps what the painting shows (its own pixels: where the split's source plane still carries the
    plate's exact colour) and a soft 20 px margin fading out by 80 px; everything it invented for the walk (the fills
    under removed houses and trees) is let go, so the walk shows the sky's own haze there, never a made-up slab. Small
    islands of sunlit leaves that depth sorted onto a far plane go too (a tree's tips, never the far blue cypresses)."""
    global _PLATE
    if k in ("L1", "L2"):
        far = far_backdrop_plane(panel, k)
        if far is not None:
            print(f"far backdrop: panel {panel} {k}: {(far[..., 3] > 127).mean():.0%} solid", flush=True)
            return far, True
    if k == "L3":
        # the mid-town block keeps its grade (its fills hold it together for the small camera moves round the hero
        # frame); only what lies well right of its painted block goes (a plant on a ledge, the ledge's lip and fill),
        # which on every camera but the hero frame's hangs in the sky over the next panel. Pixels the hero frame shows
        # stay. Far past Panel 1 the whole plane fades (Runtime CameraFade).
        if _PLATE is None:
            _PLATE = np.asarray(Image.open(ROOT / ("ArtDirection/plate_1234_x2.png" if (ROOT / "ArtDirection/plate_1234_x2.png").exists() else "ArtDirection/plate_123_x2.png")).convert("RGB")).astype(np.int16)
            hf_clean = np.asarray(Image.open(ROOT / "ArtDirection/hero_frame/plate_clean.png").convert("RGB")).astype(np.int16)
            _PLATE[:, :hf_clean.shape[1]] = hf_clean
        H, W = a.shape[:2]
        pl = _PLATE[:H - 200, :W - 200]
        own = np.zeros((H, W), bool)
        own[200:200 + pl.shape[0], 200:200 + pl.shape[1]] = (a[200:200 + pl.shape[0], 200:200 + pl.shape[1], 3] > 200) & \
            (np.abs(a[200:200 + pl.shape[0], 200:200 + pl.shape[1], :3].astype(np.int16) - pl).max(2) <= 6)
        n4, lab4, st4, _ = cv2.connectedComponentsWithStats(own.astype(np.uint8), 8)
        if n4 < 2:
            return a, False
        main = 1 + int(np.argmax(st4[1:, 4])); xr = int(st4[main, 0] + st4[main, 2])
        l4 = WK / "HeroFrame_L4.png"
        l4 = np.asarray(Image.open(l4 if l4.exists() else ART / "L4.png").convert("RGBA"))[..., 3].astype(np.float32) / 255
        seen = (a[..., 3].astype(np.float32) / 255 * (1 - l4)) > 0.02
        cut = np.zeros((H, W), bool); cut[:, xr + 500:] = True
        cut &= ~cv2.dilate(seen.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
        soft = cv2.GaussianBlur(cut.astype(np.float32), (0, 0), 6)
        out = a.copy(); out[..., 3] = (a[..., 3].astype(np.float32) * (1 - soft) + 0.5).astype(np.uint8)
        # the town continued left of the white house, where the press house hid it (painted in the owner's ChatGPT
        # thread, cut in by tools/art/l3_fill.py): it replaces the old LaMa smear there; hero-visible pixels stay
        fp = ROOT / "ArtDirection/fill/l3_left_fill.png"
        if fp.exists():
            f = np.asarray(Image.open(fp).convert("RGBA")).astype(np.float32) / 255
            fa = f[..., 3:4]
            zx = int(np.nonzero(f[..., 3].max(0) > 0.01)[0].max()) + 1 if (f[..., 3] > 0.01).any() else 0
            keep = cv2.dilate(seen.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool) | own
            o = out.astype(np.float32) / 255
            clear = np.zeros(o.shape[:2], bool); clear[:, :zx] = True; clear &= ~keep
            o[..., 3] = np.where(clear, 0, o[..., 3])
            pre = o[..., :3] * o[..., 3:4]
            comp_a = fa + o[..., 3:4] * (1 - fa)
            comp = (f[..., :3] * fa + pre * (1 - fa)) / np.maximum(comp_a, 1e-4)
            comp = np.where(keep[..., None], o[..., :3], comp); comp_a = np.where(keep[..., None], o[..., 3:4], comp_a)
            out = (np.clip(np.dstack([comp, comp_a]), 0, 1) * 255 + 0.5).astype(np.uint8)
            print(f"painted only: panel 1 L3: continued left of the house (to x {zx}), {int((fa[..., 0] > 0.5).sum())} px", flush=True)
            # thin loose bits (poles, a cord's end) standing apart from the block and the new houses: on the walk they
            # hang in open sky; a few hero-frame pixels of pole are the price
            sol = (out[..., 3] > 100).astype(np.uint8)
            n5, lab5, st5, _ = cv2.connectedComponentsWithStats(sol, 8)
            big = 1 + int(np.argmax(st5[1:, 4])) if n5 > 1 else 0
            loose = [i for i in range(1, n5) if i != big and st5[i, 4] < 4000]
            lm = cv2.dilate(np.isin(lab5, loose).astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
            out[..., 3] = np.where(lm, 0, out[..., 3])
            print(f"painted only: panel 1 L3: {len(loose)} loose bits dropped", flush=True)
        print(f"painted only: panel 1 L3: block ends at x {xr}; {int((cut & (a[..., 3] > 0)).sum())} px right of it removed", flush=True)
        return out, True
    src_p = ROOT / ("ArtDirection/hero_frame" if panel == 1 else f"ArtDirection/panel{panel}") / f"{k}.png"
    if not src_p.exists():
        return a, False
    if _PLATE is None:
        _PLATE = np.asarray(Image.open(ROOT / ("ArtDirection/plate_1234_x2.png" if (ROOT / "ArtDirection/plate_1234_x2.png").exists() else "ArtDirection/plate_123_x2.png")).convert("RGB")).astype(np.int16)
        hf_clean = np.asarray(Image.open(ROOT / "ArtDirection/hero_frame/plate_clean.png").convert("RGB")).astype(np.int16)
        _PLATE[:, :hf_clean.shape[1]] = hf_clean                     # Panel 1's planes were cut from the children-free plate
    src = np.asarray(Image.open(src_p).convert("RGBA")).astype(np.int16)
    H, W = src.shape[:2]
    own = np.zeros((H, W), bool)
    # canvas px (x, y) <-> plate px (x + ox - 200, y - 200)
    py0, py1 = 200, min(H, 200 + _PLATE.shape[0])
    xs = np.arange(W) + ox - 200; okx = (xs >= 0) & (xs < _PLATE.shape[1])
    if okx.any():
        xa, xb = int(np.argmax(okx)), int(len(okx) - np.argmax(okx[::-1]))
        pl = _PLATE[py0 - 200:py1 - 200, xs[xa]:xs[xb - 1] + 1]
        sv = src[py0:py1, xa:xb]
        own[py0:py1, xa:xb] = (sv[..., 3] > 127) & (np.abs(sv[..., :3] - pl).max(2) <= 6)
    own = cv2.morphologyEx(own.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)).astype(bool)
    # sunlit leaf islands among the own pixels
    hsv = cv2.cvtColor(np.ascontiguousarray(a[..., :3]), cv2.COLOR_RGB2HSV)
    leafy = (hsv[..., 0] >= 14) & (hsv[..., 0] <= 42) & (hsv[..., 1] > 70)
    n, lab, st, _ = cv2.connectedComponentsWithStats(own.astype(np.uint8), 8)
    area = np.maximum(st[:, 4], 1).astype(np.float64)
    lf = np.bincount(lab.ravel(), weights=leafy.ravel().astype(np.float64), minlength=n) / area
    drop = [i for i in range(1, n) if st[i, 4] < 20000 and lf[i] > 0.35]
    leaf_gone = np.isin(lab, drop)
    own &= ~leaf_gone
    if k == "L3":
        # the mid-town block's loose bits beyond its right end (a plant on a ledge, the ledge's lip): on every camera
        # but the hero frame's they hang in the sky over the next panel
        n4, lab4, st4, _ = cv2.connectedComponentsWithStats(own.astype(np.uint8), 8)
        if n4 > 1:
            main = 1 + int(np.argmax(st4[1:, 4])); xr = st4[main, 0] + st4[main, 2]
            bits = np.isin(lab4, [i for i in range(1, n4) if st4[i, 0] > xr + 500])
            own &= ~bits; leaf_gone |= bits
    # what the hero frame shows of this plane (Panel 1 only: its planes share one canvas and line up at the reference
    # camera; Panels 2-3 are never seen as painted, their far planes always drift against their near ones)
    if panel == 1:
        seen = a[..., 3].astype(np.float32) / 255
        for kk in ("L1", "L2", "L3", "L4"):
            if int(kk[1]) > int(k[1]):
                src_k = WK / f"HeroFrame_{kk}.png"                  # the graded original (this script may have
                src_k = src_k if src_k.exists() else ART / f"{kk}.png"  # changed the plane in an earlier run)
                seen = seen * (1 - np.asarray(Image.open(src_k).convert("RGBA"))[..., 3].astype(np.float32) / 255)
        seen = cv2.dilate((seen > 0.02).astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
        if k == "L3":       # the mid-town block's loose leaf tips float off it on every other camera: they go anyway
            seen &= ~cv2.dilate(leaf_gone.astype(np.uint8), np.ones((15, 15), np.uint8)).astype(bool)
    else:
        seen = np.zeros((H, W), bool)
    # scraps: dark, unhazed bits of near houses (a roof's edge, a chimney, a beam) that the depth split left on a far
    # plane where they peeked between nearer houses; under parallax they float off as slabs. The far planes' value band
    # is light (the owner's bible: 40-80 % L), so dark non-green pieces at an island's edge go, and thin dark seams too;
    # cypresses (dark olive-green) and the far roofs inside the city stay
    labc = cv2.cvtColor(np.ascontiguousarray(a[..., :3]), cv2.COLOR_RGB2LAB)[..., 0].astype(np.float32) / 2.55
    greenish = (hsv[..., 0] >= 22) & (hsv[..., 0] <= 95) & (hsv[..., 1] > 25)
    dk = cv2.morphologyEx((own & (labc < 52) & ~greenish).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8))
    n2, lab2, st2, _ = cv2.connectedComponentsWithStats(dk, 8)
    outside = ~own
    scraps = 0
    for i in range(1, n2):
        x, y, w, hh, ar = st2[i]
        if ar < 150:
            continue
        cm = lab2 == i
        Lm = float(labc[cm].mean())
        thin = hh <= 35 and w >= 8 * hh and Lm < 42
        ring = cv2.dilate(cm.astype(np.uint8), np.ones((31, 31), np.uint8)).astype(bool) & ~cm
        edge = (outside & ring).sum() / max(1, ring.sum())
        hidden = (seen & cm).sum() / ar < 0.1
        if panel == 1:
            go = hidden and (thin or (edge > 0.12 and ar >= 600))
        else:
            go = thin or (edge > 0.12 and ar < 15000) or (k == "L1" and edge > 0.12 and Lm < 47)
        if go:
            own &= ~cv2.dilate(cm.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool); scraps += 1
    # small loose specks of own paint, far from the island they came from
    n3, lab3, st3, _ = cv2.connectedComponentsWithStats(own.astype(np.uint8), 8)
    specks = [i for i in range(1, n3) if st3[i, 4] < 2500]
    if panel == 1:
        specks = [i for i in specks if (seen & (lab3 == i)).sum() / st3[i, 4] < 0.1]
    own &= ~np.isin(lab3, specks)
    dist = cv2.distanceTransform((~own).astype(np.uint8), cv2.DIST_L2, 5)
    # far planes end in a wide mist; the mid-town block (L3) ends at its own painted walls, a few pixels soft
    keep = np.clip(1.0 - (dist - 3.0) / 12.0, 0, 1) if k == "L3" else np.clip(1.0 - (dist - 20.0) / 60.0, 0, 1)
    out = a.copy()
    # the soft margin is air, not invented masonry: it continues the island's own colours (a normalised blur of the
    # painted pixels) lifted toward the plane's haze, so an island ends in mist, never in a grey LaMa smear
    rgbf = a[..., :3].astype(np.float32)
    w8 = own.astype(np.float32)
    num = cv2.GaussianBlur(rgbf * w8[..., None], (0, 0), 18); den = cv2.GaussianBlur(w8, (0, 0), 18)[..., None]
    ext = num / np.maximum(den, 1e-4)
    haze = np.percentile(rgbf[own], 75, axis=0) if own.any() else np.array([210, 214, 222], np.float32)
    mist = ext * 0.45 + haze * 0.55
    soft = ~own & ~(seen if panel == 1 else np.zeros_like(own))
    out[..., :3] = np.where(soft[..., None], np.clip(mist, 0, 255), rgbf).astype(np.uint8)
    out[..., 3] = (a[..., 3].astype(np.float32) * np.where(seen & ~own, 1.0, keep) + 0.5).astype(np.uint8) if panel == 1 else \
        (a[..., 3].astype(np.float32) * keep + 0.5).astype(np.uint8)
    print(f"painted only: panel {panel} {k}: kept {own.mean():.1%} own, dropped {len(drop)} leaf islands, "
          f"{scraps} scraps, {len(specks)} specks", flush=True)
    return out, True


def bridge_fill():
    """The bridge's face under the painting's dark foreground leaves: the split moved the leaves to their own (faster)
    plane and LaMa smeared the stone beneath; every camera but each panel's own shows the smear as the leaves slide
    off. Each smear is refilled with the painting's own masonry from the same rows (courses stay on their lines),
    shifted sideways by the offset whose surroundings match the hole's surroundings best, joins feathered."""
    global _PLATE
    if _PLATE is None:
        _PLATE = np.asarray(Image.open(ROOT / ("ArtDirection/plate_1234_x2.png" if (ROOT / "ArtDirection/plate_1234_x2.png").exists() else "ArtDirection/plate_123_x2.png")).convert("RGB")).astype(np.int16)
        hf_clean = np.asarray(Image.open(ROOT / "ArtDirection/hero_frame/plate_clean.png").convert("RGB")).astype(np.int16)
        _PLATE[:, :hf_clean.shape[1]] = hf_clean
    jobs = [(ART / "L4.png", ROOT / "ArtDirection/hero_frame/L4.png", 0)]
    for n in (2, 3, 4, 5):
        d = ART / f"Panel{n}"
        if not (d / f"panel{n}.json").exists():
            break
        jobs.append((d / "L4.png", ROOT / f"ArtDirection/panel{n}/L4.png", json.loads((d / f"panel{n}.json").read_text())["origin_px"][0]))
    for p, src_p, ox in jobs:
        if not src_p.exists():
            continue
        key, mark = original(p)
        a = np.asarray(Image.open(p).convert("RGBA")).copy()
        src = np.asarray(Image.open(src_p).convert("RGBA")).astype(np.int16)
        H, W = a.shape[:2]
        can = np.zeros((H, W, 3), np.int16); xs = np.arange(W) + ox - 200; okx = (xs >= 0) & (xs < _PLATE.shape[1])
        can[200:200 + _PLATE.shape[0], okx] = _PLATE[:, xs[okx]]
        own = (src[..., 3] > 200) & (np.abs(src[..., :3] - can).max(2) <= 8)
        band = np.zeros((H, W), bool); band[1600:1980] = True
        holes = cv2.morphologyEx(((src[..., 3] > 200) & ~own & band).astype(np.uint8), cv2.MORPH_OPEN, np.ones((7, 7), np.uint8))
        n_, lab, st, _ = cv2.connectedComponentsWithStats(holes, 8)
        rgb = a[..., :3].astype(np.float32); done = 0
        ownd = own & (a[..., 3] > 200)
        for i in range(1, n_):
            if st[i, 4] < 3000:
                continue
            m = cv2.dilate((lab == i).astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool) & (a[..., 3] > 200)
            if m.sum() < 200:                                    # the smear lies past the panel's seam (the next panel
                continue                                         # covers it there; 25 Nov 2026, Panel 4's seam moved left)
            ys, xs_ = np.nonzero(m)
            ring = cv2.dilate(m.astype(np.uint8), np.ones((41, 41), np.uint8)).astype(bool) & ~m & ownd
            ry, rx = np.nonzero(ring)
            best = None
            usable = ownd | (a[..., 3] < 30)                                 # painted stone, or an arch's opening
            for d in range(-1600, 1601, 4):
                if abs(d) < st[i, 2] + 8:
                    continue
                sx = xs_ - d
                if sx.min() < 0 or sx.max() >= W:
                    continue
                if usable[ys, sx].mean() < 0.97 or ownd[ys, sx].mean() < 0.6:
                    continue
                rsx = rx - d
                okr = (rsx >= 0) & (rsx < W)
                if okr.mean() < 0.9:
                    continue
                sc = float(np.mean((rgb[ry[okr], rx[okr]] - rgb[ry[okr], rsx[okr]]) ** 2))
                if best is None or sc < best[0]:
                    best = (sc, d)
            if best is None:
                continue
            d = best[1]
            wgt = np.clip(cv2.distanceTransform(m.astype(np.uint8), cv2.DIST_L2, 5) / 10.0, 0, 1)
            yy, xx = np.nonzero(m)
            rgb[yy, xx] = rgb[yy, xx] * (1 - wgt[yy, xx, None]) + rgb[yy, xx - d] * wgt[yy, xx, None]
            sa = a[yy, xx - d, 3].astype(np.float32); ta = a[yy, xx, 3].astype(np.float32)      # openings come along
            a[yy, xx, 3] = np.minimum(ta, ta * (1 - wgt[yy, xx]) + sa * wgt[yy, xx]).astype(np.uint8)
            done += 1
        if done:
            a[..., :3] = np.clip(rgb + 0.5, 0, 255).astype(np.uint8)
        panel = 1 if p.parent.name == "HeroFrame" else int(p.parent.name[5:])
        opened = gaps(a, panel, p)
        if done or opened:
            Image.fromarray(a).save(p); mark.write_text(sha(p))
        print(f"bridge fill: {p.parent.name}/{p.name}: {done} smears refilled with the painting's own masonry", flush=True)


def join_fix():
    """The join of Panel 1's and Panel 2's near planes on the rock and the bridge face (canvas rows 1380 down):
    Panel 1's real paint ends near global x 3550 there (beyond it the plane only carries a blurred edge extension),
    yet its cut ran on to x 3555-3671, so the walk showed a smeared ghost arch beside Panel 2's own. Panel 1 now
    ends at its paint and Panel 2 starts where its own paint starts; the strip between (no painting has it) is
    Panel 1's own pier continued: its masonry from the same rows, shifted sideways by the offset that joins best."""
    p1, p2 = ART / "L4.png", ART / "Panel2" / "L4.png"
    if not (p1.exists() and p2.exists()):
        return
    ox = json.loads((ART / "Panel2/panel2.json").read_text())["origin_px"][0]
    a1 = np.asarray(Image.open(p1).convert("RGBA")).copy(); a2 = np.asarray(Image.open(p2).convert("RGBA")).copy()
    y0, X0 = 1380, 3552                                                   # the opening view ends at 3551: untouched
    H = min(a1.shape[0], a2.shape[0])
    raw = (a2[y0:H, :, :3].max(2) > 0) & (a2[y0:H, :, :3].astype(np.int16).sum(2) > 30)
    starts = np.full(H - y0, -1)
    for r in range(H - y0):
        xs = np.nonzero(raw[r])[0]
        if len(xs):
            starts[r] = max(int(xs.min()) + 6 + ox, X0)
    ok = starts > 0
    hw = int((starts[ok] - X0).max()) if ok.any() else 0
    # the sideways offset: the copied column at X0 should continue column X0-1 (courses and joints line up)
    f1 = a1[y0:H, :, :3].astype(np.float32)
    best = None
    for d in range(hw + 16, hw + 160):
        e = float(np.mean(np.abs(f1[:, X0 - 1] - f1[:, X0 - d])) + np.mean(np.abs(f1[:, X0 - 2] - f1[:, X0 - 1 - d])))
        if best is None or e < best[0]:
            best = (e, d)
    d = best[1]
    n1 = 0
    for r in range(H - y0):
        if not ok[r]:
            continue
        xe = min(int(starts[r]) + 12, a1.shape[1])
        xs = np.arange(X0, xe)
        a1[y0 + r, xs] = a1[y0 + r, xs - d]; n1 += len(xs)
        a1[y0 + r, xe:, 3] = 0                                            # beyond: Panel 2's own paint
    n_fixed = 0
    for r in range(H - y0):
        if not ok[r]:
            continue
        start = int(starts[r]) - ox
        ramp = np.clip((np.arange(a2.shape[1]) - start) / 10.0, 0, 1)
        ramp[:start] = 0
        row = a2[y0 + r, :, 3].astype(np.float32)
        new = np.maximum(row, ramp * 255 * raw[r])
        n_fixed += int((new > row + 1).sum()); a2[y0 + r, :, 3] = (new + 0.5).astype(np.uint8)
    print(f"join: Panel 1's pier continued over {hw} px (offset {d}, {n1} px)", flush=True)
    for p, a in ((p1, a1), (p2, a2)):
        Image.fromarray(a).save(p)
        mark = WK / (p.parent.name + "_" + p.name + ".written")
        mark.write_text(sha(p))
    print(f"join: Panel 2 opened {n_fixed} px of its own paint", flush=True)


def canopy_to_near():
    """The fig tree's leaf tips that the depth split put on Panel 1's mid-town plane (L3, right of x 3300): the walk
    slid them off the tree (that plane scrolls at 48 %). They move onto the tree's own plane (L4), laid UNDER its
    paint: 'over' is associative, so the opening view is unchanged, and on every camera they stay on the tree."""
    p3, p4 = ART / "L3.png", ART / "L4.png"
    a3 = np.asarray(Image.open(p3).convert("RGBA")).copy(); a4 = np.asarray(Image.open(p4).convert("RGBA")).copy()
    # first, the mid-town plane's hidden pale fill behind the Door's pier (and a beam bracket above the vine): the
    # opening view barely sees them (the pier covers them), the walk's first metre shows them as a veil
    l5 = np.asarray(Image.open(ROOT / "ArtDirection/hero_frame/L5.png").convert("RGBA"))[..., 3].astype(np.float32) / 255
    vis3 = (1 - a4[..., 3].astype(np.float32) / 255) * (1 - l5)
    labv = cv2.cvtColor(np.ascontiguousarray(a3[..., :3]), cv2.COLOR_RGB2LAB).astype(np.float32)
    pale = (labv[..., 0] / 2.55 > 70) & (np.hypot(labv[..., 1] - 128, labv[..., 2] - 128) < 20)
    hsv3 = cv2.cvtColor(np.ascontiguousarray(a3[..., :3]), cv2.COLOR_RGB2HSV)
    leafy3 = (hsv3[..., 0] >= 25) & (hsv3[..., 0] <= 45) & (hsv3[..., 1] > 60)     # yellow-green, not brown wood
    rows = np.arange(a3.shape[0])[:, None]
    zone = np.zeros(a3.shape[:2], bool); zone[:, 2900:] = True
    band = np.zeros(a3.shape[:2], bool); band[:1360, 3105:] = True                  # right of the rock, above the hill
    veil = (a3[..., 3] > 0) & ~leafy3 & ((zone & pale & (vis3 < 0.3)) | (zone & (vis3 < 0.15) & (rows < 800)) |
                                         (band & (vis3 < 0.25)))
    a3[veil, 3] = 0
    print(f"canopy: {int(veil.sum())} px of hidden pale fill / bracket off the mid-town plane", flush=True)
    m = (a3[..., 3] > 8).astype(np.uint8); m[:, :3300] = 0
    n, lab, st, _ = cv2.connectedComponentsWithStats(cv2.dilate(m, np.ones((5, 5), np.uint8)), 8)
    hsv = cv2.cvtColor(np.ascontiguousarray(a3[..., :3]), cv2.COLOR_RGB2HSV)
    leafy = (hsv[..., 0] >= 14) & (hsv[..., 0] <= 45) & (hsv[..., 1] > 60)
    moved = 0
    for i in range(1, n):
        if st[i, 4] < 1500:
            continue
        cm = (lab == i) & (m > 0)
        if leafy[cm].mean() < 0.3:
            continue
        f = a3[cm].astype(np.float32) / 255; b = a4[cm].astype(np.float32) / 255
        fa, ba = f[:, 3:4], b[:, 3:4]
        oa = ba + fa * (1 - ba)                                   # the tree's paint over the leaf tips
        oc = (b[:, :3] * ba + f[:, :3] * fa * (1 - ba)) / np.maximum(oa, 1e-4)
        a4[cm] = (np.clip(np.hstack([oc, oa]), 0, 1) * 255 + 0.5).astype(np.uint8)
        a3[cm, 3] = 0; moved += int(cm.sum())
    if moved or veil.any():
        for p, a in ((p3, a3), (p4, a4)):
            Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print(f"canopy: {moved} px of the fig tree's leaf tips moved from the mid-town plane onto the tree's", flush=True)


def pier_top():
    """The Door pier's capstone edge and a bracket at its top, which the depth split peeled onto the far planes (the
    city's L2 and the mid-town's L3): in the opening view they line up with the pier, on the walk's first metre they
    slide off it. Moved back onto the pier's plane (L4), stacked as before (L4 over the L3 piece over the L2 piece:
    the opening view is unchanged); the thin slit they leave in the far aqueduct is filled from the stone around it."""
    p2, p3, p4 = ART / "L2.png", ART / "L3.png", ART / "L4.png"
    a2 = np.asarray(Image.open(p2).convert("RGBA")).copy(); a3 = np.asarray(Image.open(p3).convert("RGBA")).copy()
    a4 = np.asarray(Image.open(p4).convert("RGBA")).copy()
    box2 = np.zeros(a2.shape[:2], bool); box2[660:722, 3155:3545] = True
    hsv2 = cv2.cvtColor(np.ascontiguousarray(a2[..., :3]), cv2.COLOR_RGB2HSV)
    lab2 = cv2.cvtColor(np.ascontiguousarray(a2[..., :3]), cv2.COLOR_RGB2LAB)[..., 0].astype(np.float32) / 2.55
    warm = ((hsv2[..., 0] <= 30) & (hsv2[..., 1] > 35)) | (lab2 < 58)
    beam = box2 & warm & (a2[..., 3] > 20)
    beam = cv2.morphologyEx(beam.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)).astype(bool) & box2
    beam = cv2.dilate(beam.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool) & box2 & (a2[..., 3] > 0)
    hsv3 = cv2.cvtColor(np.ascontiguousarray(a3[..., :3]), cv2.COLOR_RGB2HSV)
    leafy3 = (hsv3[..., 0] >= 25) & (hsv3[..., 0] <= 45) & (hsv3[..., 1] > 60)
    box3 = np.zeros(a3.shape[:2], bool); box3[680:792, 3150:3312] = True
    brk = box3 & (a3[..., 3] > 0) & ~leafy3
    def over(top, bot):                                  # premultiplied 'over' of two RGBA float arrays (N x 4)
        ta, ba = top[:, 3:4], bot[:, 3:4]; oa = ta + ba * (1 - ta)
        return np.hstack([(top[:, :3] * ta + bot[:, :3] * ba * (1 - ta)) / np.maximum(oa, 1e-4), oa])
    m = beam | brk
    f2 = np.where(beam[..., None], a2, 0).astype(np.float32)[m] / 255
    f3 = np.where(brk[..., None], a3, 0).astype(np.float32)[m] / 255
    f4 = a4.astype(np.float32)[m] / 255
    a4[m] = (np.clip(over(f4, over(f3, f2)), 0, 1) * 255 + 0.5).astype(np.uint8)
    a3[brk, 3] = 0
    pier_cap(a4)
    # the far aqueduct under the beam: stone where stone surrounds it, air where the arch's opening does
    a2rgb = cv2.inpaint(np.ascontiguousarray(a2[..., :3]), beam.astype(np.uint8), 6, cv2.INPAINT_TELEA)
    al = a2[..., 3].astype(np.float32); al[beam] = 0
    num = cv2.GaussianBlur(al * (~beam), (0, 0), 4); den = cv2.GaussianBlur((~beam).astype(np.float32), (0, 0), 4)
    a2[..., :3] = np.where(beam[..., None], a2rgb, a2[..., :3])
    a2[beam, 3] = np.clip(num / np.maximum(den, 1e-4), 0, 255)[beam].astype(np.uint8)
    for p, a in ((p2, a2), (p3, a3), (p4, a4)):
        Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print(f"pier top: {int(beam.sum())} px of capstone edge (L2) and {int(brk.sum())} px of bracket (L3) back on the pier", flush=True)


def pier_cap(a4):
    """The Door pier's top, repainted from the owner's painting itself (in place, on L4): the depth split had shared
    its left capstone between the pier, the mid-town and the city, so whatever stack of soft pieces stood in for it
    let the far aqueduct's pale stone through as a wisp, and its rim kept a pale outline that would slide with the pier.
    The painting's own stone there (warm or inked, never the cool sky and aqueduct behind it) is colour-mapped onto the
    graded pier (a per-channel fit on the pier's own solid stone) and laid opaque; anything pale left in the box goes."""
    PAD = 200                                                         # the plate sits 200 px into the canvas
    y0, y1, x0, x1 = 650, 900, 3120, 3420                           # canvas px (painted size), the pier's top
    plate = np.asarray(Image.open(ROOT / "ArtDirection/hero_frame/plate_clean.png").convert("RGB"))
    P = plate[y0 - PAD:y1 - PAD, x0 - PAD:x1 - PAD]
    lab = cv2.cvtColor(np.ascontiguousarray(P), cv2.COLOR_RGB2LAB).astype(np.float32)
    L, A_, B_ = lab[..., 0] / 2.55, lab[..., 1] - 128, lab[..., 2] - 128
    stone = (B_ > 9) | (L < 42) | (A_ > 6)                           # warm stone, moss, ink: not the cool air behind
    stone = cv2.morphologyEx(stone.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    stone = cv2.morphologyEx(stone, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    n, lab_, st, _ = cv2.connectedComponentsWithStats(stone, 8)
    big = 1 + int(np.argmax(st[1:, 4])) if n > 1 else 0
    stone = (lab_ == big)                                            # the pier itself, one piece
    stone[:, :45] = False                                            # left of the capstone: the fig's leaves and the city
    box = a4[y0:y1, x0:x1].astype(np.float32) / 255
    ref = stone & (box[..., 3] > 0.98)
    ref[:60] = False                                                 # fit on the pier's body below the capstone
    Pf = P.astype(np.float32) / 255
    out = Pf.copy()
    for c in range(3):
        x, y = Pf[..., c][ref], box[..., c][ref]
        k = float(np.clip(np.cov(x, y)[0, 1] / max(np.var(x), 1e-5), 0.6, 1.5))
        out[..., c] = Pf[..., c] * k + (y.mean() - k * x.mean())
    w = cv2.GaussianBlur(stone.astype(np.float32), (0, 0), 0.8)      # the painting's own anti-aliased rim
    # replaced: the capstone rows whole (the wisp is inside its stone), below them only what was not already solid,
    # eased over 30 rows so the graded pier and the mapped painting meet without a seam
    rows = np.clip((800 - (y0 + np.arange(y1 - y0))) / 30.0, 0, 1)[:, None]
    w = w * np.maximum(rows, (box[..., 3] < 0.98).astype(np.float32))
    rgb = out * w[..., None] + box[..., :3] * (1 - w[..., None])
    alpha = np.maximum(w, box[..., 3] * cv2.GaussianBlur(stone.astype(np.float32), (0, 0), 2.5))
    # only what really is pale (light, low chroma: the beam's sliver, the outline). Until 26 Nov 2026 this took every
    # non-stone pixel in the top 170 rows, and the left 45 columns (the fig's ivy on the wall, kept out of the stone mask
    # above) went with it: a straight-sided slot in the wall left of the Door at the opening, the King showing through.
    lbox = cv2.cvtColor(np.ascontiguousarray((box[..., :3] * 255).astype(np.uint8)), cv2.COLOR_RGB2LAB).astype(np.float32)
    light = (lbox[..., 0] / 2.55 > 68) & (np.hypot(lbox[..., 1] - 128, lbox[..., 2] - 128) < 22)
    pale = ~stone & light & (box[..., 3] > 0) & (np.arange(y1 - y0)[:, None] < 170)
    alpha[pale] = np.minimum(alpha[pale], w[pale])                   # the pale outline and the beam's sliver
    box[..., :3] = np.clip(rgb, 0, 1); box[..., 3] = np.clip(alpha, 0, 1)
    a4[y0:y1, x0:x1] = (box * 255 + 0.5).astype(np.uint8)
    print(f"pier cap: {int(stone.sum())} px of the painting's pier top laid on the pier", flush=True)


def junction():
    """The mid-town plane where the market's red awning meets the white house's roof post (tools/art/l3_junction.py):
    the awning's bits the opening view sees on L3 go onto the awning's plane (L4, under its paint: the view is
    unchanged, and they travel with the awning); the band the opening view cannot see (the awning's pale LaMa ghost,
    smears) takes the repaint from the owner's ChatGPT thread, open sky left open."""
    F = ROOT / "ArtDirection/fill"
    if not (F / "l3_junction_fill.png").exists():
        return
    x0, x1, y0, y1 = 850, 1983, 450, 1300
    hole = np.load(F / "l3_junction_mask.npy"); seen = np.load(F / "l3_awning_bits_seen.npy")
    fill = np.asarray(Image.open(F / "l3_junction_fill.png").convert("RGBA")).astype(np.float32) / 255
    p3, p4 = ART / "L3.png", ART / "L4.png"
    a3 = np.asarray(Image.open(p3).convert("RGBA")).copy(); a4 = np.asarray(Image.open(p4).convert("RGBA")).copy()
    c3 = a3[y0:y1, x0:x1].astype(np.float32) / 255; c4 = a4[y0:y1, x0:x1].astype(np.float32) / 255
    t, b = c4[seen], c3[seen]                                        # L4 over the awning bit: the view as it was
    ta, ba = t[:, 3:4], b[:, 3:4]; oa = ta + ba * (1 - ta)
    c4[seen] = np.hstack([(t[:, :3] * ta + b[:, :3] * ba * (1 - ta)) / np.maximum(oa, 1e-4), oa])
    c3[hole] = fill[hole]                                            # the repaint (alpha 0 where it is open sky)
    a3[y0:y1, x0:x1] = (np.clip(c3, 0, 1) * 255 + 0.5).astype(np.uint8)
    a4[y0:y1, x0:x1] = (np.clip(c4, 0, 1) * 255 + 0.5).astype(np.uint8)
    for p, a in ((p3, a3), (p4, a4)):
        Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print(f"junction: {int(seen.sum())} px of the awning's edge onto its own plane, {int(hole.sum())} px of the "
          f"mid-town repainted ({int((fill[..., 3][hole] > 0.5).sum())} built, the rest open sky)", flush=True)


def awning_span():
    """The market's red awning, cut from the near plane into a sprite of its own for the DepthSpan mesh (Unity
    HeroFrameBuilder): it hangs from the pergola's post (near plane, canvas x ~1250) to the post on the white house's
    roof (mid-town, x ~1600), so its columns follow the camera from the one plane's share to the other's and it never
    tears off either end. Its far edge, knot and hem (moved onto L4 by junction()) go with it. Only the free part right
    of the pergola post is cut; left of it the awning stays on the near plane (the post and the plants overlap it)."""
    import hero_frame_grade as hg
    x0, x1, y0, y1 = 1248, 1632, 660, 944                            # canvas px (painted size), the free part
    p4 = ART / "L4.png"
    a4 = np.asarray(Image.open(p4).convert("RGBA")).copy()
    c = a4[y0:y1, x0:x1]
    lab = cv2.cvtColor(np.ascontiguousarray(c[..., :3]), cv2.COLOR_RGB2LAB).astype(np.float32)
    L, B = lab[..., 0] / 2.55, lab[..., 2] - 128
    m = c[..., 3] > 8
    stone = (L > 70) & (B < 22) & (np.arange(y1 - y0)[:, None] > 225)  # the white parapet under its left end
    m &= ~stone
    n, lab_, st, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), 8)
    if n < 2:
        print("awning span: nothing to cut", flush=True); return
    big = 1 + int(np.argmax(st[1:, 4]))
    keep = np.isin(lab_, [big] + [i for i in range(1, n) if st[i, 4] >= 150 and i != big])
    ys, xs = np.nonzero(keep)
    bx0, by0 = int(xs.min()), int(ys.min())
    bw, bh = -(-(int(xs.max()) + 1 - bx0) // 4) * 4, -(-(int(ys.max()) + 1 - by0) // 4) * 4
    out = np.zeros((bh, bw, 4), np.uint8)
    sub = c[by0:by0 + bh, bx0:bx0 + bw]; km = keep[by0:by0 + bh, bx0:bx0 + bw]
    out[:sub.shape[0], :sub.shape[1]][km] = sub[km]
    sp = ART / "S_awning_span.png"
    Image.fromarray(out).save(sp); hg.edge_premultiply(sp)
    c[keep, 3] = 0
    a4[y0:y1, x0:x1] = c
    Image.fromarray(a4).save(p4); (WK / (p4.parent.name + "_" + p4.name + ".written")).write_text(sha(p4))
    rect = [x0 + bx0, y0 + by0, x0 + bx0 + bw, y0 + by0 + bh]
    (ART / "awning_span.json").write_text(json.dumps({"file": "S_awning_span.png", "rect_px": rect,
                                                       "near_x_px": 1250.0, "far_x_px": 1600.0}, indent=1))
    print(f"awning span: {int(keep.sum())} px cut from the near plane, rect {rect}", flush=True)


ARCHES_BY_SHAPE = {2: [(1548, 1976, 88, 200)]}          # (centre x, springing y, half width, rise) on the canvas


def arch_openings():
    """The bridge's arches in Panels 2 and 3 (owner, 24 Nov: the walk showed a pale, streaky smear in them): the depth
    split kept their openings on the walkway's own plane, painted over with a flat grey-blue haze, so they read as a
    wall of fog. They are opened (alpha 0, 1.5 px soft) wherever the opening's haze is, so the far city and hills show
    through them at their own depth, as Panel 1's arches show its lower town. Only haze-coloured paint below the deck
    that reaches the plate's bottom edge counts (an arch opening is open to the bottom); stone, ivy, shadow stay."""
    for panel in (2, 3, 4, 5):
        p = ART / f"Panel{panel}" / "L4.png"
        if not p.exists():
            continue
        a = np.asarray(Image.open(p).convert("RGBA")).copy()
        lab = cv2.cvtColor(np.ascontiguousarray(a[..., :3]), cv2.COLOR_RGB2LAB).astype(np.float32)
        L, A_, B_ = lab[..., 0] / 2.55, lab[..., 1] - 128, lab[..., 2] - 128
        haze = (((L > 40) & (B_ < 10)) | ((L > 48) & (B_ < 14))) & (np.abs(A_) < 9) & (a[..., 3] > 127)
        haze[:1730] = False
        m = cv2.morphologyEx(haze.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
        m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
        n, lab_, st, _ = cv2.connectedComponentsWithStats(m, 8)
        bottom = 1974 - 14                                               # the plate's last rows (painted size)
        keep = [i for i in range(1, n) if st[i, 4] >= 2500 and st[i, 1] + st[i, 3] >= bottom]
        open_ = np.isin(lab_, keep)
        if not open_.any():
            continue
        # inside each opening, the haze's darker specks too (never green ivy, never warm stone)
        near_ = cv2.dilate(open_.astype(np.uint8), np.ones((15, 15), np.uint8)).astype(bool)
        loose = near_ & (((L > 32) & (B_ < 13)) | ((L > 45) & (B_ < 17))) & (A_ > -5) & (A_ < 10) & (a[..., 3] > 60)
        loose[:1730] = False
        open_ = cv2.morphologyEx((open_ | loose).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8)).astype(bool) & near_
        # an arch whose inside the split left as warm grey mush (Panel 2's first full arch, at the join with Panel 1's
        # bridge): opened by its shape, a half-ellipse on its springing line; ivy in front of it stays
        for cx, cy, rx, ry in ARCHES_BY_SHAPE.get(panel, []):
            yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
            inside = (((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1) & (yy >= 1730)
            green = (A_ < -4) & (B_ > 12)
            open_ |= inside & ~green & (a[..., 3] > 60)
        # the opening's own rows below the plate too (never seen; keeps filtering clean), and a soft 1.5 px rim
        cols = open_.any(0)
        low = np.zeros_like(open_); low[1974:, :] = cols[None, :]
        open_ |= low & (a[..., 3] > 0)
        soft = np.clip(cv2.GaussianBlur(open_.astype(np.float32), (0, 0), 1.5) * 1.6, 0, 1)
        a[..., 3] = (a[..., 3].astype(np.float32) * (1 - soft) + 0.5).astype(np.uint8)
        Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
        print(f"arches: Panel{panel}/L4: {len(keep)} openings, {int(open_[:1974].sum())} px opened onto the far city", flush=True)


def patches(only=None):
    """Repaint patches (tools/art/plane_patch.py): holes the walk uncovers in a plane, repainted in the owner's
    ChatGPT thread and laid in solid (built) or clear (open air); everything outside a hole stays as it was.
    `only`: just these patches (re-laid after sprite_holes, which lays the painting's OLD paint under the moving
    sprites: under the ships it punched old-sky squares and specks into the clean sky twin, and under the chimney
    smoke it put the mid-town chimney's ghost back onto the far city; 25 Nov 2026)."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import plane_patch as pp
    files = {}
    sel = {k: v for k, v in pp.PATCHES.items() if only is None or k in only}
    for sp in sel.values():
        p = ART / sp["plane"]
        if p.exists() and (pp.FILL / f"patch_{[k for k, v in sel.items() if v is sp][0]}_fill.png").exists():
            files[sp["plane"]] = np.asarray(Image.open(p).convert("RGBA")).copy()
    if not files:
        return
    done = pp.apply_all(files, sel)
    for name, a in files.items():
        p = ART / name
        Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print("patches: " + ", ".join(f"{k} ({v} px)" for k, v in done.items()), flush=True)


def sky_end():
    """The sky plane's right end (owner, 24-25 Nov 2026: no hard edges, no flat fills): L0's painted sky stopped at canvas
    col 3752 in a flat band and ended at 3948, so a wide screen at the street's right end showed a straight vertical edge
    in the sky. ChatGPT continued the painted sky 600 px past it (fill/session_dd6e/sky_end_chatgpt.png, same framing as
    sky_end_input.png); its tone is fitted on the real paint left of col 3700, it is laid in from 3700 over a 60 px
    blend, and the plane is widened to pad4's 4352. Below the repaint (behind the far range) its lowest sky is mirrored
    down, never a flat colour."""
    d = ROOT / "ArtDirection/fill/session_dd6e"
    f, bx = d / "sky_end_chatgpt.png", d / "sky_end_box.txt"
    p = ART / "L0.png"
    if not (f.exists() and bx.exists() and p.exists()):
        return
    S0, S1, R0, R1, end = [int(v) for v in bx.read_text().split()]
    a = np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255
    h, w = a.shape[:2]
    W = 4352
    rep = np.asarray(Image.open(f).convert("RGB").resize((S1 - S0, R1 - R0), Image.LANCZOS)).astype(np.float32) / 255
    X0, X1 = 3700, 3760
    ref = a[R0:R1, S0:X0]
    ok = (ref[..., 3] > 0.95) & (cv2.GaussianBlur(ref[..., :3].mean(2), (0, 0), 3) > 0.3)
    for c in range(3):
        x, y = rep[:, :X0 - S0, c][ok], ref[..., c][ok]
        k, b = np.polyfit(x, y, 1)
        rep[..., c] = rep[..., c] * k + b
    rep = np.clip(rep, 0, 1)
    out = np.zeros((h, max(w, W), 4), np.float32); out[:, :w] = a
    cols = np.arange(X0, W)
    wt = np.clip((cols - X0) / float(X1 - X0), 0, 1); wt = (wt * wt * (3 - 2 * wt))[None, :, None]
    seg = rep[:, X0 - S0:W - S0]
    out[R0:R1, X0:W, :3] = out[R0:R1, X0:W, :3] * (1 - wt) + seg * wt
    out[R0:R1, X0:W, 3] = np.maximum(out[R0:R1, X0:W, 3], wt[..., 0])
    # below the repaint: its lowest 600 rows mirrored down (the haze near the horizon), into what was empty only
    n = h - R1
    if n > 0:
        src = seg[::-1][:min(n, seg.shape[0])]
        mir = np.concatenate([src] * (n // src.shape[0] + 1), 0)[:n]
        blank = out[R1:, X0:W, 3] < 0.5
        cur = out[R1:, X0:W]
        cur[..., :3] = np.where(blank[..., None], mir, cur[..., :3]); cur[..., 3] = np.where(blank, 1.0, cur[..., 3])
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(p)
    (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print(f"sky end: L0 {w} -> {out.shape[1]} px wide, painted sky from col {X0}", flush=True)


def pinholes():
    """Small see-through holes enclosed by solid paint (tools/art/pinholes.py), closed with each plane's own brushwork:
    the sky showed through a hole in the forge's ceiling (Panel 2's street plane) at cam 22.5-24."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import pinholes as ph
    log = []
    for rel in [f"L{i}.png" for i in range(1, 6)] + [f"Panel{p}/L{i}.png" for p in (2, 3, 4, 5) for i in range(1, 6)]:
        p = ART / rel
        if not p.exists():
            continue
        b, n, px = ph.fix(np.asarray(Image.open(p).convert("RGBA")))
        if n:
            Image.fromarray(b).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
            log.append(f"{rel} {n} holes {px} px")
    print("pinholes: " + (", ".join(log) or "none"), flush=True)


def ink():
    """Lost-and-found edges on every painted plane and cut-out (tools/art/ink_soften.py; owner, 24-25 Nov 2026: strip back
    heavy dark outlines on the background, the props and the background folk; only Kai and Ishia keep their hero ink).
    Graded by depth: the far air loses nearly all its ink, the street keeps a readable trace. Runs last, on the planes as
    every other step left them; L5 and the cut-outs (which no earlier step restores) keep a pre-ink copy by hash, so a
    rerun starts from that copy and never softens twice."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import ink_soften as ink_
    S = ink_.STRENGTH
    jobs = []
    for d in [ART] + [ART / f"Panel{n}" for n in (2, 3, 4, 5)]:
        if not d.exists():
            continue
        for k in ("L1", "L2", "L3", "L4", "L5"):
            if (d / f"{k}.png").exists():
                jobs.append((d / f"{k}.png", S[k]))
        for f in sorted(d.glob("S_*.png")):
            st = 0.0 if "smoke" in f.name else S["L2"] if "ship" in f.name else S["npc"]
            jobs.append((f, st))
    done = []
    for p, st in jobs:
        if st <= 0:
            continue
        tag = p.parent.name + "_" + p.name
        pre, post = WK / ("ink_" + tag), WK / ("ink_" + tag + ".post")
        px = lambda q: hashlib.sha256(np.asarray(Image.open(q).convert("RGBA")).tobytes()).hexdigest()   # pixels, not bytes
        if post.exists() and post.read_text() == px(p) and pre.exists():
            shutil.copy(pre, p)                 # ours from the last run and untouched since: start from its pre-ink copy
        else:
            shutil.copy(p, pre)
        a = np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255
        out = ink_.soften(a, st)
        if p.name.startswith("S_"):            # cut-outs are stored premultiplied (edge_premultiply): soften straight colour
            Image.fromarray(np.asarray(Image.open(pre).convert("RGBA"))).save(p)
            ink_.premul_file(p, st)
        else:
            Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(p)
        post.write_text(px(p))
        mk = WK / (tag + ".written")
        if mk.exists():
            mk.write_text(sha(p))               # the plane is still "ours" for original() on the next run
        done.append(f"{tag} {st}")
    print("ink: " + ", ".join(done), flush=True)


def titan_clear():
    """Orom-Bael lies on the range BEHIND the city's plane (L2): over him, L2 must hold only what is really built
    (owner, 26 Nov 2026, of the lying Titan: "look at the bottom of it, it looks like it's trimmed"). Under the city's
    skyline far_backdrop bakes whatever the opening view showed into L2, and where the painting's old chimney smoke
    counted as city that was a whole block of sky and hills, which the tower repaint (plane_patch l2_tower) then painted
    as sky: in front of him it stood as a pale sheet with a straight edge, and a sky-coloured halo rode round the tower's
    top. Inside the footprint any camera shows him behind L2 (far_backdrop.titan_footprint), L2 paint goes where the
    split does not call it city (sky, baked hills), or where its local colour just repeats what lies behind it at the
    opening view (L0's sky over L1's hills: the old smoke, now sky); building edges (the city mask grown 4 px), red
    pennant cloth and its pole stay. The opening view is unchanged but for him."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import far_backdrop as fb
    tfp = fb.titan_footprint()
    p = ART / "L2.png"
    if tfp is None or not p.exists():
        return
    cls = fb.LAST_CLS
    if cls is None:
        cls, _ = fb.classify(fb.strip("full"))
    a2 = np.asarray(Image.open(p).convert("RGBA")).copy()
    H, W = a2.shape[:2]
    def fit(q):
        out = np.zeros((H, W, 4), np.float32); im = np.asarray(Image.open(q).convert("RGBA")).astype(np.float32) / 255
        h, w = min(H, im.shape[0]), min(W, im.shape[1]); out[:h, :w] = im[:h, :w]; return out
    l0, l1 = fit(ART / "L0.png"), fit(ART / "L1.png")
    beh = l0[..., :3] * l0[..., 3:4] + 0.8 * (1 - l0[..., 3:4])
    beh = beh * (1 - l1[..., 3:4]) + l1[..., :3] * l1[..., 3:4]
    f2 = a2.astype(np.float32) / 255
    d = cv2.GaussianBlur(np.linalg.norm(f2[..., :3] - beh, axis=2), (0, 0), 3)
    city = np.zeros((H, W), np.uint8)
    cq = cv2.resize((cls == 2).astype(np.float32), (fb.STRIP_W, fb.Y1 - fb.Y0), interpolation=cv2.INTER_LINEAR) > 0.5
    w_ = min(W, fb.STRIP_W); city[fb.Y0:fb.Y1, :w_] = cq[:, :w_]
    city = cv2.dilate(city, np.ones((9, 9), np.uint8)).astype(bool)
    hsv = cv2.cvtColor(np.ascontiguousarray(a2[..., :3]), cv2.COLOR_RGB2HSV)
    red = (((hsv[..., 0] <= 12) | (hsv[..., 0] >= 172)) & (hsv[..., 1] > 90) & (hsv[..., 2] > 80))
    red = cv2.dilate(red.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    fp = np.zeros((H, W), bool); fp[:min(H, tfp.shape[0]), :min(W, tfp.shape[1])] = tfp[:H, :W]
    # a pennant keeps its pole: within ~40 px of red cloth, what is clearly darker than the sky and hills behind it (the
    # thin pole the blur above would average into the sky) stays, so no flag floats free over him
    lum = lambda c: 0.2126 * c[..., 0] + 0.7152 * c[..., 1] + 0.0722 * c[..., 2]
    near_red = cv2.dilate(red.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (81, 81))).astype(bool)
    pole = near_red & (np.linalg.norm(f2[..., :3] - beh, axis=2) > 0.08) & (lum(f2[..., :3]) < lum(beh) - 0.04)
    gone = fp & (a2[..., 3] > 5) & (~city | (d < 0.08)) & ~red & ~pole
    gone = cv2.morphologyEx(gone.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    soft = cv2.GaussianBlur(gone.astype(np.float32), (0, 0), 1.2)
    a2[..., 3] = (a2[..., 3].astype(np.float32) * (1 - soft) + 0.5).astype(np.uint8)
    Image.fromarray(a2).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print(f"titan clear: {int(gone.sum())} px of sky, hills and old smoke off the city's plane in front of Orom-Bael",
          flush=True)


def far_east():
    """The far panorama continued past the aqueduct's end tower (tools/art/far_east.py, 26 Nov 2026): Panel 2's city
    plane takes the keyed east outpaint, its range plane the land twin behind the aqueduct (both were flat filler or
    nothing where the end of the street now looks)."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import far_east as fe
    if not (fe.fb.FAR / "strip_east.png").exists():
        return
    for k, fn in (("L2", fe.extend_city), ("L1", fe.range_twin)):
        p = ART / "Panel2" / f"{k}.png"
        if not p.exists():
            continue
        a = np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255
        Image.fromarray((np.clip(fn(a), 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(p)
        (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print("far east: Panel 2's city and range planes continued past the aqueduct's end", flush=True)


def arch_islands():
    """Old Kiln Square's lower bridge arches (Panel 4's street plane, 26 Nov 2026 audit): loose islands of paint the
    arch opening left inside the openings (ochre leaf and house scraps floating in the far valley) go, with their soft
    rims; the bridge's own body and rim stay."""
    p = ART / "Panel4" / "L4.png"
    if not p.exists():
        return
    a = np.asarray(Image.open(p).convert("RGBA")).copy()
    y0 = int(a.shape[0] * 0.73)                                      # below the deck: the lower arches
    op = a[..., 3] > 128
    n, lab, st, _ = cv2.connectedComponentsWithStats(op[y0:].astype(np.uint8), 8)
    if n < 3:
        return
    big = 1 + int(np.argmax(st[1:, 4]))
    kill = np.zeros(op.shape, bool); main = np.zeros(op.shape, bool); main[y0:] = lab == big
    for i in range(1, n):
        if i != big and st[i, 4] < 23000:
            kill[y0:] |= lab == i
    rim = cv2.dilate(kill.astype(np.uint8), np.ones((7, 7), np.uint8)).astype(bool) & (a[..., 3] > 0) & \
        ~cv2.dilate(main.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool)
    k = kill | rim
    a[k, 3] = 0
    Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print(f"arch islands: {int(k.sum())} px of loose paint out of Old Kiln Square's lower arches", flush=True)


def opening_rims():
    """The bridge arches' inner edges (25 Nov 2026, Arch #3 under the Door at the opening): where an arch was opened on a
    street plane (the depth split for Panel 1, arch_openings() for the others) its edge pixels kept the painting's own
    sky in the arch, nearly opaque, so a 1-2 px pale blue line traced the arch's curve over the courtyard and the far
    city behind it: a matte rim. Within 4 px of an arch opening (an open region of the bridge rows that reaches the
    plate's bottom), a light, cool pixel takes the colour of the stone just outside it (a normalised blur of the warm,
    solid paint 5+ px away); its coverage, the arch's shape and everything else stay. Runs after ink()."""
    for d in [ART] + [ART / f"Panel{n}" for n in (2, 3, 4, 5)]:
        p = d / "L4.png"
        if not p.exists():
            continue
        a = np.asarray(Image.open(p).convert("RGBA")).copy()
        al = a[..., 3].astype(np.float32) / 255
        zone = np.zeros(al.shape, bool); zone[1700:1974] = True
        op = (al < 0.5) & zone
        n, lab, st, _ = cv2.connectedComponentsWithStats(op.astype(np.uint8), 8)
        keep = [i for i in range(1, n) if st[i, 4] >= 800 and st[i, 1] + st[i, 3] >= 1960]
        op = np.isin(lab, keep)
        if not op.any():
            continue
        dist = cv2.distanceTransform((~op).astype(np.uint8), cv2.DIST_L2, 3)
        near = cv2.dilate(op.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool)
        lab_ = cv2.cvtColor(np.ascontiguousarray(a[..., :3]), cv2.COLOR_RGB2LAB).astype(np.float32)
        L, A_, B_ = lab_[..., 0] / 2.55, lab_[..., 1] - 128, lab_[..., 2] - 128
        cool = (B_ < 8) & (L > 42) & (np.abs(A_) < 10)
        rim = near & (dist <= 4) & (al > 0.02) & cool & zone
        good = (al > 0.9) & ~cool & (dist > 4) & zone
        f = a[..., :3].astype(np.float32); w = good.astype(np.float32)
        fill = None
        for sig in (3, 6, 12):
            num = cv2.GaussianBlur(f * w[..., None], (0, 0), sig); den = cv2.GaussianBlur(w, (0, 0), sig)
            cand = num / np.maximum(den[..., None], 1e-6)
            fill = np.where((den > 0.02)[..., None], cand, np.nan) if fill is None else \
                np.where(np.isnan(fill) & (den > 0.002)[..., None], cand, fill)
        ok = rim & ~np.isnan(fill[..., 0])
        if not ok.any():
            continue
        a[..., :3][ok] = np.clip(fill[ok] + 0.5, 0, 255).astype(np.uint8)
        Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
        print(f"opening rims: {p.parent.name}/{p.name}: {int(ok.sum())} px of the painting's sky at the arches' edges "
              f"took the stone's colour", flush=True)


def sky_pad():
    """The sky plane's top pad (the 200 rows above the plate: column-stretched flat stripes, 25 Nov 2026) is never flat
    colour now: the painted sky right below it, mirrored up (any rise of the camera sees sky, not stripes)."""
    p = ART / "L0.png"
    if not p.exists():
        return
    a = np.asarray(Image.open(p).convert("RGBA")).copy()
    pad = 200
    a[:pad] = a[pad:2 * pad][::-1]
    a[:pad, :, 3] = 255
    Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print("sky pad: L0 rows 0-200 mirrored from the painted sky", flush=True)


def sprite_holes():
    """Under the moving sprites (ships, birds, smoke, balcony and market folk, laundry): every plane at or behind the
    sprite's host takes ChatGPT's clean repaint of the painting there (tools/art/sprite_holes.py), so play never uncovers
    the ghost the cut-out left."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import sprite_holes as sh
    files = {k: np.asarray(Image.open(ART / f"{k}.png").convert("RGBA")).copy() for k in sh.ORDER if (ART / f"{k}.png").exists()}
    log = sh.apply(files) + sh.rig_to_ships() + sh.remake_sprites()
    if not log:
        return
    for k, a in files.items():
        p = ART / f"{k}.png"
        Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
    print("sprite holes: " + ", ".join(log), flush=True)


def sky_debris():
    """The far range's torn sky edge (tools/art/sky_debris.py): its free-floating flecks cleared, the pockets in its
    painted clouds (where the sky plane showed through in another tone) closed with the cloud's own paint."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import sky_debris as sd
    # the far city too (25 Nov 2026): haze blobs, cloud flecks and a flag on a pole floating free above its skyline
    for rel, holes in [(r, True) for r in sd.PLANES] + [(r, False) for r in sd.FAR_CITY]:
        p = ART / rel
        if not p.exists():
            continue
        b, c = sd.fix(np.asarray(Image.open(p).convert("RGBA")), holes)
        if any(c.values()):
            Image.fromarray(b).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
            print(f"sky debris: {rel}: {c}", flush=True)
    for rel in sd.NEAR:
        p = ART / rel
        if not p.exists():
            continue
        b, c = sd.near_haze(np.asarray(Image.open(p).convert("RGBA")))
        if any(c.values()):
            Image.fromarray(b).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
            print(f"street sky haze: {rel}: {c}", flush=True)


def near_scraps():
    """Small pale islands left floating off Panels 2-3's near planes (the smoke that LaMa did not quite take, above
    the forge's roof, outside the smoke sprite): they hang in the sky. Gone."""
    for d in (ART / "Panel2", ART / "Panel3", ART / "Panel4", ART / "Panel5"):
        p = d / "L4.png"
        if not p.exists():
            continue
        a = np.asarray(Image.open(p).convert("RGBA")).copy()
        m = (a[..., 3] > 40).astype(np.uint8)
        n, lab, st, _ = cv2.connectedComponentsWithStats(m, 8)
        big = 1 + int(np.argmax(st[1:, 4])) if n > 1 else 0
        labl = cv2.cvtColor(np.ascontiguousarray(a[..., :3]), cv2.COLOR_RGB2LAB).astype(np.float32)
        gone = 0
        for i in range(1, n):
            if i == big or st[i, 4] > 6000:
                continue
            cm = lab == i
            L, A_, B_ = labl[cm, 0].mean() / 2.55, labl[cm, 1].mean() - 128, labl[cm, 2].mean() - 128
            if L > 70 and abs(A_) < 10 and abs(B_) < 18:                 # pale, greyish: smoke, haze
                a[cv2.dilate(cm.astype(np.uint8), np.ones((5, 5), np.uint8)).astype(bool), 3] = 0; gone += 1
        if gone:
            Image.fromarray(a).save(p); (WK / (p.parent.name + "_" + p.name + ".written")).write_text(sha(p))
        print(f"near scraps: {d.name}/L4: {gone} pale floating islands removed", flush=True)


def gaps(a, panel, p):
    """In place: the far paint and LaMa fog in a near plane's alley gaps opened onto the far backdrop
    (far_backdrop.open_gaps), and a gap's repainted near part laid in (ArtDirection/far/alley_p<N>_patch.png, RGBA on
    the plane's canvas) with its normals. True if anything changed."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import far_backdrop as fb
    import hero_frame as hf
    out, opened = fb.open_gaps(a, panel)
    changed = bool((opened > 0.01).any())
    patch = fb.FAR / f"alley_p{panel}_patch.png"
    if patch.exists():
        f = np.asarray(Image.open(patch).convert("RGBA")).astype(np.float32) / 255
        o = out.astype(np.float32) / 255
        clr = fb.FAR / f"alley_p{panel}_clear.png"
        if clr.exists():                                   # the old smear and far paint under the new block go first
            o[..., 3] *= 1 - np.asarray(Image.open(clr).convert("L")).astype(np.float32) / 255
        fa = f[..., 3:4]
        ca = fa + o[..., 3:4] * (1 - fa)
        rgb = (f[..., :3] * fa + o[..., :3] * o[..., 3:4] * (1 - fa)) / np.maximum(ca, 1e-4)
        out = (np.clip(np.dstack([rgb, ca]), 0, 1) * 255 + 0.5).astype(np.uint8)
        np_ = p.with_name(p.stem + "_n.png")
        if np_.exists():
            n = np.asarray(Image.open(np_).convert("RGBA")).copy()
            nn = hf.normal_map(np.ascontiguousarray(out[..., :3]), out[..., 3].astype(np.float32) / 255)
            z = f[..., 3] > 0.01
            n[z] = nn[z]; n[..., 3] = out[..., 3]
            Image.fromarray(n, "RGBA").save(np_, compress_level=6)
        changed = True
        print(f"gaps: {p.parent.name}/{p.name}: alley repainted ({int((f[..., 3] > 0.5).sum())} px)", flush=True)
    if changed:
        a[...] = out
        print(f"gaps: {p.parent.name}/{p.name}: {int((opened > 0.5).sum())} px of far paint / fog opened", flush=True)
    return changed


def flags():
    """Small saturated red-orange marks with open sky around them, high on a far plane: pennants."""
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import far_backdrop as fb
    over_titan = fb.titan_footprint()
    found = []
    for panel, k, p, ox in planes():
        key, mark = original(p)
        a = np.asarray(Image.open(p).convert("RGBA")).copy()
        a, changed0 = painted_only(a, panel, k, ox)
        if k == "L3":                                       # the mid-town block: cleaned only, its cloth is no pennant
            if changed0:
                Image.fromarray(a).save(p); mark.write_text(sha(p))
            continue
        rgb, al = a[..., :3], a[..., 3]
        # Panel 1: the graded original's air counts too (the far backdrop made the opening view's hidden surroundings
        # solid, but its own pennants keep their flutter)
        al_air = np.asarray(Image.open(key).convert("RGBA"))[..., 3] if panel == 1 else al
        hsv = cv2.cvtColor(rgb, cv2.COLOR_RGB2HSV)
        h, s_, v = hsv[..., 0].astype(int), hsv[..., 1], hsv[..., 2]
        red = (((h <= 14) | (h >= 172)) & (s_ > 110) & (v > 90) & (al > 180)).astype(np.uint8)
        n, lab, st, _ = cv2.connectedComponentsWithStats(red, 8)
        lum = cv2.cvtColor(rgb, cv2.COLOR_RGB2LAB)[..., 0]
        changed = changed0
        for i in range(1, n):
            x, y, w, hh, area = st[i]
            # a pennant: wider than tall, thin (much air inside its own box: a swallow-tail, a streamer), small
            if not (40 <= area <= 1200 and w >= 10 and w >= 1.3 * hh and hh <= 40 and area / float(w * hh) <= 0.62):
                continue
            ring = cv2.dilate((lab == i).astype(np.uint8), np.ones((25, 25), np.uint8)).astype(bool) & (lab != i)
            open_air = ((lum > 170) & (hsv[..., 1] < 90)) | (al < 100) | (al_air < 100)
            if ring.sum() == 0 or (open_air & ring).sum() / ring.sum() < 0.7:
                continue
            # (28 Nov 2026, owner: "the stray detached red flag/block fragment") the shipped plane must be open air round
            # it too: where the far backdrop has since made it solid wall, a flown pennant hangs on bare stone with no
            # pole (Panel 1's flag_p1_L2_0, a red block over a cypress at cam ~5): such a flag is painted out, not flown
            now_air = ((lum > 170) & (hsv[..., 1] < 90)) | (al < 100)
            if (now_air & ring).sum() / ring.sum() < 0.5:
                m = cv2.dilate((lab == i).astype(np.uint8), np.ones((5, 5), np.uint8))
                a[..., :3] = cv2.inpaint(np.ascontiguousarray(a[..., :3]), m, 5, cv2.INPAINT_TELEA)
                changed = True
                print(f"flags: panel {panel} {k} pennant at {x},{y} sits on solid paint: painted out, not flown", flush=True)
                continue
            m = cv2.dilate((lab == i).astype(np.uint8), np.ones((3, 3), np.uint8))
            x0, y0, x1, y1 = max(0, x - 6), max(0, y - 6), x + w + 6, y + hh + 6
            if panel == 2 and x1 + ox < 3948 - 4:          # also on Panel 1's canvas (the far strip overlaps there)
                mm = cv2.dilate(m, np.ones((5, 5), np.uint8))
                a[..., :3] = cv2.inpaint(np.ascontiguousarray(a[..., :3]), mm, 5, cv2.INPAINT_TELEA)
                changed = True
                continue
            sa = cv2.GaussianBlur(m.astype(np.float32), (0, 0), 0.7)[y0:y1, x0:x1]
            spr = np.dstack([rgb[y0:y1, x0:x1], (sa * 255).astype(np.uint8)])
            name = f"flag_p{panel}_{k}_{len(found)}"
            Image.fromarray(spr).save(OUT / "flags" / f"{name}.png")
            # paint the pennant out of its plane (a few dozen pixels: Telea from the sky and stone around it); where
            # the plane around it is open air, the painted-out cloth is air too (else a sky-coloured flag shape stays)
            mm = cv2.dilate(m, np.ones((5, 5), np.uint8))
            a[..., :3] = cv2.inpaint(np.ascontiguousarray(a[..., :3]), mm, 5, cv2.INPAINT_TELEA)
            ring_a = al[ring] if ring.any() else np.array([255])
            if np.median(ring_a) < 128:
                a[..., 3] = np.where(mm > 0, np.minimum(a[..., 3], int(np.median(ring_a))), a[..., 3])
            changed = True
            # a pennant on the city's plane over Orom-Bael would fly free over his body (they were painted against the
            # sky with no pole): painted out above, it is not flown (26 Nov 2026)
            if k == "L2" and over_titan is not None:
                cy, cx = (y0 + y1) // 2, (x0 + x1) // 2 + int(ox)
                if 0 <= cy < over_titan.shape[0] and 0 <= cx < over_titan.shape[1] and over_titan[cy, cx]:
                    print(f"flags: {name} over Orom-Bael: painted out, not flown", flush=True)
                    continue
            found.append({"file": f"flags/{name}.png", "panel": panel, "plane": k, "rect_px": [int(x0), int(y0), int(x1), int(y1)], "origin_x": int(ox)})
        if changed:
            Image.fromarray(a).save(p); mark.write_text(sha(p))
    return found


def walkers():
    """Tiny far figures: the painted townsfolk, small and hazed toward the far air."""
    srcs = [ROOT / "ArtDirection/panel2/S_porter.png", ROOT / "ArtDirection/panel2/S_baker.png", ART / "S_woman.png"]
    out = []
    for k, (src, hpx) in enumerate(zip(srcs, (16, 15, 15))):
        if not src.exists():
            continue
        a = np.asarray(Image.open(src).convert("RGBA")).astype(np.float32) / 255
        rgb, al = a[..., :3] * a[..., 3:], a[..., 3]
        # premultiplied downscale (no dark fringes), then un-premultiply
        s = hpx / a.shape[0]
        w = max(4, int(round(a.shape[1] * s)))
        pr = cv2.resize(np.dstack([rgb, al]), (w, hpx), interpolation=cv2.INTER_AREA)
        col = pr[..., :3] / np.maximum(pr[..., 3:], 1e-4)
        haze = np.array([0.80, 0.80, 0.82])
        col = col * 0.5 + haze * 0.5                                 # the far plane's air
        img = np.dstack([np.clip(col, 0, 1), pr[..., 3]])
        # 2 px of clear air over the head and at both sides (27 Nov 2026, the border audit: the downscale shrank the cut-
        # out's air to a fraction of a pixel, so the figure met its rect); none under the feet: they stand on the deck
        img = np.pad(img, ((2, 0), (2, 2), (0, 0)))
        p = OUT / "far" / f"walker_{k}.png"
        Image.fromarray((img * 255 + 0.5).astype(np.uint8)).save(p); out.append(p.name)
    return out


def main():
    import sys as _sys; _sys.path.insert(0, str(Path(__file__).resolve().parent)); import pad4; pad4.undo()   # planes at their painted size
    for d in ("fx", "flags", "far"):
        (OUT / d).mkdir(parents=True, exist_ok=True)
    for f in (OUT / "flags").glob("*.png"):
        f.unlink()
    Image.fromarray(tileable_noise()).save(OUT / "fx/cloud_noise.png")
    Image.fromarray(bokeh()).save(OUT / "fx/bokeh.png")
    meta = {"petals": petals(), "flags": flags(), "walkers": walkers()}
    far_sky()
    bridge_fill()
    join_fix()
    canopy_to_near()
    pier_top()
    near_scraps()
    junction()
    awning_span()
    arch_openings()
    patches()
    sky_end()
    sprite_holes()
    patches(only=("l0_sky_twin", "l0_sky_seam", "l2_arches", "l2_tower", "l3_chimney",   # over what sprite_holes laid
                  "p3_wellwall", "p3_east", "l3_terrace", "l2_cone", "l3_under_c"))      # (25 Nov: never under old paint)
    sky_end()                                                                 # the sky's right end over the twin again
    sky_pad()
    sky_debris()                                                              # last: nothing after it lays paint in the sky
    titan_clear()                                                             # the city's plane in front of Orom-Bael
    pinholes()
    ink()
    opening_rims()                                                            # after ink: the arches' edges
    far_east()                                                                # the far panorama past the aqueduct's end
    arch_islands()                                                            # Old Kiln Square's lower arches
    (OUT / "living.json").write_text(json.dumps(meta, indent=1))
    print("petals", len(meta["petals"]), "flags", len(meta["flags"]), "walkers", len(meta["walkers"]))
    pad4.apply()                                                     # GPU-compressible sizes
    import far_clean; far_clean.clean()                              # loose debris in the range's haze (shipped planes)
    import vista_scraps; vista_scraps.apply()                        # ghost outlines the High Parapet's view shows (L2)
    import wall_foot; wall_foot.fill()                               # Panel 3's well wall carried down to the ground
    import sky_east; sky_east.apply()                                # the sky behind the old fig canopy (ChatGPT repaint)
    import rug_home; rug_home.apply()                                # the terrace's red rug on the terrace's plane (29 Nov)
    import seam_seal; seam_seal.main()                               # last: panel joins that nothing can show through
    import arch_view; arch_view.apply()                              # the valley behind the far arcade (2 Dec 2026)
    import bridge_face; bridge_face.apply()                          # the walkway's face, one arcade end to end (2 Dec 2026)


if __name__ == "__main__":
    main()
