"""The land behind the far aqueduct, seen through its upper arcade (2 Dec 2026; owner: "a mixture of an actual 2d and 3d
blend so that it realistically looks like 2.5D ... the bridge especially should look all over the same", and a circle
round the far aqueduct at the King's end).

What was wrong (measured on the planes as they ship, ArtDirection/far/archview/):
  * the upper arcade's twelve openings, from the King's west arch to the east tower, were paint on the aqueduct's own
    plane (L2, factor 0.76): a valley that slid WITH the stone, so walking showed a picture hung inside each arch;
  * at the King's end the crowns of five arches had been cleared to the far plane (L1, 0.88), so the top of an arch
    was sky at one depth and the rest a picture at another: no two arches read the same.

The fix: ONE valley behind all of them, at the far hills' own depth.
  view   the original east valley (strip_east, x 5392-6760, the same painting the arches were cut from) carried west
         by two ChatGPT outpaints (GPT-6.2, thinking High: chatgpt/in_v1 -> out_v1, in_v2 -> out_v2), registered by SIFT,
         tone-matched on each overlap and joined on min-error seams (valley_pano.png); enlarged 3.8 % so it covers every
         camera the street allows at 21:9 as well as 16:9.
  mask   the openings' true shape (openings.json: springing line, rise, span; deck_path.json: the sill under each), the
         impost blocks kept as stone, laid on L2 so a window never slides against its own stone.
  cut    those openings cleared out of panels 1 and 2 of L2 (alpha = min(alpha, 1 - opening), 0.7 px soft) so the view,
         drawn just behind the plane by Ochrebound/ArchView, shows through. The King's two arches stay painted: his
         robe fills them pier to pier (giants.py FULL_ARCH) and his clips were cut against that paint.

    ~/.venvs/ochrebound/bin/python -I tools/art/arch_view.py [--dry] [--debug DIR]
Writes Art/HeroFrame/far_archview_view.png, far_archview_mask.png, far_archview.json and the two L2 panels in place
(pad4.json "done" hashes and the living marks follow, as aqueduct_mend does). Idempotent: a second run clears 0 px.
living_extras.main runs it after seam_seal (apply()).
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
SRC = ROOT / "ArtDirection/far/archview"
MARKS = ROOT / "ArtDirection/work/living"

F_PLANE, F_VIEW = 0.76, 0.88          # the aqueduct's plane (L2) and the far hills' (L1): the view lies at the hills' depth
KING = ()                              # all upper & lower arches cut clean so isolated chroma-matted King & Queen stand behind L2!
CAP = 7                                # impost block width (px) kept as stone at each springing
# the view at the reference camera, canvas px: panorama columns [P0, P1] land on [VX0, VX1); row RA on row YA
P0, P1 = 8, 3239
VX0, VX1, VY0, VY1 = 1252, 4648, 468, 1620          # rows: upper + lower tiers + High Parapet crane rise (4 m -> +112 px)
YA, RA = 850, 600
# the window mask's own rect, canvas px (multiples of 4 for block compression; covers both upper and lower arcades)
MX0, MX1, MY0, MY1 = 2620, 5240, 552, 1456


def sha(p: Path) -> str:
    return hashlib.sha256(p.read_bytes()).hexdigest()


def pad_scale() -> float:
    return json.loads((ART / "pad4.json").read_text()).get("scale", 1.0)


def lower_openings(region=(MX0, MX1, MY0, MY1)) -> np.ndarray:
    """1 inside the far aqueduct's 9 lower-tier openings (Depth Anything V2 separation, keeping foreground villas,
    domes, cypresses and limestone piers intact on L2)."""
    gx0, gx1, y0, y1 = region
    m = np.zeros((y1 - y0, gx1 - gx0), np.float32)
    lp = SRC / "low/lower_openings_mask.png"
    jp = SRC / "low/lower_openings.json"
    if not lp.exists() or not jp.exists():
        return m
    meta = json.loads(jp.read_text())
    sub = (np.asarray(Image.open(lp).convert("L")) > 127).astype(np.float32)
    lx0, ly0 = meta["gx0"], meta["gy0"]
    lh, lw = sub.shape
    ix0, ix1 = max(gx0, lx0), min(gx1, lx0 + lw)
    iy0, iy1 = max(y0, ly0), min(y1, ly0 + lh)
    if ix0 < ix1 and iy0 < iy1:
        m[iy0 - y0:iy1 - y0, ix0 - gx0:ix1 - gx0] = sub[iy0 - ly0:iy1 - ly0, ix0 - lx0:ix1 - lx0]
    return m


def openings(region=(MX0, MX1, MY0, MY1), only=None, include_lower: bool = True) -> np.ndarray:
    """1 inside the upper (and optionally lower) arcade's openings over region (canvas px), impost blocks kept as stone."""
    gx0, gx1, y0, y1 = region
    info = json.loads((SRC / "openings.json").read_text())
    dp = json.loads((SRC / "deck_path.json").read_text())
    dx0, yb_all = dp["x0"], np.asarray(dp["yb"], np.float64)
    m = np.zeros((y1 - y0, gx1 - gx0), np.float32)
    for i, o in enumerate(info):
        if only is not None and i not in only:
            continue
        xl, xr = o["xl"], o["xr"]
        cx, r = (xl + xr) / 2, (xr - xl + 1) / 2
        for x in range(xl, xr + 1):
            if not gx0 <= x < gx1:
                continue
            dx = (x - cx) / r
            yc = o["ys"] - o["k"] * r * np.sqrt(max(0.0, 1 - dx * dx))
            yb = yb_all[x - dx0]
            a, b = int(np.ceil(yc)) - y0, int(yb) - y0
            m[max(0, a):max(0, min(y1 - y0, b)), x - gx0] = 1
        for side in (xl, xr):
            x0 = side if side == xl else side - CAP
            m[max(0, o["ys"] - 4 - y0):max(0, o["ys"] + 20 - y0), max(0, x0 - gx0):max(0, x0 + CAP + 1 - gx0)] = 0
    if include_lower:
        m = np.maximum(m, lower_openings(region))
    return m


