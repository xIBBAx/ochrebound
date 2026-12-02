"""The King's and the Queen's lower robes, seen through the aqueduct's arches, painted solid (owner, 27 Nov 2026: "his
lower robe/legs behind and through the aqueduct arches look glitchy, semi-transparent/ghosted, and misaligned ... must
remain 100% solid and opaque everywhere he is visible").

Why it is painted, not carried from the clips: Flow drew both robes fading into the valley's haze below the parapet, and
so did the key paintings Flow started from (the mountains show through the Queen's gown); every frame-based fix
(column carry, arch remap) stretches that haze into streaks. The robe below the parapet moves very little in any loop
(they lean and gesture above the deck), so it is one still painting per giant, laid behind the game's own arches; the
parapet's solid stone band hides the join with the moving body above.

    ~/.venvs/ochrebound/bin/python -I tools/art/giant_robes.py make G1          # ArtDirection/giants/G1_robe_input.png
    ~/.venvs/ochrebound/bin/python -I tools/art/giant_robes.py place G1 PAINTING.png

make: the game's far view at the giant's spot (as giants.py sees it, the planes as they ship now) with his upper body
      as it ships (the rest drawing), and the robe's place inside the game's arch openings shown flat grey: from the
      robe's width right under the arches (the key matte) straight down to the lower tier, only where the game shows
      open air (never on stone). Cropped round him.
place: ChatGPT's painting is registered back onto the input (SIFT on everything outside the grey, similarity), its tone
      fitted on the stone and sky round the grey, and inside the grey it becomes the robe: G?_robe.png, RGBA in the
      giant's view px (1600 x 900), alpha = the grey area (feathered 1 px, never over stone). giants.video() lays it
      under every frame below the parapet.
"""
from __future__ import annotations

import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "qa"))
import giants as gi  # noqa: E402

ROOT = Path("/mnt/d/ochrebound")
G = ROOT / "ArtDirection/giants"
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
GREY = np.float32([128, 128, 128])
FULL_ARCH = {"G1"}       # giants whose robe fills the whole arch openings it stands behind (see parts())


def parts(name):
    """The view, its stone masks and the robe area (all in view px)."""
    inp = np.asarray(Image.open(G / f"{name}_view_now.png").convert("RGB"))
    IH, IW = inp.shape[:2]
    always, band = gi.aqueduct_depth(inp, f"{name}_game")
    stone = (always + band) > 0.5
    pj = json.loads((G / f"{name}_pair.json").read_text())
    K = np.load(G / f"{name}_key_matte.npy").astype(np.float32)
    Kw = cv2.warpAffine(K, np.float32(pj["to_input"]["M"]), (IW, IH)) > 0.5
    deck_rows = np.nonzero(stone.any(1))[0]
    deck_y = int(deck_rows.min())
    # the lower tier's top, per column: the first row below the arcade where solid stone runs on for 25 rows (under him
    # the lower tier has arches of its own, so stone never runs unbroken to the view's foot)
    low = np.full(IW, IH, np.float32)
    st = stone.astype(np.int32); cs = np.vstack([np.zeros((1, IW), np.int32), np.cumsum(st, 0)])
    for x in range(IW):
        run = cs[26:, x] - cs[1:-25, x]                   # rows r..r+24 all stone -> run[r] == 25
        cand = np.nonzero(run[deck_y + 90:] >= 25)[0]
        if len(cand):
            low[x] = deck_y + 90 + cand[0]
    import scipy.ndimage as nd
    low = nd.median_filter(low, size=41, mode="nearest")
    # the arcade's openings: open air below the deck's stone band, above the lower tier
    rows = np.arange(IH)[:, None]
    opening = ~stone & (rows > deck_y + 20) & (rows < low[None, :] - 1)
    # only the arches' real openings: open air that reaches down to the lower tier (a gap the stone mask leaves in the
    # parapet's face is not an opening)
    n, lb, stt, _ = cv2.connectedComponentsWithStats(opening.astype(np.uint8), 4)
    okc = [i for i in range(1, n) if stt[i, 3] > 120 and stt[i, 1] + stt[i, 3] >= np.median(low) - 25]
    opening = np.isin(lb, okc)
    # the robe's width under the arches: the key matte's columns in the first 60 rows of open arcade, per row the span,
    # carried straight down (a long robe falls plumb), slightly flared toward the hem
    gx = np.nonzero(Kw.any(0))[0]
    top_rows = [r for r in range(deck_y + 20, IH) if (opening[r] & Kw[r]).sum() > 8][:60]
    spans = [np.nonzero(Kw[r] & opening[r])[0] for r in top_rows]
    spans = [s for s in spans if len(s)]
    x0 = int(np.median([s.min() for s in spans])); x1 = int(np.median([s.max() for s in spans]))
    r_top = top_rows[0]
    robe = np.zeros((IH, IW), bool)
    lo_med = int(np.median(low[x0:x1 + 1]))
    for r in range(r_top, lo_med + 4):
        t = (r - r_top) / max(1, lo_med - r_top)
        fl = int(round(10 * t))                     # a little flare at the hem
        robe[r, max(0, x0 - fl):min(IW, x1 + fl + 1)] = True
    robe &= opening
    if name in FULL_ARCH:
        # (2 Dec 2026, owner: the far aqueduct "should look all over the same") a robe as wide as his waist left a strip of
        # sky between the cloth and each pier, so the King's robe read as two hanging banners. A long royal robe flares to
        # his arms' span at the hem: it fills every arch it stands behind, pier to pier, arch top to the lower tier (the
        # stone mask still decides what hides him)
        win = ~stone & (rows > deck_y + 20) & (rows < lo_med + 4)
        n2, lb2, _, _ = cv2.connectedComponentsWithStats(win.astype(np.uint8), 4)
        ids = np.unique(lb2[robe & win]); ids = ids[ids > 0]
        robe = np.isin(lb2, ids)
        opening = opening | robe
    np.save(G / f"{name}_robe_open.npy", opening)        # giants.video(): the clip's own arcade is cleared here
    return inp, stone, robe, deck_y, (x0, x1), int(gx.min()), int(gx.max()), lo_med


