"""Magenta-keyed plane repaints (25 Nov 2026, the live audit D-02/D-07/D-08/D-09 and the owner's "nothing torn, burnt,
blurred or cut"): a box of one painted plane is sent to ChatGPT over flat magenta (#FF00FF = open air, kept open), with
the parts to be painted new shown flat grey; the repaint is registered back (SIFT on the paint that stays), tone-fitted
on that paint, keyed (magenta -> open, everything else solid, despilled) and laid into the plane, melted into the old
paint over the box's border. Each patch becomes an ordinary plane_patch.py entry (fill, hole and opening), so
living_extras.patches() lays it with the others.

    ~/.venvs/ochrebound/bin/python -I tools/art/mag_patch.py make NAME
    ~/.venvs/ochrebound/bin/python -I tools/art/mag_patch.py place NAME PAINTING.png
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
FILL = ROOT / "ArtDirection/fill"
WORK = ROOT / "ArtDirection/work/pad4"
MAG = np.float32([1.0, 0.0, 1.0]); GREY = np.float32([0.5, 0.5, 0.5])

# name: plane (work/pad4-relative), box (canvas px of that plane), grey: where to paint new (rects / "band" rows below a
# line where the plane is open), melt: px of the box border melted into the old paint
SPECS = {
    # Panel 3's east end: the cypress growing out of the pottery roof with no trunk, a pale ghost of a far tower hanging
    # in the near plane above it (the "#ebeae8 white triangle"), and the stairs ending in a grey blur against the sky
    "p3_east": {"plane": "Panel3/L4.png", "box": [2950, 300, 3913, 1440], "grey": [], "melt": 30,
                "ask": ("the tall cypress that grows out of the pottery house's roof with no trunk: give it its trunk going down "
                        "behind the roof, rooted in a small walled garden bed behind the house; the pale, half-transparent "
                        "ghost of a far white tower hanging under the tree's leaves at the upper right: remove it completely "
                        "(open sky there, so flat magenta); the stone stairs climbing to the right edge end in a grey blur: finish "
                        "them with a proper stone landing at the top, a low parapet wall along its far side and a squared "
                        "terminal pier, the same warm limestone, the same light")},
    # the lower town under the bridge, seen through the Door's arch (Arch #3) and, on a 21:9 screen, the next one: the
    # mid-town plane was open there (the far city's flat haze base showed as a grey-white void with a hard seam)
    "l3_under_c": {"plane": "L3.png", "box": [2900, 1250, 3948, 2036], "band": 1640, "melt": 30,
                   "ask": ("the flat grey area is what is seen through the arches under the bridge: paint it as the lower old "
                           "town in shade under the bridge, continuing the houses at the left: a small courtyard with stone "
                           "and plaster walls, a doorway, steps, a few potted plants and a bit of hanging cloth, warm but "
                           "shaded (the bridge's shadow), solid paint everywhere in that grey area, no sky, no fog")},
    # the far city's plane left of the Door: a blurred grey cone (the near rock's leftover from the split)
    "l2_cone": {"plane": "L2.png", "box": [2740, 1000, 3260, 1390], "grey": [], "melt": 24,
                "ask": ("a blurred, smeared grey cone-shaped rock in the middle (a leftover, not part of the painting): replace it "
                        "with what belongs behind it: the far city's sunlit terraces, walls and a few cypresses in the same "
                        "hazy blue-gold far-distance values as the rest of the image")},
    # the white house's terrace wall behind the children at the opening: its lower third washed by a creamy fog with
    # ghost streaks
    "l3_terrace": {"plane": "L3.png", "box": [1380, 1250, 2100, 1790], "grey": [], "melt": 24,
                   "ask": ("the lower third of the white plaster terrace wall is washed out by a creamy fog and faint ghost "
                           "streaks (a soft brown vertical smear, faint shapes): repaint that wall crisp and solid, sunlit "
                           "lime plaster with subtle wear, ending on a stone plinth at the bottom, consistent with the wall above")},
    # Panel 3: the wall between the well and the pottery house had a see-through hole (the far city and sky showed
    # through: "a pasted blue sky patch with a crisp seam")
    # Panel 3: the arched window niche above pigeon c's sill (27 Nov 2026, the known smudge left by 179baf87): where the
    # painting's pigeon was taken out of the street plane a muddy dark smear runs down out of the niche over the sill and
    # the wall at its right; the bird is a half-size Flow book now, so the smear showed round it and whole once it flew
    "p3_niche": {"plane": "Panel3/L4.png", "box": [963, 785, 1323, 1055], "grey": [], "melt": 22, "only": [1093, 862, 1193, 982],
                 "ask": ("the dark arched window niche in the middle of the stone wall has a muddy, dark, blotchy smear running "
                         "down out of it over the stone sill below it and onto the wall at its right (where a bird was painted "
                         "out): repaint the niche as a clean, simple dark arched opening with crisp edges and a little shadowed "
                         "depth, and the stone sill and the warm plaster-and-stone wall round it clean and continuous, the same "
                         "painted stone, wear and light as the rest of the wall; no bird, nothing new in it")},
    # Panel 3: the wall above pigeon d's parapet (27 Nov 2026): where the painting's pigeon was taken out the plaster
    # became a soft, textureless cream smear (the half-size Flow bird no longer covers it; whole once it flies). The
    # painting's own warm pale light on that wall stays; only the smear's rect is laid
    "p3_pigeon_d": {"plane": "Panel3/L4.png", "box": [2440, 590, 2760, 830], "grey": [], "melt": 18, "only": [2505, 635, 2705, 762],
                    "ask": ("just above the stone parapet in the middle, the wall has a soft, blurred, textureless cream smear (where a "
                            "bird was painted out): repaint that area as the same weathered plaster-and-stone wall as all around it, "
                            "continuing the painted stone shapes, cracks and plaster texture, keeping the warm pale sunlight the wall has "
                            "there; the parapet's top stays empty; no bird, nothing new")},
    "p3_wellwall": {"plane": "Panel3/L4.png", "box": [1560, 960, 2120, 1380], "grey": "holes", "limit": [1660, 1020, 1960, 1440], "melt": 20,
                    "ask": ("the flat grey area is a hole in the house wall: fill it with the house's own stone-and-plaster "
                            "wall continuing naturally (the same courses, the same light), the well's wooden post and the "
                            "pots in front unchanged")},
}


def load(plane):
    return np.asarray(Image.open(WORK / plane).convert("RGBA")).astype(np.float32) / 255


def make(name):
    sp = SPECS[name]
    x0, y0, x1, y1 = sp["box"]
    P = load(sp["plane"])[y0:y1, x0:x1]
    a = P[..., 3:4]
    rgb = P[..., :3] * a + MAG * (1 - a)
    grey = np.zeros(a.shape[:2], bool)
    if "band" in sp:
        rows = np.arange(y0, y1)[:, None]
        grey = (rows >= sp["band"]) & (a[..., 0] < 0.98)
        grey = cv2.morphologyEx(grey.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((7, 7), np.uint8)).astype(bool) & (rows >= sp["band"])
    elif sp.get("grey") == "holes":
        lx0, ly0, lx1, ly1 = sp["limit"]
        lim = np.zeros_like(grey); lim[ly0 - y0:ly1 - y0, lx0 - x0:lx1 - x0] = True
        grey = (a[..., 0] < 0.9) & lim
        grey = cv2.dilate(grey.astype(np.uint8), np.ones((9, 9), np.uint8)).astype(bool) & lim
    rgb[grey] = GREY
    np.save(FILL / f"mag_{name}_grey.npy", grey)
    Image.fromarray((np.clip(rgb, 0, 1) * 255 + 0.5).astype(np.uint8)).save(FILL / f"mag_{name}_input.png")
    print(f"{name}: input {x1 - x0}x{y1 - y0}, grey {int(grey.sum())} px -> {FILL / f'mag_{name}_input.png'}")
    print("ASK:", prompt(name))


def prompt(name):
    return ("Generate an image. This is a crop of one painted layer of my 2D painterly game; flat magenta #FF00FF means open "
            "air (other layers show through there). Repaint ONLY this: " + SPECS[name]["ask"] + ". Keep everything else in "
            "the image EXACTLY as it is (same framing, size, composition, colours, painterly style, lighting); keep the open "
            "air flat pure magenta #FF00FF with clean edges (no halo, no glow, no gradient); no text, no people.")


def place(name, painting):
    sp = SPECS[name]
    x0, y0, x1, y1 = sp["box"]
    inp = np.asarray(Image.open(FILL / f"mag_{name}_input.png").convert("RGB"))
    grey = np.load(FILL / f"mag_{name}_grey.npy")
    H, W = inp.shape[:2]
    p0 = np.asarray(Image.open(painting).convert("RGB"))
    big = cv2.resize(p0, (W, int(round(p0.shape[0] * W / p0.shape[1]))), interpolation=cv2.INTER_LANCZOS4)
    # register on the paint that stays (not magenta, not grey)
    inf = inp.astype(np.float32) / 255
    stays = (np.abs(inf - MAG).sum(2) > 0.25) & ~grey
    s = cv2.SIFT_create(10000)
    k1, d1 = s.detectAndCompute(cv2.cvtColor(big, cv2.COLOR_RGB2GRAY), None)
    k0, d0 = s.detectAndCompute(cv2.cvtColor(inp, cv2.COLOR_RGB2GRAY), (stays * 255).astype(np.uint8))
    mt = cv2.BFMatcher().knnMatch(d1, d0, k=2)
    good = [m for m, n in mt if m.distance < 0.72 * n.distance]
    M, inl = cv2.estimateAffinePartial2D(np.float32([k1[m.queryIdx].pt for m in good]), np.float32([k0[m.trainIdx].pt for m in good]),
                                         method=cv2.RANSAC, ransacReprojThreshold=2.0)
    reg = cv2.warpAffine(big, M, (W, H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT).astype(np.float32) / 255
    # key: magenta -> open (the same keyer as the giants'), despilled
    sys.path.insert(0, str(Path(__file__).resolve().parent))
    import orom_titan as ot
    regu = (reg * 255).astype(np.uint8)
    cover, _ = ot.key_alpha(regu)
    cover = np.clip(cv2.GaussianBlur(cover, (0, 0), 0.7), 0, 1)
    col = ot.despill(regu, cover)
    # tone: per channel, on the paint that stays, outliers (what was repainted) dropped
    for c in range(3):
        x, y = col[..., c][stays & (cover > 0.95)], inf[..., c][stays & (cover > 0.95)]
        ok = np.ones_like(x, bool)
        for _ in range(3):
            kk, bb = np.polyfit(x[ok], y[ok], 1)
            r = np.abs(x * kk + bb - y); ok = r < max(2.0 * r[ok].std(), 0.02)
        col[..., c] = col[..., c] * kk + bb
    col = np.clip(col, 0, 1)
    # melt into the old paint over the box border (where the old plane has paint or open air alike)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.minimum(np.minimum(xx, W - 1 - xx), np.minimum(yy, H - 1 - yy))
    w = np.clip(d / sp["melt"], 0, 1); w = w * w * (3 - 2 * w)
    if "only" in sp:                       # just this rect of the box (canvas px), melted over `melt`: the rest stays exact
        ox0, oy0, ox1, oy1 = sp["only"]
        do = np.minimum(np.minimum(xx - (ox0 - x0), (ox1 - x0) - xx), np.minimum(yy - (oy0 - y0), (oy1 - y0) - yy))
        wo = np.clip(do / sp["melt"], 0, 1); w = np.minimum(w, wo * wo * (3 - 2 * wo))
    fill_a = (w * cover).astype(np.float32)
    opening = (w * (1 - cover)).astype(np.float32)
    hole = w > 0
    Image.fromarray((np.dstack([col, fill_a]) * 255 + 0.5).astype(np.uint8)).save(FILL / f"patch_{name}_fill.png")
    np.save(FILL / f"patch_{name}_hole.npy", hole)
    np.save(FILL / f"patch_{name}_open.npy", opening)
    (FILL / f"patch_{name}.json").write_text(json.dumps({"plane": sp["plane"], "box": sp["box"], "painting": str(painting),
                                                         "registration": f"SIFT {int(inl.sum())}/{len(good)}"}, indent=1))
    chk = np.concatenate([inf, col * cover[..., None] + np.float32([0.2, 0.8, 0.3]) * (1 - cover[..., None])], 1)
    Image.fromarray((np.clip(chk, 0, 1) * 255).astype(np.uint8)).save(FILL / f"mag_{name}_check.jpg", quality=88)
    print(f"{name}: SIFT {int(inl.sum())}/{len(good)}, scale {np.hypot(M[0, 0], M[1, 0]):.4f}; solid {int((cover > 0.5).sum())} px, open {int((cover <= 0.5).sum())} px")


if __name__ == "__main__":
    {"make": make, "place": place}[sys.argv[1]](*sys.argv[2:])
