"""Seal the joins between the painted panels of one plane, so nothing behind can show through them.

Each plane of the Old Quarter is three panels side by side (Panel 1, 2, 3), the later one drawn over the earlier.
pad4.py resamples every panel by 16/17 on its own, so a join that met hard-edged on the canvas leaves both alpha
edges soft (and a Lanczos ring): at the shared pixel each panel holds ~0.5, the pair covers ~0.75, and the GPU's
bilinear filter and the smaller mips (the editor's Game view, 1080p) widen it further. The slower plane behind
then shows through a hairline that slides with parallax as the children walk: a tear along the join (owner,
24 Nov 2026: "when walking ahead the background environment is getting torn"). Measured on the street plane
before this step: 82-94 % cover along the bridge rows of the Panel 1 | Panel 2 join.

Rule: in every row where the earlier panel is solid on the left of the join and the pair never opens (cover
>= 0.5) up to where the later panel is solid, the later panel takes the pair's own composite colour (what the
game already shows there) at full alpha, starting MARGIN texels inside the earlier panel's solid paint. The view
does not change by a single value; the join simply cannot be seen through at any mip level. Rows with a real
opening (an arch, the sky, the gaps in foliage) are left alone. Normal maps follow the same weights.

    ~/.venvs/ochrebound/bin/python -I tools/art/seam_seal.py [--check]

Runs after pad4.apply (living_extras.main calls it last) and records the new hashes in pad4.json, so pad4.undo
still restores the painted-size originals on the next pipeline run (the seal is then made again).
"""
from __future__ import annotations

import hashlib
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
MARKS = ROOT / "ArtDirection/work/living"
MARGIN = 24          # texels inside the earlier panel's solid paint where the later panel already stands opaque
REACH = 200          # how far left of the later panel's solid paint a join may start (texels)


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def panels():
    out = {1: (ART, 0)}
    for n in (2, 3, 4, 5):
        j = ART / f"Panel{n}/panel{n}.json"
        if not j.exists():
            break
        out[n] = (ART / f"Panel{n}", json.loads(j.read_text())["origin_px"][0])
    return out


def shift_rows(a, d, w=None):
    """a sampled at column c + d (fractional, linear) for c in 0..w (default: a's own width; a wider later panel, e.g.
    Panel 4's 8192 texels, needs its own), premultiplied for colour; outside -> transparent."""
    H, W, C = a.shape
    x = np.arange(W if w is None else w) + d
    x0 = np.floor(x).astype(int); t = (x - x0)[None, :, None]
    def col(i):
        ok = (i >= 0) & (i < W)
        v = a[:, np.clip(i, 0, W - 1)].copy(); v[:, ~ok] = 0
        return v
    return col(x0) * (1 - t) + col(x0 + 1) * t


