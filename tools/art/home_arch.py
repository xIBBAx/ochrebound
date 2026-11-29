"""The children's home behind the laundry arch on Panel 2 (29 Nov 2026, owner: "make that entry ... they can go inside as
their home is located inside of here and then vanish a couple of seconds, then S and they will come back").

Cuts, pixel for pixel from the SHIPPED street plane (Panel2/L4.png and its normal map), everything of the arch that stands
IN FRONT of a child walking in under it: the stone surround (jambs, voussoirs, the ivy on them), the oil jar on the sill
and the sticks leaning on the right jamb. The opening itself (the alley's stair, its walls, the sky above) is cleared, and
so is everything below the sill's top edge (the floor a child stands on never covers its feet).
The opening is traced by hand along the arch's soffit and the jambs' inner faces (SAM 2.1 took only the alley's middle and
left its sunlit left wall and the sky under the arch as "stone"); SAM 2.1 (tools/art/plate_layers.Sam) cuts the jar and
the sticks, which stand in front of the opening. Coordinates are texels of the shipped plane.

Writes Art/HeroFrame/Panel2/O_home_arch.png (+ _n.png) and home_arch.json (rect in texels of the shipped plane, the
plane's texel size, the sorting order, and the measured walk: the opening's centre, the sill's top and the stair's
treads in world metres) for HeroFrameBuilder.HomeArch() and World.HomeArch.

    ~/.venvs/ochrebound/bin/python -I tools/art/home_arch.py [--debug OUT.png]
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import plate_layers as pl  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
P2 = ART / "Panel2"
# texels of the shipped Panel2/L4.png (4096 x 2048) round the arch: x0, y0, x1, y1
RECT = (330, 610, 990, 1400)
# in RECT coordinates (texels from its top-left): the opening, the stone, the jar, the sticks
OPENING = [(118, 774), (112, 560), (110, 300), (130, 260), (160, 225), (185, 205), (210, 192), (260, 187), (310, 192),
           (340, 205), (370, 230), (400, 265), (408, 300), (410, 340), (410, 774)]
JAR = ((88, 670, 170, 785), [(128, 735)])                 # box, points
STICKS = ((392, 600, 532, 795), [(430, 700), (470, 690), (505, 700)])
SILL_ROW = 774           # RECT row of the sill's top edge (the floor below it never covers a child's feet)
ORDER = 8                # under the children on the street (Ishia 10, Kai 9, her scarf 9); over them once they
                         # cross the sill (World.HomeArch drops their drawings to 6 and 5)


def world(tx, ty):
    """Shipped Panel 2 texel -> world metres (plane_view's mapping for a scroll-1.0 plane, inverted)."""
    hf = json.loads((ART / "hero_frame.json").read_text()); p2 = json.loads((P2 / "panel2.json").read_text())
    ppm, pad = hf["ppm"], hf["pad_px"]; ps = json.loads((ART / "pad4.json").read_text())["scale"]
    CH = 2048
    x = (tx / ps + (p2["origin_px"][0] - pad)) / ppm
    y = ((CH - ty) / ps - pad) / ppm
    return float(x), float(y)


def main(debug=None):
    x0, y0, x1, y1 = RECT
    col = np.asarray(Image.open(P2 / "L4.png").convert("RGBA"))
    nrm = np.asarray(Image.open(P2 / "L4_n.png").convert("RGBA"))
    c = col[y0:y1, x0:x1].copy(); n = nrm[y0:y1, x0:x1].copy()
    rgb = np.ascontiguousarray(c[..., :3])
    s = pl.Sam(rgb)
    opening = np.zeros(rgb.shape[:2], np.uint8)
    cv2.fillPoly(opening, [np.array(OPENING, np.int32)], 1)
    opening = opening.astype(bool)
    jar = s.mask(list(JAR[0]), [list(p) for p in JAR[1]], [1] * len(JAR[1])).astype(bool)
    sticks = s.mask(list(STICKS[0]), [list(p) for p in STICKS[1]], [1] * len(STICKS[1])).astype(bool)
    # only the stone within reach of a child inside the opening (70 px ring): the arch's outer rim against the sky is soft
    # and drawn once, by the plane (drawn twice it would harden)
    ring = cv2.dilate(opening.astype(np.uint8), cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (141, 141))).astype(bool)
    keep = ((~opening) & ring) | jar | sticks
    keep[SILL_ROW:] = False
    a = c[..., 3].astype(np.float32) * cv2.GaussianBlur(keep.astype(np.float32), (0, 0), 0.8)
    c[..., 3] = np.clip(a, 0, 255).astype(np.uint8)
    n[..., 3] = c[..., 3]
    Image.fromarray(c).save(P2 / "O_home_arch.png")
    Image.fromarray(n).save(P2 / "O_home_arch_n.png")
    ys, xs = np.nonzero(opening[:SILL_ROW])
    centre_tx = x0 + float(np.median(xs[ys > ys.max() - 120]))       # the opening's centre near the floor
    cx, _ = world(centre_tx, 0)
    _, sill_y = world(0, y0 + SILL_ROW)
    lx, _ = world(x0 + xs.min(), 0); rx, _ = world(x0 + xs.max(), 0)
    meta = {"file": "O_home_arch.png", "normal": "O_home_arch_n.png", "rect_tex": [x0, y0, x1, y1], "tex_size": [col.shape[1], col.shape[0]],
            "order": ORDER, "opening_x_m": [lx, rx], "centre_x_m": cx, "sill_y_m": sill_y,
            # the stair in the alley (RECT rows of its bottom and of the point where a child has gone in out of sight)
            "stair_foot_y_m": world(0, y0 + 742)[1], "stair_far_y_m": world(0, y0 + 655)[1]}
    (P2 / "home_arch.json").write_text(json.dumps(meta, indent=1))
    print(f"home_arch: opening {int(opening.sum())} px, jar {int(jar.sum())} px, sticks {int(sticks.sum())} px; "
          f"centre x {cx:.3f} m, opening {lx:.2f}-{rx:.2f} m, sill y {sill_y:.3f} m")
    if debug:
        v = rgb.astype(np.float32).copy()
        v[opening] = v[opening] * 0.45 + np.array([0, 200, 255]) * 0.55
        v[jar] = v[jar] * 0.5 + np.array([255, 0, 0]) * 0.5
        v[sticks] = v[sticks] * 0.5 + np.array([255, 0, 255]) * 0.5
        v[SILL_ROW] = (255, 255, 0)
        Image.fromarray(v.astype(np.uint8)).save(debug)


if __name__ == "__main__":
    main(sys.argv[sys.argv.index("--debug") + 1] if "--debug" in sys.argv else None)
