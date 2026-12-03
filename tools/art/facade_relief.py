"""The painted recesses' depth (owner, 2 Dec 2026: "giving 2D platformer games a 3D REALISTIC feeling"): a door set back
in its stone reveal, the bakery's firebox inside its brick arch, an arch onto an alley in the mid-town. A plate is flat
paint; each of these openings is given ONE rigid back plane at its own depth, so as the camera passes, what is inside
slides behind its frame as a whole (a multiplane cel, never a rubber sheet) and the frame's inner face turns into view.
The shader is Shaders/FacadeRelief.hlsl, driven by Runtime/Game/World/FacadeDepth.cs.

Every opening is art-directed in ArtDirection/relief/pockets.json: a crop of the painting, SAM 2.1 prompts (box,
positive and negative points, in crop pixels) for the OPENING (inside the frame, the painted reveal included) and,
where the painting shows a reveal, for the LEAF (the door itself), and the back plane's depth in metres. Per pixel:

    R  depth behind the wall, metres / RMAX (255 = RMAX): the leaf at the pocket's depth; the painted reveal between
       the opening's edge and the leaf a ramp from 0 to that depth (the slanted inner face the painter already drew)
    G  the pixel's place in its opening, 0 at the floor (threshold, sill, hearth) .. 1 at the head, per column
    B  thin foreground over the opening (ivy, a bush): inside the opening's outline but not part of it
    A  the opening's back-plane depth / RMAX inside its outline (where a march may start, and how deep it goes)

The street plates (plane L4, scroll 1) are worked in world metres, so a pocket that two overlapping panels both paint
is written into both from ONE field (their overlap agrees by construction; Tests/EditMode/FacadeReliefDataTests
checks it). The mid-town (L3) is worked in its own plate's metres. Each plate gets a crop around its pockets only:

    Resources/Atmosphere/relief_<plate>.png   RGBA, linear, uncompressed (FacadeReliefImport sets the importer)
    Resources/Atmosphere/facade_relief.json   which plate, which crop rect (plate uv), the pockets and RMAX

    ~/.venvs/ochrebound/bin/python -I tools/art/facade_relief.py          build everything + review sheets
    ~/.venvs/ochrebound/bin/python -I tools/art/facade_relief.py --check  verify the shipped files match a rebuild
"""
from __future__ import annotations

import argparse
import hashlib
import json
import sys
from pathlib import Path

import cv2
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools/art"))
from plate_layers import Sam  # noqa: E402  (SAM 2.1 tiny, ONNX on the CPU)

ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Atmosphere"
SPEC = ROOT / "ArtDirection/relief/pockets.json"
REVIEW = ROOT / "ArtDirection/relief/review"

# the four street plates in sorting order (lowest first), their world x at the left edge; every plate is 219.3 px/m
STREET = [("L4", "L4.png", -0.8584), ("L4_p2", "Panel2/L4.png", 14.1116), ("L4_p3", "Panel3/L4.png", 28.4635),
          ("L4_p4", "Panel4/L4.png", 40.9528)]
MIDTOWN = ("L3", "L3.png")
# each plate's renderer in the street scene (HeroFrameBuilder names them so), under its parallax plane
RENDERER = {"L4": ("L4", "Plane L4"), "L4_p2": ("L4 (panel 2)", "Plane L4"), "L4_p3": ("L4 (panel 3)", "Plane L4"),
            "L4_p4": ("L4 (panel 4)", "Plane L4"), "L3": ("L3", "Plane L3")}
TOP = 8.4807                       # world y of every street plate's top edge
PPM = 4096 / (17.8197 + 0.8584)    # plate pixels per metre (all plates share it)
MARGIN_PX = 6                      # crop margin around a plate's pockets (bilinear taps never read past the crop)


def load_rgba(rel):
    im = cv2.imread(str(ART / rel), cv2.IMREAD_UNCHANGED)
    if im is None or im.ndim != 3 or im.shape[2] != 4:
        raise SystemExit(f"plate {rel} is not an RGBA image")
    return im