def make(name):
    inp, stone, robe, deck_y, (x0, x1), gx0, gx1, lo = parts(name)
    IH, IW = inp.shape[:2]
    vj = json.loads((ART / f"giant_{name}" / f"giant_{name}_video.json").read_text())
    rest = np.asarray(Image.open(ART / f"giant_{name}" / "rest.png").convert("RGBA")).astype(np.float32) / 255
    wp, hp, w_, h_ = vj["tex"]; bx, by, bw, bh = vj["box"]
    r = cv2.resize(rest[hp - h_:, :w_], (bw, bh), interpolation=cv2.INTER_AREA)
    comp = inp.astype(np.float32) / 255
    ys0, xs0 = max(0, by), max(0, bx)
    sub = r[ys0 - by:min(bh, IH - by), xs0 - bx:min(bw, IW - bx)]
    a = np.where(sub[..., 3:4] > 0.5, sub[..., 3:4], 0)    # solid paint only: the bled colour round him stays out
    rows = np.arange(ys0, ys0 + sub.shape[0])[:, None, None]
    a = a * (rows < deck_y + 20)                    # his body above the arcade only; below it is what we ask for
    comp[ys0:ys0 + sub.shape[0], xs0:xs0 + sub.shape[1]] = sub[..., :3] * a + comp[ys0:ys0 + sub.shape[0], xs0:xs0 + sub.shape[1]] * (1 - a)
    comp[robe] = GREY / 255
    # crop round him: from well above the parapet to below the lower tier
    cx0, cx1 = max(0, min(gx0, x0) - 160), min(IW, max(gx1, x1) + 160)
    cy0, cy1 = max(0, deck_y - 330), min(IH, lo + 80)
    out = (np.clip(comp[cy0:cy1, cx0:cx1], 0, 1) * 255 + 0.5).astype(np.uint8)
    body = np.zeros((IH, IW), bool)
    body[ys0:ys0 + sub.shape[0], xs0:xs0 + sub.shape[1]] = a[..., 0] > 0.9
    np.save(G / f"{name}_robe_body.npy", body[cy0:cy1, cx0:cx1])
    Image.fromarray(out).save(G / f"{name}_robe_input.png")
    np.save(G / f"{name}_robe_mask.npy", robe)
    (G / f"{name}_robe_input.json").write_text(json.dumps({"crop": [cx0, cy0, cx1, cy1], "deck_y": deck_y, "robe_x": [x0, x1], "lower_deck": lo}))
    print(name, "input", out.shape, "crop", (cx0, cy0, cx1, cy1), "deck", deck_y, "robe cols", (x0, x1), "lower deck", lo, "grey px", int(robe.sum()))


