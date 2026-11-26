"""The sky behind the old fig canopy (26 Nov 2026, AGY T7 REG-03, cams 29-54: "torn cloud cutout, olive leaf specks,
horizon rail ghost" in L0's eastern sky). The sky plane barely scrolls (0.04), so the painting's own sky where the fig
canopy hid it at the opening (an inpaint: a washed grey column with leaf specks, the canopy's ghost cutting the clouds,
mirrored cloud ghosts, an old aqueduct rail, a stray pennant, a long sliver) is revealed as the canopy slides away.

The region (shipped L0 texels, ArtDirection/fill/l0_east.json) went to the owner's ChatGPT with the defects flooded
magenta (l0_east_input.png) and came back as clean sky (l0_east_chatgpt.png). Placed here: registered on the
untouched sky (ECC, affine), colour fitted per channel on it, laid inside the mask, feathered 12 px inside its edge
and over the last 80 px before the crop's east edge. Below the crop
the sliver crosses a smooth gradient and is bridged column to column. The placed fill is kept (l0_east_fill.png, RGBA,
alpha = weight) so living_extras can lay it again after a rebuild.

    ~/.venvs/ochrebound/bin/python -I tools/art/sky_east.py make     # ChatGPT output -> l0_east_fill.png
    ~/.venvs/ochrebound/bin/python -I tools/art/sky_east.py apply    # lay the fill on the shipped L0 (rehash)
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
FILL = ROOT / "ArtDirection/fill"
SLIVER = (3265, 895, 3395, 1215)          # texels: the sliver below the crop (bridged across)
SLAB = (2715, 470, 3145, 585)             # texels: a blank pale slab on the aqueduct's line (seen at cam 47.5)
SLAB_DONOR_X = 2280                       # ...filled from the sky west of it at the same height, mirrored


def make():
    meta = json.loads((FILL / "l0_east.json").read_text())
    X0, Y0, X1, Y1 = meta["crop_tex"]
    m = np.load(FILL / "l0_east_mask.npy")
    src = np.asarray(Image.open(ART / "L0.png").convert("RGB")).astype(np.float32)[Y0:Y1, X0:X1] / 255
    gpt = np.asarray(Image.open(FILL / "l0_east_chatgpt.png").convert("RGB").resize((X1 - X0, Y1 - Y0), Image.LANCZOS)).astype(np.float32) / 255
    keep = cv2.erode((~m).astype(np.uint8), np.ones((15, 15), np.uint8)).astype(bool)
    # register ChatGPT's image on the untouched sky (ECC on grey, affine)
    g0 = cv2.cvtColor(src, cv2.COLOR_RGB2GRAY); g1 = cv2.cvtColor(gpt, cv2.COLOR_RGB2GRAY)
    warp = np.eye(2, 3, dtype=np.float32)
    try:
        _, warp = cv2.findTransformECC(g0, g1, warp, cv2.MOTION_AFFINE,
                                       (cv2.TERM_CRITERIA_EPS | cv2.TERM_CRITERIA_COUNT, 200, 1e-6), keep.astype(np.uint8), 5)
    except cv2.error as e:
        print("ECC failed, identity used:", e)
    al = cv2.warpAffine(gpt, warp, (X1 - X0, Y1 - Y0), flags=cv2.INTER_LINEAR | cv2.WARP_INVERSE_MAP, borderMode=cv2.BORDER_REFLECT)
    # colour: per channel gain/offset on the untouched sky
    for c in range(3):
        A = np.stack([al[..., c][keep], np.ones(keep.sum())], 1)
        g, o = np.linalg.lstsq(A, src[..., c][keep], rcond=None)[0]
        al[..., c] = np.clip(al[..., c] * g + o, 0, 1)
    err = np.abs(al - src)[keep].mean() * 255
    print(f"registered: warp {np.round(warp, 4).tolist()}, mean error on untouched sky {err:.1f}/255")
    # weight: inside the mask, feathered 10 px from its edge, never on texels the opening sees
    dist = cv2.distanceTransform(m.astype(np.uint8), cv2.DIST_L2, 5)
    vo = np.load(FILL / "l0_east_vo.npy")[Y0:Y1, X0:X1].astype(np.float32)
    prot = vo >= 0.02
    dprot = cv2.distanceTransform((~prot).astype(np.uint8), cv2.DIST_L2, 5)
    dright = (X1 - X0 - 1 - np.arange(X1 - X0))[None, :].astype(np.float32) * np.ones((Y1 - Y0, 1), np.float32)
    # soft where it meets paint it does not replace: 12 px inside the mask's edge, 80 px before the crop's east edge
    # (the sky beyond carries on as painted). The opening frame is NOT protected here: what it sees of this sky, through
    # gaps in the fig canopy, is the same washed inpaint; keeping it made the repaint a patchwork round those gaps (the
    # opening-frame change is measured on its still before shipping)
    w = np.clip(np.minimum(dist / 12.0, dright / 80.0), 0, 1)
    rgba = np.dstack([al, w])
    Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(FILL / "l0_east_fill.png")
    print(f"fill: {int((w > 0).sum())} texels laid ({int((m & prot).sum())} of them seen by the opening frame)")


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def apply():
    meta = json.loads((FILL / "l0_east.json").read_text())
    X0, Y0, X1, Y1 = meta["crop_tex"]
    f = ART / "L0.png"
    im = np.asarray(Image.open(f).convert("RGBA")).astype(np.float32) / 255
    fl = np.asarray(Image.open(FILL / "l0_east_fill.png").convert("RGBA")).astype(np.float32) / 255
    out = im.copy()
    w = fl[..., 3:4]
    out[Y0:Y1, X0:X1, :3] = fl[..., :3] * w + im[Y0:Y1, X0:X1, :3] * (1 - w)
    # the sliver below the crop: each row bridged from the sky either side (a smooth gradient there), never where seen
    sx0, sy0, sx1, sy1 = SLIVER
    vo = np.load(FILL / "l0_east_vo.npy").astype(np.float32)
    for y in range(sy0, sy1):
        l, r = out[y, sx0 - 6:sx0, :3].mean(0), out[y, sx1:sx1 + 6, :3].mean(0)
        t = np.linspace(0, 1, sx1 - sx0)[:, None]
        row = l * (1 - t) + r * t
        ok = vo[y, sx0:sx1] < 0.02
        out[y, sx0:sx1, :3][ok] = row[ok]
    # the slab: mirrored sky from the west, its low frequencies fitted to the slab's rim, feathered 24 px
    bx0, by0, bx1, by1 = SLAB
    w_, h_ = bx1 - bx0, by1 - by0
    donor = out[by0:by1, SLAB_DONOR_X:SLAB_DONOR_X + w_, :3][:, ::-1].copy()
    rim = np.zeros((h_, w_), bool); rim[:6] = rim[-6:] = True; rim[:, :6] = rim[:, -6:] = True
    tgt = out[by0:by1, bx0:bx1, :3]
    donor = donor - cv2.GaussianBlur(donor, (0, 0), 30) + cv2.GaussianBlur(tgt, (0, 0), 30) * 0 + tgt[rim].mean(0) \
        + (cv2.GaussianBlur(donor, (0, 0), 30) - donor[rim].mean(0)) * 0.6
    yy, xx = np.mgrid[0:h_, 0:w_]
    edge = np.minimum(np.minimum(xx, w_ - 1 - xx), np.minimum(yy, h_ - 1 - yy)).astype(np.float32)
    ws = np.clip(edge / 24.0, 0, 1)[..., None]
    out[by0:by1, bx0:bx1, :3] = np.clip(donor, 0, 1) * ws + tgt * (1 - ws)
    # specks the donor carried (small blobs far brighter than the sky round them) are painted out
    reg = (np.clip(out[by0:by1, bx0:bx1, :3], 0, 1) * 255).astype(np.uint8)
    lum = reg.mean(-1).astype(np.float32)
    sp = (lum - cv2.medianBlur(reg, 21).mean(-1) > 22).astype(np.uint8)
    n, lb, st, _ = cv2.connectedComponentsWithStats(sp, 8)
    m8 = np.zeros_like(sp)
    for i in range(1, n):
        if st[i][4] < 300:
            m8[lb == i] = 1
    if m8.any():
        m8 = cv2.dilate(m8, np.ones((5, 5), np.uint8))
        out[by0:by1, bx0:bx1, :3] = cv2.inpaint(reg, m8, 5, cv2.INPAINT_TELEA).astype(np.float32) / 255
    before = sha(f)
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(f, compress_level=6)
    side = json.loads((ART / "pad4.json").read_text())
    if side["files"].get("L0.png", {}).get("done") == before:
        side["files"]["L0.png"]["done"] = sha(f); (ART / "pad4.json").write_text(json.dumps(side, indent=1))
    mark = ROOT / "ArtDirection/work/living/HeroFrame_L0.png.written"
    if mark.exists() and mark.read_text() == before:
        mark.write_text(sha(f))
    print(f"sky_east: L0 east sky laid ({int((fl[..., 3] > 0).sum())} texels) + sliver bridged + slab filled")


if __name__ == "__main__":
    {"make": make, "apply": apply}[sys.argv[1]]()
