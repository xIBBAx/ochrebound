"""Comma, the cat (docs/STORY.md: "Belongs to nobody. Always sleeps on the most important page in the room. ... She
just likes warm paper."), on the live street (1 Dec 2026): asleep on the press's stack of fresh sheets, on the little
cabinet beside the woman reading them, in the opening view. Painted in by ChatGPT on the street as the game draws it,
animated by two Google Flow loops (first = last frame = that painting), turned into an in-place book by flipbook.py v2.

    ~/.venvs/ochrebound/bin/python -I tools/art/comma.py input        # the street at the stack -> ChatGPT's input
    ~/.venvs/ochrebound/bin/python -I tools/art/comma.py place PAINTED.png   # register ChatGPT's cat -> Flow first frame
                                                                        # + her silhouette (S_comma.png) for the book

The box is plate px (ArtDirection/plate_1234_x2.png, the stitched painting), 16:9. The input is the graded street
plane (L4, what the game draws there: the painted Kai of the plate is not in it) over the painting where L4 is open.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import flipbook as fb  # noqa: E402

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
A = ROOT / "cinematic/actors"
BOX = [890, 1135, 1290, 1360]          # plate px: the reader's cabinet, its stack of fresh sheets, the pot beside it
OUT_W, OUT_H = 1920, 1080


def street():
    x0, y0, x1, y1 = BOX
    plate = np.asarray(Image.open(ROOT / "ArtDirection/plate_1234_x2.png").convert("RGB"))[y0:y1, x0:x1].astype(np.float32) / 255
    L4 = fb.l4_crop(BOX)
    a = np.clip(L4[..., 3:4], 0, 1)
    return np.clip(L4[..., :3] * a + plate * (1 - a), 0, 1), L4[..., 3]


def make_input():
    rgb, a = street()
    print("L4 cover in the box: %.1f %%" % (100 * (a > 0.9).mean()))
    up = cv2.resize((rgb * 255).astype(np.uint8), (OUT_W, OUT_H), interpolation=cv2.INTER_LANCZOS4)
    Image.fromarray(up).save(A / "comma_input.png")
    (A / "comma_frame.json").write_text(json.dumps({"box_plate_px": BOX, "size": [OUT_W, OUT_H]}))
    print("wrote", A / "comma_input.png", up.shape)


def place(painted):
    """ChatGPT repaints the whole picture: register it onto the input, keep ONLY the cat (and her shadow on the sheets),
    and lay her into the input, so every other pixel is the street exactly as the game draws it."""
    inp = np.asarray(Image.open(A / "comma_input.png").convert("RGB"))
    P = np.asarray(Image.open(painted).convert("RGB"))
    P = cv2.resize(P, (OUT_W, OUT_H), interpolation=cv2.INTER_AREA) if P.shape[:2] != inp.shape[:2] else P
    g1, g2 = cv2.cvtColor(inp, cv2.COLOR_RGB2GRAY), cv2.cvtColor(P, cv2.COLOR_RGB2GRAY)
    sift = cv2.SIFT_create(6000)
    k1, d1 = sift.detectAndCompute(g1, None); k2, d2 = sift.detectAndCompute(g2, None)
    m = [a for a, b in cv2.BFMatcher().knnMatch(d2, d1, k=2) if a.distance < 0.75 * b.distance]
    src = np.float32([k2[x.queryIdx].pt for x in m]); dst = np.float32([k1[x.trainIdx].pt for x in m])
    M, inl = cv2.estimateAffinePartial2D(src, dst, ransacReprojThreshold=2.5, maxIters=8000)
    print(f"register: {int(inl.sum())} inliers of {len(m)}; M = {np.round(M, 4).tolist()}")
    Pw = cv2.warpAffine(P, M, (OUT_W, OUT_H), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REFLECT)
    Image.fromarray(Pw).save(A / "comma_painted_reg.png")
    lab = lambda x: cv2.cvtColor(x, cv2.COLOR_RGB2LAB).astype(np.float32)
    d = cv2.GaussianBlur(np.linalg.norm(lab(Pw) - lab(inp), axis=2), (0, 0), 2.0)
    # ChatGPT redraws the whole picture a little (the hanging pages, the sheets' edges): the difference alone runs into
    # those, so the cat is cut by SAM 2.1 from a box and a few points (her body, head, tail; not the sheets or the wall)
    import plate_layers as pl
    sam = pl.Sam(np.ascontiguousarray(Pw))
    pos = [(600, 330), (520, 370), (850, 350), (700, 300), (650, 425)]
    neg = [(600, 480), (900, 250), (455, 250), (1050, 420), (380, 420)]
    cat = sam.mask([430, 240, 995, 452], [list(p) for p in pos + neg], [1] * len(pos) + [0] * len(neg)).astype(np.uint8)
    n, labl, st, _ = cv2.connectedComponentsWithStats(cat, 8)
    cat = (labl == (int(np.argmax(st[1:, 4])) + 1)).astype(np.uint8) if n > 1 else cat
    cat = cv2.morphologyEx(cat, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    ff = cat.copy(); mk = np.zeros((OUT_H + 2, OUT_W + 2), np.uint8); cv2.floodFill(ff, mk, (0, 0), 1); cat |= (1 - ff)
    # her contact shadow on the top sheet: in each column she covers, what the painting darkened in the 30 px under her
    # (only there: ChatGPT's own sheet edges and the wall beside her ears stay the street's)
    ys_, xs_ = np.nonzero(cat)
    shadow = np.zeros_like(cat)
    darker = (lab(inp)[..., 0] - lab(Pw)[..., 0]) > 6
    for x in range(xs_.min(), xs_.max() + 1):
        col = np.nonzero(cat[:, x])[0]
        if len(col):
            b = col.max()
            shadow[b - 6:b + 30, x] = darker[b - 6:b + 30, x]
    shadow = cv2.morphologyEx(shadow, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    near = cv2.dilate(cat, cv2.getStructuringElement(cv2.MORPH_ELLIPSE, (81, 81))).astype(bool)
    raw = (d > 14).astype(np.uint8)
    ys, xs = np.nonzero(cat)
    print(f"cat (SAM): {int(cat.sum())} px, box x {xs.min()}-{xs.max()} y {ys.min()}-{ys.max()}; contact shadow {int(shadow.sum())} px; "
          f"changed elsewhere (d>14, not taken): {int((raw & ~near).sum())}")
    Image.fromarray(cat * 255).save(A / "comma_cat_mask.png")
    # her own box in plate px (the game measures how near a child is from her middle, not from the frame's corner)
    k = (BOX[2] - BOX[0]) / OUT_W
    fj = json.loads((A / "comma_frame.json").read_text())
    fj["cat_box_plate_px"] = [round(BOX[0] + xs.min() * k, 1), round(BOX[1] + ys.min() * k, 1), round(BOX[0] + xs.max() * k, 1), round(BOX[1] + ys.max() * k, 1)]
    (A / "comma_frame.json").write_text(json.dumps(fj))
    print("cat box (plate px):", fj["cat_box_plate_px"])
    cat = np.maximum(cat, shadow)
    soft = np.clip(cv2.GaussianBlur(cv2.dilate(cat, np.ones((5, 5), np.uint8)).astype(np.float32), (0, 0), 2.0), 0, 1)[..., None]
    frame = (Pw.astype(np.float32) * soft + inp.astype(np.float32) * (1 - soft)).astype(np.uint8)
    Image.fromarray(frame).save(A / "comma_frame.png")
    # her silhouette in plate px (flipbook.py's actor reach)
    x0, y0, x1, y1 = BOX
    sil = cv2.resize(cat * 255, (x1 - x0, y1 - y0), interpolation=cv2.INTER_AREA)
    Image.fromarray(np.dstack([np.full_like(sil, 255)] * 3 + [sil])).save(ROOT / "ArtDirection/hero_frame/S_comma.png")
    print("wrote comma_frame.png, comma_painted_reg.png, ArtDirection/hero_frame/S_comma.png")


if __name__ == "__main__":
    if sys.argv[1] == "input":
        make_input()
    elif sys.argv[1] == "place":
        place(sys.argv[2])
