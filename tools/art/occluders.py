"""Street props the children can pass BEHIND (27 Nov 2026, owner: "realistic 2.5D obstacle navigation, depth occlusion
... stepping cleanly behind deep props like the well").

The street plane (L4) is one painting: a prop standing on the walkway is paint, under the children. An occluder is that
prop cut out of the SHIPPED plane, pixel for pixel (its own colour and normals, the same material and filtering), drawn
above the children: with nobody behind it, it is invisible (it is the plane over itself); with a child behind it, the
prop hides their legs. The matte is SAM 2.1 (tools/art/plate_layers.Sam) on the painted-size plane from box + point
prompts per part, kept to solid paint, specks dropped, grown 1 px over the ink outline and feathered, then taken through
pad4's own transform (rows padded on top, x16/17, Lanczos) to the shipped texture. HeroFrameBuilder places each one under
its panel's L4 at the texel it came from; StreetDepthLane walks the children behind it (Art/HeroFrame/lane.json).

    ~/.venvs/ochrebound/bin/python -I tools/art/occluders.py NAME        # -> Art/HeroFrame/PanelN/O_NAME.png (+ _n), occluders.json
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import pad4                      # noqa: E402

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
CHECK = ROOT / "ArtDirection/occluders"

# region: painted-size canvas box the prompts live in; parts: SAM prompts in canvas px; order: sorting order (the
# children draw at 9-10, their shadows at 7, the porter and his sacks at 20-23)
SPECS = {
    # Panel 3: the stone well, its two posts, beam and rope, the ring of flat stones round its foot, the big amphora and
    # the small pot beside it; it stands in front of the arch's steps and the vine wall, with paving behind it
    "well": {"panel": 3, "region": [1150, 950, 1950, 1530], "order": 15, "parts": {
        "frame": {"box": [1420, 1060, 1720, 1310], "points": [[1445, 1200], [1570, 1200], [1560, 1110], [1470, 1100]]},
        "base": {"box": [1270, 1290, 1770, 1515], "points": [[1450, 1400], [1550, 1350], [1350, 1495], [1620, 1460]]},
        "amphora": {"box": [1690, 1350, 1815, 1505], "points": [[1750, 1420]]},
        "pot": {"box": [1650, 1435, 1722, 1505], "points": [[1688, 1475]]},
    }},
}


def make(name):
    import plate_layers as pl
    sp = SPECS[name]
    sub = f"Panel{sp['panel']}/" if sp["panel"] > 1 else ""
    keep = np.asarray(Image.open(pad4.KEEP / sub / "L4.png").convert("RGBA"))
    H, W = keep.shape[:2]
    X0, Y0, X1, Y1 = sp["region"]
    crop = keep[Y0:Y1, X0:X1]
    a = crop[..., 3:4].astype(np.float32) / 255
    rgb = (crop[..., :3] * a + 128 * (1 - a)).astype(np.uint8)
    s = pl.Sam(rgb)
    m = np.zeros(rgb.shape[:2], np.uint8)
    for part, p in sp["parts"].items():
        b = p["box"]
        mk = s.mask([b[0] - X0, b[1] - Y0, b[2] - X0, b[3] - Y0], [[x - X0, y - Y0] for x, y in p["points"]], [1] * len(p["points"]))
        print(f"{name}/{part}: {int(mk.sum())} px")
        m |= mk
    m &= (crop[..., 3] > 230).astype(np.uint8)                      # solid paint only (no ghosts in the plane's holes)
    n, lb, st, _ = cv2.connectedComponentsWithStats(m, 8)
    big = max([st[i][4] for i in range(1, n)], default=0)
    for i in range(1, n):
        if st[i][4] < max(150, 0.002 * big):
            m[lb == i] = 0
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
    m = cv2.dilate(m, np.ones((3, 3), np.uint8))                     # over the ink outline
    soft = cv2.GaussianBlur(m.astype(np.float32), (0, 0), 0.8)
    full = np.zeros((H, W), np.float32); full[Y0:Y1, X0:X1] = soft
    # pad4's transform: the plane sits at the bottom-left of a PW (or 2 PW) x PH container, resampled by 16/17
    pw, tw = (pad4.PW, pad4.TW) if W <= pad4.PW else (2 * pad4.PW, 2 * pad4.TW)
    big_m = np.zeros((pad4.PH, pw), np.float32); big_m[pad4.PH - H:, :W] = full
    ms = np.clip(np.asarray(Image.fromarray(big_m).resize((tw, pad4.TH), Image.LANCZOS)), 0, 1)
    ship = np.asarray(Image.open(ART / sub / "L4.png").convert("RGBA"))
    shipn = np.asarray(Image.open(ART / sub / "L4_n.png").convert("RGBA"))
    ys, xs = np.nonzero(ms > 1.0 / 255)
    x0, y0 = (xs.min() - 4) // 4 * 4, (ys.min() - 4) // 4 * 4              # on the 4-texel block grid: compresses as the plane
    x1, y1 = -(-(xs.max() + 5) // 4) * 4, -(-(ys.max() + 5) // 4) * 4
    occ = ship[y0:y1, x0:x1].copy()
    occ[..., 3] = (occ[..., 3].astype(np.float32) * ms[y0:y1, x0:x1] + 0.5).astype(np.uint8)
    out = ART / sub / f"O_{name}.png"
    Image.fromarray(occ, "RGBA").save(out)
    Image.fromarray(np.ascontiguousarray(shipn[y0:y1, x0:x1]), "RGBA").save(ART / sub / f"O_{name}_n.png")
    jp = ART / sub / "occluders.json"
    j = json.loads(jp.read_text()) if jp.exists() else {}
    j[name] = {**j.get(name, {}), "file": out.name, "rect_tex": [int(x0), int(y0), int(x1), int(y1)], "tex_size": [int(ship.shape[1]), int(ship.shape[0])],
               "order": sp["order"]}
    jp.write_text(json.dumps(j, indent=1))
    CHECK.mkdir(parents=True, exist_ok=True)
    c = occ.astype(np.float32) / 255
    chk = np.indices(c.shape[:2]).sum(0) // 8 % 2
    bg = np.where(chk[..., None], [1.0, 0.0, 1.0], [0.0, 0.6, 0.0])
    comp = c[..., :3] * c[..., 3:4] + bg * (1 - c[..., 3:4])
    Image.fromarray((comp * 255).astype(np.uint8)).save(CHECK / f"{name}_check.png")
    print(f"{name}: {out.relative_to(ROOT)} {x1 - x0}x{y1 - y0} at tex {x0},{y0} (texture {ship.shape[1]}x{ship.shape[0]}), "
          f"solid {int((ms > 0.5).sum())} texels")


if __name__ == "__main__":
    make(sys.argv[1])