def view() -> np.ndarray:
    """The valley panorama (full 2-tier height) resampled to canvas px at the reference camera (RGB, 0..1)."""
    vp = SRC / "valley_pano_full.png"
    if not vp.exists():
        vp = SRC / "valley_pano.png"
    pano = np.asarray(Image.open(vp).convert("RGB")).astype(np.float32) / 255
    s = (VX1 - VX0) / (P1 - P0)
    gx, gy = np.meshgrid(np.arange(VX0, VX1, dtype=np.float32), np.arange(VY0, VY1, dtype=np.float32))
    px, py = P0 + (gx - VX0) / s, RA + (gy - YA) / s
    return cv2.remap(pano, px, py, cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REPLICATE).clip(0, 1)


def coverage(hws=(6.77, 8.88), cams=(6.0, 56.5), ref=7.614, ppm=233.0, pad=200.0):
    """The view's canvas-x range that any visible opening pixel samples, over every camera x and aspect."""
    gx = np.arange(MX0, MX1, 2.0)
    xl = (gx - pad) / ppm
    dF, lo, hi = F_VIEW - F_PLANE, 1e9, -1e9
    for hw in hws:
        a = np.maximum((xl - F_PLANE * ref - hw) / (1 - F_PLANE), cams[0])
        b = np.minimum((xl - F_PLANE * ref + hw) / (1 - F_PLANE), cams[1])
        ok = a <= b
        for cam in (a[ok], b[ok]):
            g = (xl[ok] - dF * (cam - ref)) * ppm + pad
            lo, hi = min(lo, g.min()), max(hi, g.max())
    return lo, hi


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