def street_crop(imgs, x0, y0, x1, y1):
    """The street as the player sees it inside a world rect: the plates composited in sorting order."""
    w, h = int(round((x1 - x0) * PPM)), int(round((y1 - y0) * PPM))
    rgb = np.zeros((h, w, 3), np.float32)
    for key, rel, px0 in STREET:
        im = imgs[key]
        c0, r0 = int(round((x0 - px0) * PPM)), int(round((TOP - y1) * PPM))
        a0, b0 = max(0, c0), max(0, r0)
        a1, b1 = min(im.shape[1], c0 + w), min(im.shape[0], r0 + h)
        if a1 <= a0 or b1 <= b0:
            continue
        sub = np.zeros((h, w, 4), np.float32)
        sub[b0 - r0:b1 - r0, a0 - c0:a1 - c0] = im[b0:b1, a0:a1]
        a = sub[..., 3:4] / 255.0
        rgb = sub[..., :3] * a + rgb * (1 - a)
    return rgb.astype(np.uint8)


def plate_crop(im, x0, y0, x1, y1):
    """A rect of one plate in its own metres (x from the left edge, y up from the bottom edge), over a neutral sky."""
    H = im.shape[0]
    c0, c1 = int(round(x0 * PPM)), int(round(x1 * PPM))
    r0, r1 = int(round(H - y1 * PPM)), int(round(H - y0 * PPM))
    sub = im[r0:r1, c0:c1].astype(np.float32)
    a = sub[..., 3:4] / 255.0
    return (sub[..., :3] * a + np.array([200, 185, 160], np.float32) * (1 - a)).astype(np.uint8)


def segment(sam, p, fill=True):
    pos, neg = p.get("pos", []), p.get("neg", [])
    m = sam.mask(box=p.get("box"), points=pos + neg, labels=[1] * len(pos) + [0] * len(neg))
    # the opening is one piece: its largest component, small holes closed (a stray hole would read as a pinhole wall)
    n, lab, st, _ = cv2.connectedComponentsWithStats(m, 8)
    if n <= 1:
        raise SystemExit(f"SAM found nothing for prompt {p}")
    keep = 1 + int(np.argmax(st[1:, cv2.CC_STAT_AREA]))
    m = (lab == keep).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (5, 5)))
    if not fill:
        return m
    # anything the opening encloses is behind its frame (a doorway inside an arch, a dark patch of the back wall):
    # left out, it would stand still while the opening around it slides
    inv = (1 - m).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(inv, 4)
    for i in range(1, n):
        x, y, w, h, a = st[i]
        if x > 0 and y > 0 and x + w < m.shape[1] and y + h < m.shape[0]:
            m[lab == i] = 1
    return m


def srgb_to_linear(c):
    c = np.asarray(c, np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def frame_stone(rgb, hull):
    """The frame's own stone: the median colour of a ring 1.5-6 cm outside the opening's outline, foliage left out
    (linear RGB). A made face mixes toward it, so a leaf or a hinge painted on the frame front never streaks along it."""
    k = lambda m: cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (2 * int(m * PPM) + 1,) * 2)
    ring = cv2.dilate(hull.astype(np.uint8), k(0.06)).astype(bool) & ~cv2.dilate(hull.astype(np.uint8), k(0.015)).astype(bool)
    lin = srgb_to_linear(rgb[..., ::-1] / 255.0)                     # BGR crop -> linear RGB
    leaf = lin[..., 1] - 0.5 * (lin[..., 0] + lin[..., 2])
    use = ring & (leaf < 0.05)
    if use.sum() < 50:
        use = ring
    return [round(float(np.median(lin[..., i][use])), 4) for i in range(3)]


FOLIAGE = 0.10                     # leafiness (linear green over the mean of red and blue) of painted ivy and leaves
REVEAL_MIN = 0.07                  # metres: a gap between leaf and edge narrower than this is the leaf's casing, not a reveal


def foliage(rgb):
    """Painted leaves in a BGR crop: never part of a back plane (they hang in front of an opening)."""
    lin = srgb_to_linear(rgb[..., ::-1] / 255.0)
    m = (lin[..., 1] - 0.5 * (lin[..., 0] + lin[..., 2])) > FOLIAGE
    return cv2.morphologyEx(m.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)


