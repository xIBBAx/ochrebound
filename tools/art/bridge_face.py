"""The bridge the children walk on, one arcade from end to end (2 Dec 2026; owner: "the bridge especially should look all
over the same").

What was wrong (measured on L4 as it ships, rows 1250-1974 across all four panels):
  * east of x 7496 (Panels 3 and 4) the walkway's face is one coherent arcade: a double cornice, dressed ashlar, voussoir
    arches every ~700 px with clean openings (the far land shows through them), ivy falling from the cornice;
  * west of it (Panels 1 and 2) the face changed style every few metres: rubble stone and pilasters, arches of four
    sizes, openings keyed out of the paint by colour (ragged holes, half an arch open, the rest a painted haze), and
    at the Panel 2/3 seam the spacing broke and a grey ghost of a removed figure stood on the stone.

The fix: the west face (x 140-7496, the street's west edge to the east arcade, from just above the lower cornice down)
rebuilt from the east's own bays, pier centre to pier centre, in a shuffled order no screen can show twice, stretched
1.7 % to land on the same pier centres, joined on min-error seams inside the piers. The walkway above the cornice is
untouched; ivy hanging over the cornice from above is kept whole on top. Then every opening along the whole bridge is
cleared at its foot (CLEAN), so no arch shows paint that slides with the stone. Normals are rebuilt from the new paint
(hero_frame.normal_map), so the 2D lights read the new stone, not the old pilasters.

    ~/.venvs/ochrebound/bin/python -I tools/art/bridge_face.py [--dry] [--debug DIR]
Writes Panels 1-4 L4.png and L4_n.png in place (pad4.json "done" hashes and the living marks follow). The source bays
lie east of the rebuilt span, so a second run lays the same bays again; it rewrites only resampling noise (about 2 % of
the texels, under 3/255). living_extras.main runs it after seam_seal (apply()).
"""
from __future__ import annotations

import argparse
import hashlib
import json
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hero_frame as hf          # noqa: E402

Image.MAX_IMAGE_PIXELS = None
ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
MARKS = ROOT / "ArtDirection/work/living"
OUTD = ROOT / "ArtDirection/bridge"

XS, XE = 140, 7496             # the rebuilt span: the plate's west edge (under the pad) .. the pier where the east arcade begins
YC = 1626                      # rebuilt from this canvas row down (just above the lower cornice's top edge, 1630-1636)
Y1 = 2174                      # the canvas bottom
FEATHER_TOP = 6
SEAM_M = 60                    # source px of overlap each side of a pier centre
FEATHER = 7
# east bays, pier centre to pier centre (measured: openings at rows 1800-1950), in the order they are laid west to east.
# Ten bays for the span: one ([9208, 9911]) is laid twice, 4 300 px apart (wider than a 21:9 screen, 4 138 px), and
# [7496, 8392], the east arcade's first bay, goes to the far west end, nowhere near its original.
BAYS = [(7496, 8392), (11331, 12022), (9208, 9911), (12681, 13393), (8392, 9208), (12022, 12681), (9911, 10614),
        (13393, 14027), (9208, 9911), (10614, 11331)]
CLEAN = (140, 14560)           # every opening of the bridge: paint left at its foot (white blobs of the lower town on the
CLEAN_ROW = 1880               # bridge's own plane, sliding with the stone) cleared below this row; ivy kept


def sha(p: Path) -> str:
    return hashlib.sha256(p.read_bytes()).hexdigest()


def pad_scale() -> float:
    return json.loads((ART / "pad4.json").read_text()).get("scale", 1.0)


def panels():
    out = [(1, "", 0)]
    for pn in (2, 3, 4):
        pj = ART / f"Panel{pn}/panel{pn}.json"
        if pj.exists():
            out.append((pn, f"Panel{pn}/", json.loads(pj.read_text())["origin_px"][0]))
    return out


def tex(rel: str) -> np.ndarray:
    return np.asarray(Image.open(ART / rel).convert("RGBA")).astype(np.float32) / 255


