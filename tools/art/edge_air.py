"""Soft textures fade to nothing before their own edges (27 Nov 2026, the border audit: the dust blot, a cloud wisp and
the grass blade the street's FX draw had faint alpha (16-93/255) on their borders, which shows as a square edge or a
flat-cut tip wherever they are drawn). Alpha is multiplied by a smooth ramp over PX px at each edge; colour is left as
it is (these textures are straight alpha). Originals go to ArtDirection/fx_pre_air/ (git-ignored).

    ~/.venvs/ochrebound/bin/python -I tools/art/edge_air.py PX FILE [FILE ...]
"""
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image

BACK = Path("/mnt/d/ochrebound/ArtDirection/fx_pre_air")
px = float(sys.argv[1])
for f in sys.argv[2:]:
    p = Path(f)
    im = np.asarray(Image.open(p).convert("RGBA")).astype(np.float32)
    h, w = im.shape[:2]
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.minimum(np.minimum(yy, h - 1 - yy), np.minimum(xx, w - 1 - xx)).astype(np.float32)
    t = np.clip(d / px, 0, 1); t = t * t * (3 - 2 * t)
    before = max(im[0, :, 3].max(), im[-1, :, 3].max(), im[:, 0, 3].max(), im[:, -1, 3].max())
    BACK.mkdir(parents=True, exist_ok=True)
    if not (BACK / p.name).exists():
        shutil.copy(p, BACK / p.name)
    im[..., 3] = im[..., 3] * t
    Image.fromarray(np.clip(im + 0.5, 0, 255).astype(np.uint8), "RGBA").save(p)
    print(f"{p.name}: edge alpha max {int(before)} -> 0, ramp {px:g} px over {w}x{h}")