def cut(dry: bool, log: list, debug: Path | None):
    """Clear the openings (all but the King's) out of every L2 panel that paints over them."""
    keep = [i for i in range(len(json.loads((SRC / "openings.json").read_text()))) if i not in KING]
    m = cv2.GaussianBlur(openings(only=keep), (0, 0), 0.7)
    ps = pad_scale()
    hf = json.loads((ART / "hero_frame.json").read_text())
    panels = [(1, "L2.png", 0)]
    for pn in (2, 3, 4):
        pj = ART / f"Panel{pn}/panel{pn}.json"
        if pj.exists():
            panels.append((pn, f"Panel{pn}/L2.png", json.loads(pj.read_text())["origin_px"][0]))
    for pn, rel, ox in panels:
        a = np.asarray(Image.open(ART / rel).convert("RGBA")).astype(np.float32) / 255
        H, W = a.shape[:2]
        tx0, tx1 = max(0, int((MX0 - ox) * ps) - 2), min(W, int((MX1 - ox) * ps) + 3)
        ty0, ty1 = max(0, int((MY0 + 2) * ps) - 2), min(H, int((MY1 + 2) * ps) + 3)
        if tx0 >= tx1 or ty0 >= ty1:
            continue
        tx, ty = np.meshgrid(np.arange(tx0, tx1, dtype=np.float32), np.arange(ty0, ty1, dtype=np.float32))
        mx, my = tx / ps + ox - MX0, ty / ps - 2 - MY0
        mm = cv2.remap(m, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=0)
        al = a[ty0:ty1, tx0:tx1, 3]
        new = np.minimum(al, np.floor((1 - mm) * 255 + 1e-3) / 255)   # on the 8-bit grid: a second run clears nothing
        cleared = float((al - new).clip(0).sum())
        print(f"L2 panel {pn}: {cleared:.0f} px of paint cleared from the openings")
        if debug:
            v = a[ty0:ty1, tx0:tx1, :3] * new[..., None] + np.float32([1, 0, 1]) * (1 - new[..., None])
            Image.fromarray((v * 255).astype(np.uint8)).save(debug / f"cut_panel{pn}.png")
        if cleared < 1 or dry:
            continue
        a[ty0:ty1, tx0:tx1, 3] = new
        save(rel, a, log)


def apply() -> int:
    """For living_extras.main: the view, the mask and the cut, no arguments."""
    lo, hi = coverage()
    if lo < VX0 or hi > VX1:
        raise SystemExit(f"the view [{VX0}, {VX1}) does not cover what the openings can show [{lo:.0f}, {hi:.0f}]")
    import sys
    argv, sys.argv = sys.argv, [sys.argv[0]]
    try:
        main()
    finally:
        sys.argv = argv
    return 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry", action="store_true")
    ap.add_argument("--debug", type=Path)
    args = ap.parse_args()
    if args.debug:
        args.debug.mkdir(parents=True, exist_ok=True)
    lo, hi = coverage()
    if lo < VX0 or hi > VX1:
        raise SystemExit(f"the view [{VX0}, {VX1}) does not cover what the openings can show [{lo:.0f}, {hi:.0f}]")
    print(f"coverage: openings sample view x {lo:.0f}..{hi:.0f} of [{VX0}, {VX1})")
    log: list = []
    v = view()
    mask = cv2.dilate(openings(), np.ones((5, 5), np.uint8))        # every opening (the King's too), 2 px under the stone
    meta = {
        "about": "tools/art/arch_view.py: the valley behind the far aqueduct's upper and lower arcades, at the far hills' depth",
        "plane": "L2", "factor_plane": F_PLANE, "factor_view": F_VIEW,
        "mask_px": [MX0, MY0, MX1 - MX0, MY1 - MY0], "view_px": [VX0, VY0, VX1 - VX0, VY1 - VY0],
        "view_fade": round(1 - (1 - F_VIEW) ** 0.5, 3), "kept_painted": list(KING),
    }
    if not args.dry:
        Image.fromarray((v * 255 + 0.5).astype(np.uint8), "RGB").save(ART / "far_archview_view.png", compress_level=6)
        rgba = np.ones(mask.shape + (4,), np.float32); rgba[..., 3] = mask
        Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(ART / "far_archview_mask.png", compress_level=6)
        (ART / "far_archview.json").write_text(json.dumps(meta, indent=1))
    cut(args.dry, log, args.debug)
    if not args.dry:
        (SRC / "arch_view_log.json").write_text(json.dumps(log, indent=1))
    print(json.dumps(meta), len(log), "plane file(s) written")


if __name__ == "__main__":
    main()