def band(gx0: int, gx1: int, y0: int, y1: int, ps: float, which=None) -> np.ndarray:
    """Straight-alpha composite of L4's panels over a canvas box (later panels on top), premultiplied Lanczos."""
    out = np.zeros((y1 - y0, gx1 - gx0, 4), np.float32)
    for pn, d, ox in panels():
        if which is not None and pn not in which:
            continue
        t = tex(f"{d}L4.png")
        pm = np.dstack([t[..., :3] * t[..., 3:4], t[..., 3:4]])
        M = np.float32([[ps, 0, (gx0 - ox) * ps], [0, ps, (y0 + 2) * ps]])          # canvas (dst) -> texture (src)
        s = cv2.warpAffine(pm, M, (gx1 - gx0, y1 - y0), flags=cv2.INTER_LANCZOS4 | cv2.WARP_INVERSE_MAP,
                           borderMode=cv2.BORDER_CONSTANT, borderValue=0).clip(0, 1)
        a = s[..., 3:4]
        out[..., :3] = s[..., :3] + out[..., :3] * (1 - a)
        out[..., 3:4] = a + out[..., 3:4] * (1 - a)
    rgb = np.where(out[..., 3:4] > 1e-4, out[..., :3] / np.maximum(out[..., 3:4], 1e-4), 0)
    return np.dstack([rgb.clip(0, 1), out[..., 3:4]])