def fields(spec_p, opening, leaf, thin_m, leaves):
    """R (metres), G (0 floor .. 1 head), B (thin foreground), A (outline) for one pocket, in crop pixels."""
    depth = float(spec_p["depth"])
    # painted leaves are carved out only where the spec asks: a leaf inside an opening has no paint behind it, so a
    # hole there would show the back's last colour drawn out behind it (a smear); kept, it moves a few pixels with it
    if not spec_p.get("carve_foliage"):
        leaves = np.zeros_like(leaves)
    o = opening.astype(bool) & ~leaves
    opening = o.astype(np.uint8)
    if leaf is None:
        R = np.where(o, depth, 0.0).astype(np.float32)
    else:
        # a leaf (a door, the view through an arch) is one convex piece: SAM's ragged inner edges would be little
        # ramps inside it, i.e. the back plane warping; its hull, clipped to the opening, keeps it rigid
        lc, _ = cv2.findContours(leaf, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
        lh = np.zeros_like(leaf)
        cv2.fillPoly(lh, [cv2.convexHull(np.vstack(lc))], 1)
        l = lh.astype(bool) & o
        dO = cv2.distanceTransform(o.astype(np.uint8), cv2.DIST_L2, 5)           # into the opening from its edge
        dL = cv2.distanceTransform((~l).astype(np.uint8), cv2.DIST_L2, 5)        # out from the leaf
        ramp = dO / np.maximum(dO + dL, 1e-3)
        # only a real painted reveal ramps: where the gap between the leaf and the opening's edge is narrower than a
        # hand (a door's casing), it is the leaf's own plane. A steep narrow ramp stretches whatever is painted on it
        narrow = (dO + dL) < REVEAL_MIN * PPM
        R = np.where(l | (o & narrow), depth, np.where(o, depth * ramp, 0.0)).astype(np.float32)
    # the outline: the opening's convex hull (what its frame encloses). Thin foreground is only what the spec names
    # (ivy, a bush: a SAM prompt of its own), inside that outline and not part of the opening: a ray that meets it
    # passes behind it in the real street, so the shader draws the leaf's shade on the back, not a stone face
    cnt, _ = cv2.findContours(opening, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
    hull = np.zeros_like(opening)
    cv2.fillPoly(hull, [cv2.convexHull(np.vstack(cnt))], 1)
    # what rests inside a convex opening (the loaves on the oven's hearth) is in front of its back too, when the spec
    # says so; painted leaves inside the outline always are
    thin = np.zeros_like(o) if thin_m is None else thin_m.astype(bool)
    if spec_p.get("thin_from_outline"):
        thin = thin | hull.astype(bool)
    thin = (thin | leaves) & hull.astype(bool) & ~o
    # G per column: 0 at the opening's lowest pixel in that column, 1 at its highest
    h, w = o.shape
    rows = np.arange(h, dtype=np.float32)[:, None]
    any_c = o.any(0)
    top = np.where(any_c, np.argmax(o, 0), 0).astype(np.float32)
    bot = np.where(any_c, h - 1 - np.argmax(o[::-1], 0), 0).astype(np.float32)
    # smooth the head/floor lines along x (a ragged painted edge must not ripple the place)
    k = max(3, int(0.06 * PPM) | 1)
    top_s = cv2.GaussianBlur(np.where(any_c, top, np.nan_to_num(np.nanmean(np.where(any_c, top, np.nan)))).reshape(1, -1), (k, 1), 0).ravel()
    bot_s = cv2.GaussianBlur(np.where(any_c, bot, np.nan_to_num(np.nanmean(np.where(any_c, bot, np.nan)))).reshape(1, -1), (k, 1), 0).ravel()
    G = np.clip((bot_s[None, :] - rows) / np.maximum(bot_s - top_s, 1.0)[None, :], 0, 1)
    G = np.where(hull.astype(bool) | thin, G, 0).astype(np.float32)
    return R, G, thin.astype(np.float32), hull.astype(np.float32) * depth


def build(check=False):
    spec = json.loads(SPEC.read_text())
    RMAX = float(spec["rmax"])
    imgs = {k: load_rgba(rel) for k, rel, _ in STREET}
    imgs[MIDTOWN[0]] = load_rgba(MIDTOWN[1])
    REVIEW.mkdir(parents=True, exist_ok=True)
    # per plate: a full-size RGBA canvas (sparse), filled pocket by pocket
    canv = {k: np.zeros((im.shape[0], im.shape[1], 4), np.float32) for k, im in imgs.items()}
    pockets, sheets = [], []
    for p in spec["pockets"]:
        x0, y0, x1, y1 = p["crop"]
        if p["plane"] == "L4":
            rgb = street_crop(imgs, x0, y0, x1, y1)
        else:
            rgb = plate_crop(imgs[MIDTOWN[0]], x0, y0, x1, y1)
        sam = Sam(cv2.cvtColor(rgb, cv2.COLOR_BGR2RGB))
        leaves = foliage(rgb)
        opening = segment(sam, p["opening"], fill=p.get("fill", True))
        leaf = segment(sam, p["leaf"], fill=p.get("fill", True)) if "leaf" in p else None
        thin_m = segment(sam, p["thin"], fill=False) if "thin" in p else None
        R, G, B, A = fields(p, opening, leaf, thin_m, leaves)
        if p.get("carve_foliage"):
            opening = (opening.astype(bool) & ~leaves).astype(np.uint8)
        stone = frame_stone(rgb, A > 0)
        h, w = R.shape
        # write into every plate that paints this rect (street) or into the mid-town plate
        targets = [(k, px0) for k, _, px0 in STREET] if p["plane"] == "L4" else [(MIDTOWN[0], None)]
        wrote = []
        for key, px0 in targets:
            im = imgs[key]; H, W = im.shape[:2]
            if px0 is None:
                c0, r0 = int(round(x0 * PPM)), int(round(H - y1 * PPM))
            else:
                c0, r0 = int(round((x0 - px0) * PPM)), int(round((TOP - y1) * PPM))
            a0, b0, a1, b1 = max(0, c0), max(0, r0), min(W, c0 + w), min(H, r0 + h)
            if a1 <= a0 or b1 <= b0:
                continue
            sub = (slice(b0 - r0, b1 - r0), slice(a0 - c0, a1 - c0))
            painted = im[b0:b1, a0:a1, 3] > 8
            cover = A[sub] > 0
            if not (painted & cover).any():
                continue
            c = canv[key][b0:b1, a0:a1]
            on = cover | (R[sub] > 0) | (B[sub] > 0)
            c[..., 0] = np.where(on, np.maximum(c[..., 0], R[sub] / RMAX), c[..., 0])
            c[..., 1] = np.where(on, G[sub], c[..., 1])
            c[..., 2] = np.where(on, np.maximum(c[..., 2], B[sub]), c[..., 2])
            c[..., 3] = np.where(on, np.maximum(c[..., 3], A[sub] / RMAX), c[..., 3])
            wrote.append(key)
        if not wrote:
            raise SystemExit(f"pocket {p['name']} is painted on no plate")
        cy = np.nonzero(opening)[0].mean(); cx = np.nonzero(opening)[1].mean()
        centre = [round(x0 + cx / PPM, 3), round(y1 - cy / PPM, 3)]
        pockets.append(dict(name=p["name"], plane=p["plane"], centre=centre, depth=float(p["depth"]), plates=wrote, stone=stone,
                            area_m2=round(float(opening.sum()) / PPM / PPM, 3)))
        # review: the painting, the opening (magenta), the leaf (cyan line), thin foreground (yellow), depth (inferno)
        ov = rgb.copy().astype(np.float32)
        ov[opening > 0] = ov[opening > 0] * 0.5 + np.array([200, 40, 160]) * 0.5
        ov[B > 0] = ov[B > 0] * 0.4 + np.array([0, 230, 255]) * 0.6
        if leaf is not None:
            cnt, _ = cv2.findContours(leaf, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)
            cv2.drawContours(ov, cnt, -1, (255, 255, 0), 1)
        heat = cv2.applyColorMap(np.clip(R / max(R.max(), 1e-3) * 255, 0, 255).astype(np.uint8), cv2.COLORMAP_INFERNO)
        g8 = cv2.applyColorMap((G * 255).astype(np.uint8), cv2.COLORMAP_VIRIDIS)
        t = np.hstack([rgb, ov.astype(np.uint8), np.where((R > 0)[..., None], heat, rgb // 3), np.where((A > 0)[..., None], g8, rgb // 3)])
        sc = 300 / t.shape[0]
        sheets.append(cv2.resize(t, (int(t.shape[1] * sc), 300)))
        print(f"{p['name']:6s} {p['plane']} depth {p['depth']} m, opening {opening.sum() / PPM / PPM:.2f} m2"
              + (f", leaf {leaf.sum() / PPM / PPM:.2f} m2" if leaf is not None else "") + f", thin {int(B.sum())} px -> {wrote}")
    # crops: per plate, the bounding box of everything written, plus a margin
    plates, files = [], {}
    for key, c in canv.items():
        nz = np.nonzero(c[..., 3] > 0)
        if len(nz[0]) == 0:
            continue
        H, W = c.shape[:2]
        r0, r1 = max(0, nz[0].min() - MARGIN_PX), min(H, nz[0].max() + 1 + MARGIN_PX)
        c0, c1 = max(0, nz[1].min() - MARGIN_PX), min(W, nz[1].max() + 1 + MARGIN_PX)
        # sides in multiples of 4 (block-friendly; the margin only grows)
        c1 = min(W, c0 + ((c1 - c0 + 3) // 4) * 4); r1 = min(H, r0 + ((r1 - r0 + 3) // 4) * 4)
        crop = np.clip(np.round(c[r0:r1, c0:c1] * 255), 0, 255).astype(np.uint8)
        name = f"relief_{key}"
        files[name] = crop
        rel = next(r for k, r, _ in STREET if k == key) if key != MIDTOWN[0] else MIDTOWN[1]
        # uv: x right, y UP (Unity's texture origin is the bottom-left)
        stones = [k["stone"] for k in pockets if key in k["plates"]]
        stone = [round(float(np.mean([st[i] for st in stones])), 4) for i in range(3)]
        plates.append(dict(texture=f"Assets/Ochrebound/Art/HeroFrame/{rel}", file=name, renderer=RENDERER[key][0], plane=RENDERER[key][1], stone=stone,
                           rect=[round(c0 / W, 6), round((H - r1) / H, 6), round(c1 / W, 6), round((H - r0) / H, 6)],
                           px=[int(c0), int(r0), int(c1 - c0), int(r1 - r0)]))
    meta = dict(about="Facade relief (tools/art/facade_relief.py): per plate, the crop of its pockets' RGBA fields "
                      "(R depth / rmax, G floor..head, B thin foreground, A back-plane depth / rmax in the outline); stone = its frames' median colour, linear RGB; rect = plate uv (x0, y0, x1, y1), y up",
                rmax=RMAX, plates=plates, pockets=pockets,
                source=hashlib.sha1(SPEC.read_bytes()).hexdigest()[:12])
    if check:
        ok = True
        for name, crop in files.items():
            have = cv2.imread(str(OUT / f"{name}.png"), cv2.IMREAD_UNCHANGED)
            have = None if have is None else cv2.cvtColor(have, cv2.COLOR_BGRA2RGBA)
            same = have is not None and have.shape == crop.shape and int(np.abs(have.astype(int) - crop.astype(int)).max()) <= 1
            print(name, "matches" if same else "DIFFERS"); ok &= same
        old = json.loads((OUT / "facade_relief.json").read_text())
        same = old.get("plates") == meta["plates"]
        print("facade_relief.json", "matches" if same else "DIFFERS"); ok &= same
        return ok
    OUT.mkdir(parents=True, exist_ok=True)
    for f in OUT.glob("relief_*.png"):
        if f.stem not in files:
            f.unlink()
            meta_f = f.with_suffix(".png.meta")
            if meta_f.exists():
                meta_f.unlink()
    for name, crop in files.items():
        cv2.imwrite(str(OUT / f"{name}.png"), cv2.cvtColor(crop, cv2.COLOR_RGBA2BGRA))
        print(f"{name}.png {crop.shape[1]}x{crop.shape[0]}")
    (OUT / "facade_relief.json").write_text(json.dumps(meta, indent=1) + "\n")
    wmax = max(s.shape[1] for s in sheets)
    cv2.imwrite(str(REVIEW / "pockets.jpg"), np.vstack([np.pad(s, ((0, 4), (0, wmax - s.shape[1]), (0, 0))) for s in sheets]),
                [cv2.IMWRITE_JPEG_QUALITY, 88])
    return True


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--check", action="store_true")
    a = ap.parse_args()
    sys.exit(0 if build(a.check) else 1)