def place(name, painting):
    j = json.loads((G / f"{name}_robe_input.json").read_text())
    cx0, cy0, cx1, cy1 = j["crop"]
    src = np.asarray(Image.open(G / f"{name}_robe_input.png").convert("RGB"))
    robe = np.load(G / f"{name}_robe_mask.npy")
    P = np.asarray(Image.open(painting).convert("RGB"))
    h, w = src.shape[:2]
    rm = robe[cy0:cy1, cx0:cx1]
    keep = ~cv2.dilate(rm.astype(np.uint8), np.ones((31, 31), np.uint8)).astype(bool)
    sift = cv2.SIFT_create(nfeatures=6000)
    ka, da = sift.detectAndCompute(cv2.cvtColor(src, cv2.COLOR_RGB2GRAY), keep.astype(np.uint8) * 255)
    kb, db = sift.detectAndCompute(cv2.cvtColor(P, cv2.COLOR_RGB2GRAY), None)
    mm = [m for m, n in cv2.BFMatcher().knnMatch(db, da, k=2) if m.distance < 0.75 * n.distance]
    pb = np.float32([kb[m.queryIdx].pt for m in mm]); pa = np.float32([ka[m.trainIdx].pt for m in mm])
    M, inl = cv2.estimateAffine2D(pb, pa, method=cv2.RANSAC, ransacReprojThreshold=2.5)      # ChatGPT may reframe (4:5)
    sc = float(np.hypot(M[0, 0], M[1, 0])); ang = float(np.degrees(np.arctan2(M[1, 0], M[0, 0])))
    print(name, "SIFT", int(inl.sum()), "/", len(mm), "scale %.4f rot %.2f t (%.1f, %.1f)" % (sc, ang, M[0, 2], M[1, 2]))
    Pw = cv2.warpAffine(P.astype(np.float32), M, (w, h), flags=cv2.INTER_LANCZOS4, borderMode=cv2.BORDER_REPLICATE)
    # tone: ChatGPT repaints the whole picture more saturated; a per-channel quantile map from its paint to the
    # game's, fitted on his upper body (the robe, gold and fur the new cloth must match, as the game draws them)
    A_ = src.astype(np.float32)
    body = np.load(G / f"{name}_robe_body.npy")
    body = cv2.erode(body.astype(np.uint8), np.ones((7, 7), np.uint8)).astype(bool)   # his upper body, edges left out
    fitm = body & keep & (Pw.min(2) > 0)
    qs = np.linspace(0, 100, 101)
    col = np.zeros_like(Pw)
    for c in range(3):
        xq = np.percentile(Pw[..., c][fitm], qs); yq = np.percentile(A_[..., c][fitm], qs)
        xq = np.maximum.accumulate(xq + np.arange(101) * 1e-4)
        col[..., c] = np.interp(Pw[..., c], xq, yq)
    ring = cv2.dilate(rm.astype(np.uint8), np.ones((41, 41), np.uint8)).astype(bool) & keep
    res = np.abs(col[ring] - A_[ring]).mean()
    print("quantile tone map fitted on his upper body (%d px); residual there %.1f (raw %.1f)" % (
        int(fitm.sum()), np.abs(col[fitm] - A_[fitm]).mean(), np.abs(Pw[fitm] - A_[fitm]).mean()))
    # the robe: the grey area, never over stone, feathered 1 px; its colour the repaint
    IH, IW = robe.shape
    a = np.zeros((IH, IW), np.float32)
    a[cy0:cy1, cx0:cx1] = cv2.GaussianBlur(rm.astype(np.float32), (0, 0), 0.7)
    a = np.clip(a * 1.2, 0, 1) * robe.astype(np.float32).clip(0, 1) + cv2.GaussianBlur(robe.astype(np.float32), (0, 0), 0.7) * (1 - robe)
    stone = np.zeros_like(a, bool)
    always, band = gi.aqueduct_depth(np.asarray(Image.open(G / f"{name}_view_now.png").convert("RGB")), f"{name}_game")
    a = a * (1 - np.clip(always + band, 0, 1))
    rgb = np.zeros((IH, IW, 3), np.float32)
    rgb[cy0:cy1, cx0:cx1] = np.clip(col, 0, 255)
    rgb = gi._bleed(rgb / 255, a, 0.5)
    out = np.dstack([rgb, a])
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(G / f"{name}_robe.png")
    # check: the view with the robe laid in, beside ChatGPT's own, cropped
    view = np.asarray(Image.open(G / f"{name}_view_now.png").convert("RGB")).astype(np.float32) / 255
    comp = rgb * a[..., None] + view * (1 - a[..., None])
    comp_c = comp[cy0:cy1, cx0:cx1].copy()
    comp_c[body] = src[body] / 255.0                     # his upper body as it ships, for the comparison
    chk = np.concatenate([(comp_c * 255).astype(np.uint8), Pw.clip(0, 255).astype(np.uint8)], 1)
    Image.fromarray(chk).save(G / f"{name}_robe_check.jpg", quality=90)
    print("robe px solid", int((a > 0.5).sum()), "->", G / f"{name}_robe.png")


if __name__ == "__main__":
    {"make": lambda: make(sys.argv[2]), "place": lambda: place(sys.argv[2], sys.argv[3])}[sys.argv[1]]()
