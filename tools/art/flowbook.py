"""Optical-flow books for the street's workers (owner, 24 Nov 2026: "optical-flow motion-vector blending for ALL the
workers too"). The v2 worker books (tools/art/flipbook.py) are 24 fps frames, each tightly cropped to the pixels that
move. Played as they are, a 24 fps drawing holds for 2-3 screen refreshes at 60 Hz and the motion steps. This tool:

1. pads every frame of a loop onto that loop's union box (one shared canvas per loop, so the frame and the next one
   line up texel for texel; the frames are already premultiplied, so the padding is exact transparent zero);
2. measures DIS optical flow from each frame to the next (the last frame to the loop's first: every loop starts and
   ends on the same drawing) and stores it as RG at a quarter of the frame's size, 8 bits, +-FLOW_MAX frame px, v
   flipped (texture v runs up);
3. writes the flows into the book's json (loops[i].flows, flow_max_px), with the frames' new uniform offsets/sizes.

GiantLit (the same shader the giants use) pushes frame i forward along the flow and pulls frame i+1 back, then mixes
them by the fraction of the frame the clock is in: the motion is continuous at any display rate.

Measured before adopting (12 fps proxy: frames i and i+2 predict i+1; mean abs error 0-255, premultiplied):
baker 2.27 vs crossfade 3.24 vs hold 4.21, carpenter 1.54 / 2.75 / 3.36, smith 3.31 / 4.51 / 5.30, press 1.39 / 2.05 /
2.53, scribe 0.93 / 1.42 / 1.86, potter 1.55 / 1.97 / 2.60. The quarter-size 8-bit flow is within 0.05 of the
full-resolution flow, at a sixteenth of the texels.

    python3 tools/art/flowbook.py baker carpenter press scribe potter smith
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
BOOKS = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
FLOW_MAX = 16.0      # frame px; one 24 fps step of the fastest hammer stays inside it (clipped beyond)


def load(p: Path) -> np.ndarray:
    return np.asarray(Image.open(p).convert("RGBA"))


def gray(pm: np.ndarray) -> np.ndarray:
    return cv2.cvtColor(pm[..., :3], cv2.COLOR_RGB2GRAY)


def book(key: str) -> dict:
    d = BOOKS / key
    jp = d / f"{key}.json"
    j = json.loads(jp.read_text())
    if j.get("version") != 2:
        raise SystemExit(f"{key}: not a v2 book")
    sc = j.get("scale", 1.0) or 1.0
    dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    report = {}
    for lp in j["loops"]:
        files, off, sz = lp["files"], lp["offsets"], lp["sizes"]
        n = len(files)
        # where each frame's content sits on the book's (scaled) canvas: offsets are in plate px, frames at scale sc
        rects = []
        imgs = []
        for i, f in enumerate(files):
            im = load(d / f)
            hp = im.shape[0]
            w, h = sz[4 * i + 2], sz[4 * i + 3]
            x, y = int(round(off[2 * i] * sc)), int(round(off[2 * i + 1] * sc))
            rects.append((x, y, w, h))
            imgs.append(im[hp - h:, :w])
        ux0 = min(r[0] for r in rects); uy0 = min(r[1] for r in rects)
        ux1 = max(r[0] + r[2] for r in rects); uy1 = max(r[1] + r[3] for r in rects)
        uw, uh = ux1 - ux0, uy1 - uy0
        wp, hp = -(-uw // 4) * 4, -(-uh // 4) * 4
        padded = []
        for (x, y, w, h), c in zip(rects, imgs):
            cv_ = np.zeros((hp, wp, 4), np.uint8)
            top = hp - uh                               # content block at the bottom-left, as the builder expects
            cv_[top + (y - uy0): top + (y - uy0) + h, x - ux0: x - ux0 + w] = c
            padded.append(cv_)
        uniform = all(r == rects[0] for r in rects) and imgs[0].shape[:2] == (hp, wp)
        for i, f in enumerate(files):
            if not uniform:
                Image.fromarray(padded[i], "RGBA").save(d / f, optimize=True)
        # the builder's placement: offsets in plate px (it multiplies by sc and rounds); keep the rounding exact
        lp["offsets"] = [v for _ in range(n) for v in (ux0 / sc, uy0 / sc)]
        lp["sizes"] = [v for _ in range(n) for v in (wp, hp, uw, uh)]
        flows, clipped = [], 0.0
        fw, fh = max(1, wp // 4), max(1, hp // 4)
        for i in range(n):
            a, b = padded[i], padded[(i + 1) % n]
            fl = dis.calc(gray(a), gray(b), None)
            clipped = max(clipped, float((np.abs(fl) > FLOW_MAX).mean()))
            small = cv2.resize(fl, (fw, fh), interpolation=cv2.INTER_AREA)
            enc = np.clip(small / FLOW_MAX * 0.5 + 0.5, 0, 1)
            rg = np.zeros((fh, fw, 4), np.uint8)
            rg[..., 0] = (enc[..., 0] * 255 + 0.5).astype(np.uint8)
            rg[..., 1] = (255 - (enc[..., 1] * 255 + 0.5)).astype(np.uint8)
            rg[..., 3] = 255
            fn = f"{Path(files[i]).parent.as_posix()}/fl_{i:03d}.png"
            Image.fromarray(rg, "RGBA").save(d / fn, optimize=True)
            flows.append(fn)
        lp["flows"] = flows
        report[lp["key"]] = {"frames": n, "canvas": [wp, hp], "flow_tex": [fw, fh], "clipped_px_frac_max": round(clipped, 5)}
    j["flow_max_px"] = FLOW_MAX
    j["flow"] = {"tool": "tools/art/flowbook.py", "method": "DIS medium, frame i -> i+1 (last -> first), quarter size RG8",
                 "loops": report}
    jp.write_text(json.dumps(j, indent=1))
    return report


if __name__ == "__main__":
    for k in sys.argv[1:]:
        print(k, book(k), flush=True)
