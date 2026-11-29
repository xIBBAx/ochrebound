"""The red rug over the terrace parapet on Panel 1 (29 Nov 2026, owner: "the cloth that is hanging looks almost vanished").

The depth split gave the rug's body to the street plane (L4, scroll 1.0) while the terrace it hangs from, and the rug's
own outline, stayed on the mid-town plane (L3, scroll 0.48). At the opening view the two line up; one step down the
street they part: the body slides away with the street and the terrace keeps a hollow red frame with the wall's tiles
showing through it.

The rug goes home: its pixels on L4 are laid OVER L3 at the same texels (colour and normal map), then cleared from L4,
so it hangs on the terrace on every camera. 'Over' is associative, so the opening view is unchanged.
Runs on the SHIPPED planes (after pad4.apply: living_extras.main); pad4.json and the living marks take the new hashes.

    ~/.venvs/ochrebound/bin/python -I tools/art/rug_home.py [--check]
"""
from __future__ import annotations

import hashlib
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
SEARCH = (1350, 985, 1445, 1215)        # shipped Panel 1 L4 texels round the rug (x0, y0, x1, y1); x0 = the
                                        # wall sliver and the vine left of it stay on the street plane


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def load(p):
    return np.asarray(Image.open(p).convert("RGBA")).astype(np.float32) / 255


def over(top, bot):
    """Premultiplied 'over' of two straight-alpha RGBA arrays (n, 4)."""
    ta, ba = top[:, 3:4], bot[:, 3:4]
    oa = ta + ba * (1 - ta)
    oc = (top[:, :3] * ta + bot[:, :3] * ba * (1 - ta)) / np.maximum(oa, 1e-6)
    return np.hstack([oc, oa])


def save(path, arr):
    before = sha(path)
    Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(path, compress_level=6)
    side = json.loads((ART / "pad4.json").read_text())
    rel = str(path.relative_to(ART))
    if rel in side.get("files", {}) and side["files"][rel]["done"] == before:
        side["files"][rel]["done"] = sha(path)
        (ART / "pad4.json").write_text(json.dumps(side, indent=1))
    mark = ROOT / "ArtDirection/work/living" / f"{path.parent.name}_{path.name}.written"
    if mark.exists() and mark.read_text() == before:
        mark.write_text(sha(path))


def apply(check=False):
    p3, p4, n3, n4 = ART / "L3.png", ART / "L4.png", ART / "L3_n.png", ART / "L4_n.png"
    a3, a4, b3, b4 = load(p3), load(p4), load(n3), load(n4)
    x0, y0, x1, y1 = SEARCH
    c = a4[y0:y1, x0:x1]
    hsv = cv2.cvtColor((c[..., :3] * 255).astype(np.uint8), cv2.COLOR_RGB2HSV)
    red = (((hsv[..., 0] <= 20) | (hsv[..., 0] >= 165)) & (hsv[..., 1] > 50) & (c[..., 3] > 0.04)).astype(np.uint8)
    n, lb, st, _ = cv2.connectedComponentsWithStats(red, 8)
    if n < 2 or st[1:, 4].max() < 2000:
        print("rug_home: no rug left on the street plane (already home)"); return 0
    k = 1 + int(np.argmax(st[1:, 4]))
    rx, ry, rw, rh, ra = st[k]
    # the rug's whole footprint: everything painted on L4 inside its box (its pale tassels and soft edge included),
    # grown 3 px so no red fringe stays behind on the street plane
    box = np.zeros(c.shape[:2], np.uint8)
    box[max(0, ry - 3):ry + rh + 4, rx:rx + rw + 4] = 1           # its left edge is the sliver line
    m = (box > 0) & (c[..., 3] > 0)
    M = np.zeros(a4.shape[:2], bool); M[y0:y1, x0:x1] = m
    print(f"rug_home: rug at L4 texels {x0 + rx}-{x0 + rx + rw} x {y0 + ry}-{y0 + ry + rh} ({int(ra)} red px, {int(M.sum())} px moved)")
    if check:
        return int(M.sum())
    t = a4[M, 3:4]                                     # the normals follow the colour's coverage
    b3[M, :3] = b4[M, :3] * t + b3[M, :3] * (1 - t)
    a3[M] = over(a4[M], a3[M])
    a4[M, 3] = 0.0
    for path, arr in ((p3, a3), (p4, a4), (n3, b3), (n4, b4)):
        save(path, arr)
    return int(M.sum())


if __name__ == "__main__":
    apply("--check" in sys.argv)
