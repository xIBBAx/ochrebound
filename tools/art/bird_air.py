"""The painting's ink birds (B_bird_N.png, the flap cycle round the aqueduct and the Titan's startled flock), re-cut with
clear air round every wing (27 Nov 2026, owner: "no video, flipbook or sprite can ever clip a limb"; the border audit
found two of the seven touching their box: bird 4's right wingtip ran 21 px down its edge, bird 3's lower stroke 1 px).

hero_frame.py cut each bird from the owner's painting on a box 4 px wider than its ink mask (ink > 0.16), but kept an
alpha that reaches fainter paint (> 0.06), so a long wingtip could run past the box. Here each bird is re-cut from the
same painting with the same alpha formula, on the same centre, with AIR px round the whole of its alpha; the stroke the
box cut is whole again. hero_frame.json keeps the birds' old w/h (AddBirds orders the flap cycle by them, so the cycle
is unchanged); the check prints the flock's order by the new sprites' shape (AddTitanEcho's key) next to the old.

    ~/.venvs/ochrebound/bin/python -I tools/art/bird_air.py [--check]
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
AD = ROOT / "ArtDirection"
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
PAD = 200
AIR = 6
INK = np.array([58, 52, 60], np.uint8)


def main(check):
    plate = np.asarray(Image.open(AD / "plate_x2_av3.png").convert("RGB"))
    grey = cv2.cvtColor(plate, cv2.COLOR_RGB2GRAY).astype(np.float32) / 255
    meta = json.loads((ART / "hero_frame.json").read_text())
    blur = cv2.blur(grey, (41, 41))
    old_order, new_order = [], []
    for b in meta["birds"]:
        w, h = b["w"], b["h"]
        cx, cy = b["at_px"][0] - PAD, b["at_px"][1] - PAD
        shipped = np.asarray(Image.open(ART / b["file"]).convert("RGBA"))[..., 3].astype(np.float32) / 255
        best = None
        for X0 in range(cx - w // 2 - 2, cx - w // 2 + 3):          # the original box, found by matching its alpha
            for Y0 in range(cy - h // 2 - 2, cy - h // 2 + 3):
                ba = np.clip((blur[Y0:Y0 + h, X0:X0 + w] - grey[Y0:Y0 + h, X0:X0 + w] - 0.06) / 0.28, 0, 1)
                if ba.shape != shipped.shape:
                    continue
                e = float(np.abs(ba - shipped).mean())
                if best is None or e < best[0]:
                    best = (e, X0, Y0)
        e, X0, Y0 = best
        # the bird's own stroke only: alpha within 3 px of its strong ink (bird 4 is painted over a pier, whose shaded
        # edge the faint alpha would take along), then a box symmetric about the bird's centre (its sprite pivots there)
        # with AIR px of clear air beyond its alpha on the widest side
        R = 40
        bx0, by0 = X0 - R, Y0 - R
        ba = np.clip((blur[by0:Y0 + h + R, bx0:X0 + w + R] - grey[by0:Y0 + h + R, bx0:X0 + w + R] - 0.06) / 0.28, 0, 1)
        strong = ba > 0.35
        n, lb, st, _ = cv2.connectedComponentsWithStats(strong.astype(np.uint8), 8)
        core = np.zeros(ba.shape, bool); core[R:R + h, R:R + w] = True
        keep = np.isin(lb, [i for i in range(1, n) if (core & (lb == i)).any()])
        ba = ba * (cv2.dilate(keep.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0)
        ys, xs = np.nonzero(ba > 1 / 255)
        ccx, ccy = R + w / 2.0, R + h / 2.0
        hw = int(np.ceil(max(ccx - xs.min(), xs.max() + 1 - ccx))) + AIR
        hh = int(np.ceil(max(ccy - ys.min(), ys.max() + 1 - ccy))) + AIR
        x0, x1 = int(round(ccx - hw)), int(round(ccx - hw)) + 2 * hw
        y0, y1 = int(round(ccy - hh)), int(round(ccy - hh)) + 2 * hh
        ba = ba[y0:y1, x0:x1]
        g = (hw - w // 2, hh - h // 2)
        ys, xs = np.nonzero(ba > 1 / 255)
        m = min(ys.min(), xs.min(), ba.shape[0] - 1 - ys.max(), ba.shape[1] - 1 - xs.max())
        x0, y0, x1, y1 = bx0 + x0, by0 + y0, bx0 + x1, by0 + y1
        old_order.append((h / w, b["file"]))
        new_order.append(((y1 - y0) / (x1 - x0), b["file"]))
        print(f"{b['file']}: box match err {e:.4f}; {w}x{h} -> {x1 - x0}x{y1 - y0} (air {g} px), nearest alpha to an edge {m} px")
        if not check:
            Image.fromarray(np.dstack([np.broadcast_to(INK, ba.shape + (3,)), (ba * 255 + 0.5).astype(np.uint8)])).save(ART / b["file"])
    o = [f for _, f in sorted(old_order, reverse=True)]; nw = [f for _, f in sorted(new_order, reverse=True)]
    print("flap order by shape  old:", o, "\n                     new:", nw, "\n same:", o == nw)


if __name__ == "__main__":
    main("--check" in sys.argv)
