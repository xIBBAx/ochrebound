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
    # Panel 4, the dye-makers' stair (28 Nov 2026, owner: the secret W climb "physically behind the stonework"): the left
    # stepped balustrade with its carved sphere finial, the terracotta pot of jasmine on its block at the stair's foot, and
    # the ivy down the bakery wall on the right. "climb": drawn only while a child is on the stair (DepthClimbPath); in
    # the street the children walk in front of the stair's foot, so these stay off there.
    # fill_base: the upper block's right face is soft paint that SAM takes as vertical drips (a child behind it would show
    # through the gaps as torn slivers); from that occluder column on, each column is filled solid down to the median
    # (over 15 columns) of its deepest solid texel, a clean base line that follows the painted stone
    "stair_balustrade": {"panel": 4, "region": [180, 800, 520, 1500], "order": 15, "climb": True, "fill_base": [205, 15], "parts": {
        "finial": {"box": [350, 825, 408, 895], "points": [[378, 852], [378, 886]]},
        "upper": {"box": [328, 878, 505, 1000], "points": [[400, 940], [470, 960], [378, 890]]},
        "rail": {"box": [200, 935, 415, 1135], "points": [[260, 1060], [330, 1000], [230, 1100]]},
    }},
    "stair_pot": {"panel": 4, "region": [160, 1110, 420, 1500], "order": 16, "climb": True, "parts": {
        "flowers": {"box": [175, 1125, 405, 1275], "points": [[240, 1200], [330, 1180]]},
        "pot": {"box": [240, 1250, 345, 1350], "points": [[290, 1300]]},
        "block": {"box": [190, 1345, 365, 1495], "points": [[270, 1420], [330, 1440]]},
    }},
    # the High Parapet's perch: the stair's landing, its top treads, the upper balustrade block and finial and the right
    # wall, cut as one piece drawn just over the plane (under the children). When the street falls away for the vista
    # (VistaOverlookZone) the perch stays with the children; it is cut ~0.9 m below the landing so its lower edge always
    # sits below the frame while it is drawn on its own
    "stair_perch": {"panel": 4, "region": [300, 770, 830, 1110], "order": -29, "climb": True, "parts": {
        "landing": {"box": [440, 778, 790, 1105], "points": [[600, 800], [600, 860], [520, 930], [680, 950], [600, 1060]]},
        "upper": {"box": [328, 820, 505, 1000], "points": [[378, 852], [400, 940], [470, 960]]},
        "rightwall": {"box": [690, 785, 800, 1105], "points": [[735, 850], [745, 980]]},
    }},
    "stair_ivy": {"panel": 4, "region": [720, 960, 880, 1500], "order": 15, "climb": True, "parts": {
        "ivy": {"box": [728, 985, 865, 1470], "points": [[790, 1100], [770, 1250], [800, 1380]]},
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
    if "fill_base" in sp:
        from scipy.ndimage import median_filter
        fx0, med = sp["fill_base"]
        a = occ[..., 3].astype(np.float32) / 255
        Hh, Ww = a.shape
        deep = np.array([(np.nonzero(a[:, x] > 0.5)[0].max() if (a[:, x] > 0.5).any() else -1) for x in range(Ww)], np.float32)
        base = deep.copy(); base[fx0:] = median_filter(deep[fx0:], size=med, mode="nearest")
        for x in range(fx0, Ww):
            ys = np.nonzero(a[:, x] > 0.5)[0]
            if len(ys) == 0 or base[x] < 0: continue
            b = int(round(base[x]))
            a[ys[0]:b + 1, x] = 1.0; a[b + 1:, x] = 0.0
            if b + 1 < Hh: a[b + 1, x] = 0.55
            if b + 2 < Hh: a[b + 2, x] = 0.2
        occ[..., 3] = (np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8)
    out = ART / sub / f"O_{name}.png"
    Image.fromarray(occ, "RGBA").save(out)
    Image.fromarray(np.ascontiguousarray(shipn[y0:y1, x0:x1]), "RGBA").save(ART / sub / f"O_{name}_n.png")
    jp = ART / sub / "occluders.json"
    j = json.loads(jp.read_text()) if jp.exists() else {}
    j[name] = {**j.get(name, {}), "file": out.name, "rect_tex": [int(x0), int(y0), int(x1), int(y1)], "tex_size": [int(ship.shape[1]), int(ship.shape[0])],
               "order": sp["order"], "climb": bool(sp.get("climb", False))}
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