def seal_pair(k, pa, pb, check=False):
    (da, oa), (db, ob) = pa, pb
    fa, fb = da / f"{k}.png", db / f"{k}.png"
    if not (fa.exists() and fb.exists()):
        return None
    side = json.loads((ART / "pad4.json").read_text())
    ps = side.get("scale", 1.0)
    A = np.asarray(Image.open(fa).convert("RGBA")).astype(np.float32) / 255
    B = np.asarray(Image.open(fb).convert("RGBA")).astype(np.float32) / 255
    if A[..., 3].max() == 0 or B[..., 3].max() == 0 or A.shape[0] != B.shape[0]:
        return None
    d = (ob - oa) * ps                                    # B's column c sits over A's column c + d
    Apm = A.copy(); Apm[..., :3] *= Apm[..., 3:4]
    As = shift_rows(Apm, d, B.shape[1])                   # A seen in B's columns, premultiplied
    aA, aB = As[..., 3], B[..., 3]
    cov = aB + aA * (1 - aB)
    H, W = aB.shape
    rows, holes_before, holes_after, texels = 0, 0, 0, 0
    newB = B.copy()
    na = fa.with_name(f"{k}_n.png"); nb = fb.with_name(f"{k}_n.png")
    NA = shift_rows(np.asarray(Image.open(na).convert("RGBA")).astype(np.float32) / 255, d, B.shape[1]) if na.exists() else None
    NB = np.asarray(Image.open(nb).convert("RGBA")).astype(np.float32) / 255 if nb.exists() else None
    newNB = NB.copy() if NB is not None else None
    for r in range(H):
        solidB = aB[r] >= 0.99
        if not solidB.any():
            continue
        # where B's solid paint begins, running 8 texels without a break
        run = np.convolve(solidB.astype(np.int32), np.ones(8, np.int32), "valid") == 8
        if not run.any():
            continue
        s2 = int(np.argmax(run))
        lo = max(0, s2 - REACH)
        solidA = aA[r, lo:s2 + 1] >= 0.99
        if not solidA.any():
            continue
        # the earlier panel's last solid texel before s2 that has 8 solid texels behind it
        okA = np.convolve(solidA.astype(np.int32), np.ones(8, np.int32), "full")[:len(solidA)] == 8
        if not okA.any():
            continue
        e = lo + int(np.nonzero(okA)[0].max())
        if (cov[r, e:s2 + 1] < 0.5).any():                  # a real opening between: an arch, sky, a gap in leaves
            continue
        c0 = max(0, e - MARGIN)
        seg = slice(c0, s2 + 1)
        holes_before += int((cov[r, seg] < 0.995).sum())
        pm = B[r, seg, :3] * aB[r, seg, None] + As[r, seg, :3] * (1 - aB[r, seg, None])
        cv = np.maximum(cov[r, seg, None], 1e-4)
        newB[r, seg, :3] = np.clip(pm / cv, 0, 1); newB[r, seg, 3] = 1.0
        if NB is not None and NA is not None:
            wB = (aB[r, seg] / cv[:, 0])[:, None]
            nvec = (NB[r, seg, :3] * 2 - 1) * wB + (NA[r, seg, :3] * 2 - 1) * (1 - wB)
            nvec /= np.maximum(np.linalg.norm(nvec, axis=1, keepdims=True), 1e-6)
            newNB[r, seg, :3] = (nvec + 1) / 2
            newNB[r, seg, 3] = 1.0
        rows += 1; texels += s2 + 1 - c0
    res = {"plane": k, "rows": rows, "texels": texels, "see_through_before": holes_before}
    if check or rows == 0:
        return res
    before_b = sha(fb)
    Image.fromarray((np.clip(newB, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(fb, compress_level=6)
    if NB is not None and newNB is not None:
        before_n = sha(nb)
        Image.fromarray((np.clip(newNB, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(nb, compress_level=6)
    # pad4 keeps recognising the file as its own (undo restores the painted-size original; the seal is redone after)
    for p, before in [(fb, before_b)] + ([(nb, before_n)] if NB is not None else []):
        rel = str(p.relative_to(ART))
        if rel in side.get("files", {}) and side["files"][rel]["done"] == before:
            side["files"][rel]["done"] = sha(p)
        mark = MARKS / f"{p.parent.name}_{p.name}.written"
        if mark.exists() and mark.read_text() == before:
            mark.write_text(sha(p))
    (ART / "pad4.json").write_text(json.dumps(side, indent=1))
    A2 = np.asarray(Image.open(fb).convert("RGBA")).astype(np.float32)[..., 3] / 255
    res["see_through_after"] = int(((A2 + aA * (1 - A2)) < 0.995).sum() - ((cov < 0.995).sum() - holes_before))
    return res


def main(check=False):
    P = panels()
    out = []
    for k in ("L0", "L1", "L2", "L3", "L4"):
        for a, b in [(1, 2), (2, 3), (3, 4), (4, 5)]:
            if a in P and b in P:
                r = seal_pair(k, P[a], P[b], check)
                if r:
                    r["pair"] = f"P{a}|P{b}"
                    out.append(r)
                    print(f"seam_seal {k} P{a}|P{b}: {r['rows']} rows sealed, {r['texels']} texels, "
                          f"see-through texels in them before {r['see_through_before']}"
                          + (f", after {r['see_through_after']}" if 'see_through_after' in r else " (check only)"))
    return out


if __name__ == "__main__":
    main("--check" in sys.argv)