def seam(A: np.ndarray, B: np.ndarray) -> np.ndarray:
    """Min-error vertical seam through two overlapping strips (same shape); returns per-row column."""
    d = np.abs(cv2.GaussianBlur(A, (0, 0), 1.2) - cv2.GaussianBlur(B, (0, 0), 1.2)).sum(2)
    H, W = d.shape
    acc = d.copy(); back = np.zeros((H, W), np.int8)
    for r in range(1, H):
        prev = np.stack([np.r_[1e9, acc[r - 1, :-1]], acc[r - 1], np.r_[acc[r - 1, 1:], 1e9]])
        k = prev.argmin(0); back[r] = k - 1; acc[r] += prev.min(0)
    path = np.zeros(H, int); j = int(acc[-1, W // 4:3 * W // 4].argmin()) + W // 4
    for r in range(H - 1, -1, -1):
        path[r] = j; j = int(np.clip(j + int(back[r, j]), 0, W - 1))
    return path


def lay(dst: np.ndarray, piece: np.ndarray, x0: int, lo: int, hi: int):
    """Lay piece (starting at dst column x0) over dst; between columns lo..hi (dst) both exist: min-error seam, feathered."""
    W = piece.shape[1]
    xs = np.arange(dst.shape[1])[None, :]
    A = dst[:, lo:hi]; B = piece[:, lo - x0:hi - x0]
    s = seam(A, B) + lo
    w = np.clip((xs - s[:, None] + FEATHER) / (2 * FEATHER), 0, 1)                  # 0 left of the seam .. 1 right of it
    w[:, :lo] = 0
    w[:, x0 + W:] = 0
    full = np.zeros_like(dst); full[:, x0:x0 + W] = piece
    has = np.zeros(dst.shape[:2], bool); has[:, x0:x0 + W] = True
    w = np.where(has & (xs >= hi), 1, w)
    dst[:] = dst * (1 - w[..., None]) + full * w[..., None]
    return s


def ivy_keep(old: np.ndarray, top: int) -> np.ndarray:
    """Old ivy below the cut line that hangs from above it (kept whole on top of the new face)."""
    hsv = cv2.cvtColor((old[..., :3] * 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32)
    h, s, v = hsv[..., 0] * 2, hsv[..., 1] / 255, hsv[..., 2] / 255
    leaf = (h > 48) & (h < 110) & (s > 0.28) & (v > 0.12) & (old[..., 3] > 0.5)
    leaf = cv2.morphologyEx(leaf.astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(leaf, 8)
    keep_ids = [i for i in range(1, n) if st[i, 1] < top + 2 and st[i, 1] + st[i, 3] > top + 6 and st[i, 4] > 150]
    k = np.isin(lab, keep_ids)
    k[:top] = False
    return cv2.GaussianBlur(k.astype(np.float32), (0, 0), 0.8)


def openings(a: np.ndarray, R0: int):
    """Column runs where the bridge is open (transparent over most of rows 1800-1950)."""
    op = (a[1800 - R0:1950 - R0] < 0.3).mean(0) > 0.5
    runs, x, W = [], 0, len(op)
    while x < W:
        if op[x]:
            s0 = x
            while x < W and op[x]: x += 1
            if x - s0 > 50: runs.append((s0, x - 1))
        else: x += 1
    return runs


def clean_feet(img: np.ndarray, gx0: int, R0: int) -> int:
    """Clear what is painted at the foot of each opening (below CLEAN_ROW, inside the jambs), ivy kept."""
    hsv = cv2.cvtColor((img[..., :3] * 255).astype(np.uint8), cv2.COLOR_RGB2HSV).astype(np.float32)
    h, sat = hsv[..., 0] * 2, hsv[..., 1] / 255
    leaf = (h > 48) & (h < 110) & (sat > 0.28)
    n = 0
    for xl, xr in openings(img[..., 3], R0):
        if xl + gx0 < CLEAN[0] or xr + gx0 > CLEAN[1]:
            continue
        sl = (slice(CLEAN_ROW - R0, None), slice(xl + 3, xr - 2))        # to the canvas bottom: the viewfinder can look below row 1974
        hit = (img[sl][..., 3] > 0.02) & ~leaf[sl]
        n += int(hit.sum())
        img[sl][..., 3] = np.where(hit, 0, img[sl][..., 3])
    return n


def compose(ps: float):
    m = SEAM_M
    R0 = YC - 60
    gx0, gx1 = max(0, XS - 140), CLEAN[1] + 40          # the whole bridge: the cleaning pass reaches the east too
    old = band(gx0, gx1, R0, Y1, ps)
    new = old.copy()
    total = sum(e - s for s, e in BAYS)
    k = (XE - XS) / total
    cur = XS
    seams = []
    srcs = band(min(s for s, _ in BAYS) - m - 4, max(e for _, e in BAYS) + m + 4, R0, Y1, ps)
    sx0 = min(s for s, _ in BAYS) - m - 4
    for i, (s, e) in enumerate(BAYS):
        tw = (e - s) * k
        a, b = s - m, e + m                                   # source columns with margins
        piece_w = int(round((b - a) * k))
        Msrc = np.float32([[1 / k, 0, a - sx0], [0, 1, 0]])
        piece = cv2.warpAffine(srcs, Msrc, (piece_w, srcs.shape[0]), flags=cv2.INTER_LANCZOS4 | cv2.WARP_INVERSE_MAP,
                               borderMode=cv2.BORDER_REPLICATE).clip(0, 1)
        x0 = int(round(cur - m * k)) - gx0
        lo, hi = x0, x0 + int(round(2 * m * k))
        seams.append(lay(new, piece, x0, lo, hi) + gx0)
        cur += tw
    # the east end: the original face from XE on, through the last pier
    tail = old[:, XE - m - gx0:].copy()
    x0 = XE - m - gx0
    seams.append(lay(new, tail, x0, x0, x0 + 2 * m) + gx0)
    # top: old above YC, new below (feathered); old hanging ivy kept whole
    rows = np.arange(R0, Y1)[:, None]
    wt = np.clip((rows - YC) / FEATHER_TOP, 0, 1)
    out = old * (1 - wt[..., None]) + new * wt[..., None]
    iv = ivy_keep(old, YC - R0)
    span = np.zeros(out.shape[1], np.float32); span[XS - 70 - gx0:XE + 70 - gx0] = 1
    iv *= span[None, :]
    out = out * (1 - iv[..., None]) + old * iv[..., None]
    clean_feet(out, gx0, R0)
    changed = (np.abs(out - old).max(2) > 1.5 / 255).astype(np.uint8)
    changed = cv2.dilate(changed, np.ones((5, 5), np.uint8)).astype(np.float32)
    return out, old, changed, (gx0, R0), seams, iv


def write(out, changed, org, ps, dry, log, debug):
    gx0, R0 = org
    H, W = out.shape[:2]
    pm = np.dstack([out[..., :3] * out[..., 3:4], out[..., 3:4]])
    nrm = hf.normal_map((out[..., :3] * 255 + 0.5).astype(np.uint8), out[..., 3]).astype(np.float32)
    nv = nrm[..., :3] / 127.5 - 1.0
    for pn, d, ox in panels():
        t = tex(f"{d}L4.png")
        th, tw_ = t.shape[:2]
        tx0, tx1 = max(0, int((gx0 - ox) * ps) - 2), min(tw_, int((gx0 + W - ox) * ps) + 3)
        ty0, ty1 = max(0, int((R0 + 2) * ps) - 2), min(th, int((R0 + H + 2) * ps) + 3)
        if tx0 >= tx1 or ty0 >= ty1:
            continue
        M = np.float32([[1 / ps, 0, tx0 / ps + ox - gx0], [0, 1 / ps, ty0 / ps - 2 - R0]])      # texture (dst) -> canvas (src)
        sz = (tx1 - tx0, ty1 - ty0)
        warp = lambda img, interp=cv2.INTER_LANCZOS4: cv2.warpAffine(img, M, sz, flags=interp | cv2.WARP_INVERSE_MAP,
                                                                      borderMode=cv2.BORDER_CONSTANT, borderValue=0)
        w = warp(changed, cv2.INTER_LINEAR).clip(0, 1)
        if w.max() < 0.01:
            continue
        p = warp(pm).clip(0, 1)
        al = p[..., 3]
        rgb = np.where(al[..., None] > 1e-4, p[..., :3] / np.maximum(al[..., None], 1e-4), 0).clip(0, 1)
        reg = t[ty0:ty1, tx0:tx1]
        # the panel's own coverage at each column (its seam feathers), read on the stone under the cornice
        cov_rows = slice(max(0, int((1690 + 2) * ps) - ty0), max(1, int((1730 + 2) * ps) - ty0))
        cov = reg[cov_rows, :, 3].max(0) if reg[cov_rows].size else np.ones(reg.shape[1])
        a_new = al * cov[None, :]
        newreg = np.dstack([rgb, a_new])
        reg2 = reg * (1 - w[..., None]) + newreg * w[..., None]
        t2 = t.copy(); t2[ty0:ty1, tx0:tx1] = reg2
        # normals
        tn = np.asarray(Image.open(ART / f"{d}L4_n.png").convert("RGBA")).astype(np.float32)
        nvw = np.dstack([warp(np.ascontiguousarray(nv[..., c])) for c in range(3)])
        nvw /= np.maximum(np.linalg.norm(nvw, axis=2, keepdims=True), 1e-6)
        nrgb = (nvw + 1.0) * 127.5
        nreg = tn[ty0:ty1, tx0:tx1]
        nnew = np.dstack([nrgb, a_new * 255])
        tn2 = tn.copy(); tn2[ty0:ty1, tx0:tx1] = nreg * (1 - w[..., None]) + nnew * w[..., None]
        moved = float((np.abs(reg2 - reg).max(2) > 2 / 255).sum())
        print(f"Panel {pn} L4: {moved:.0f} texels rebuilt")
        if debug:
            v = reg2[..., :3] * reg2[..., 3:4] + np.float32([1, 0, 1]) * (1 - reg2[..., 3:4])
            Image.fromarray((v * 255).astype(np.uint8)).save(debug / f"panel{pn}_L4.png")
        if dry or moved < 1:
            continue
        save(f"{d}L4.png", t2, log)
        save(f"{d}L4_n.png", tn2 / 255, log)


def save(rel: str, a: np.ndarray, log: list):
    p = ART / rel
    before = sha(p)
    Image.fromarray((np.clip(a, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(p, compress_level=6)
    after = sha(p)
    side = json.loads((ART / "pad4.json").read_text())
    if rel in side.get("files", {}) and side["files"][rel]["done"] == before:
        side["files"][rel]["done"] = after
        (ART / "pad4.json").write_text(json.dumps(side, indent=1))
    mark = MARKS / f"{p.parent.name}_{p.name}.written"
    if mark.exists() and mark.read_text() == before:
        mark.write_text(after)
    log.append({"file": rel, "before": before, "after": after})


def apply(dry: bool = False, debug: Path | None = None) -> int:
    ps = pad_scale()
    out, old, changed, org, seams, iv = compose(ps)
    log: list = []
    write(out, changed, org, ps, dry, log, debug)
    if not dry:
        OUTD.mkdir(parents=True, exist_ok=True)
        (OUTD / "bridge_face_log.json").write_text(json.dumps({"span": [XS, XE], "row": YC, "bays": BAYS, "files": log}, indent=1))
    return len(log)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry", action="store_true")
    ap.add_argument("--debug", type=Path)
    args = ap.parse_args()
    if args.debug:
        args.debug.mkdir(parents=True, exist_ok=True)
    ps = pad_scale()
    out, old, changed, org, seams, iv = compose(ps)
    print("seams (min..max x per junction):", [(int(s.min()), int(s.max())) for s in seams])
    if args.debug:
        sh = lambda x: (x[..., :3] * x[..., 3:4] + np.float32([1, 0, 1]) * (1 - x[..., 3:4]))
        both = np.concatenate([sh(old), sh(out)], 0)
        Image.fromarray((both * 255).astype(np.uint8)).save(args.debug / "face_before_after.png")
        Image.fromarray((iv * 255).astype(np.uint8)).save(args.debug / "ivy_kept.png")
    log: list = []
    write(out, changed, org, ps, args.dry, log, args.debug)
    if not args.dry:
        OUTD.mkdir(parents=True, exist_ok=True)
        (OUTD / "bridge_face_log.json").write_text(json.dumps({"span": [XS, XE], "row": YC, "bays": BAYS, "files": log}, indent=1))
    print(len(log), "file(s) written")


if __name__ == "__main__":
    main()
