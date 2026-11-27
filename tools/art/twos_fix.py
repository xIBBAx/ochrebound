"""Stalls inside a clip's motion, repaired (27 Nov 2026, the owner: "the giants and the background characters jitter
when they move").

A Flow clip is 24 fps, but some stretches of a few were made "on twos": each pose held for two frames, then a jump to
the next (the King's laugh: 29 % of its moving steps; the carpenter's second loop: 12 %). Mixed in with the 24 fps
motion round it, that stop-go cadence reads as judder however smoothly the game plays it. Every frame that only
repeats the pose before it, between two frames that move, is replaced by the true midpoint of its neighbours: optical
flow (DIS) both ways, each neighbour warped half way, colour and coverage moved by the same flow, the two blended by how
well each half agrees (occlusions). Every pose the clip made stays exactly as it was; only the held copies change.

    ~/.venvs/ochrebound/bin/python -I tools/art/twos_fix.py video PATH.mp4 [--check]      # a packed giant clip
    ~/.venvs/ochrebound/bin/python -I tools/art/twos_fix.py book BOOKDIR CLIPKEY [--check] # an in-place flipbook clip

A stall: the change from frame t to t+1 is under 0.4x the smaller of its neighbours' changes, inside moving stretches
(the clip's own rests, where nothing moves, are left alone). Videos are decoded and re-encoded with giants.py's exact
settings (BT.709 both ways, libx264 crf 12, tune animation).
"""
from __future__ import annotations

import json
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
ENC = ["-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p", "-c:v", "libx264", "-preset", "slow", "-crf", "12",
       "-tune", "animation", "-profile:v", "high", "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709",
       "-color_trc", "bt709", "-color_range", "tv", "-movflags", "+faststart", "-an"]


def stalls(steps):
    m = np.asarray(steps, np.float64)
    med = np.median(m) if len(m) else 0.0
    trend = np.convolve(m, np.ones(5) / 5, mode="same")
    moving = trend > 0.5 * med
    return [t for t in range(1, len(m) - 1) if moving[t] and m[t] < 0.4 * min(m[t - 1], m[t + 1])]


def _flow(a, b):
    dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_ULTRAFAST)
    dis.setFinestScale(0); dis.setPatchSize(8); dis.setPatchStride(3); dis.setGradientDescentIterations(25)
    dis.setVariationalRefinementIterations(5)
    return dis.calc(a, b, None)


def midpoint(A, B):
    """A, B: float32 HxWx4 (rgb, coverage), straight colour. The frame halfway between them."""
    H, W = A.shape[:2]
    def lum(X):
        pre = X[..., :3] * X[..., 3:4] + 0.5 * (1 - X[..., 3:4])        # composited over grey: edges carry the motion
        return np.clip(cv2.cvtColor(pre, cv2.COLOR_RGB2GRAY) * 255, 0, 255).astype(np.uint8)
    la, lb = lum(A), lum(B)
    fab, fba = _flow(la, lb), _flow(lb, la)
    gx, gy = np.meshgrid(np.arange(W, dtype=np.float32), np.arange(H, dtype=np.float32))
    def warp(X, f, s):
        return cv2.remap(X, gx + s * f[..., 0], gy + s * f[..., 1], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    # the midpoint's pixel x came from A at x + 0.5*F_ba(x) and from B at x + 0.5*F_ab(x) (smooth-flow approximation)
    Ma = warp(np.dstack([A[..., :3] * A[..., 3:4], A[..., 3:4]]), fba, 0.5)
    Mb = warp(np.dstack([B[..., :3] * B[..., 3:4], B[..., 3:4]]), fab, 0.5)
    # agreement: a pixel each half sees well (forward-backward consistent) counts more
    def fb_err(f1, f2):
        f2w = cv2.remap(f2, gx + f1[..., 0], gy + f1[..., 1], cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        return np.hypot(*(f1 + f2w).transpose(2, 0, 1))
    ea = warp(fb_err(fba, fab)[..., None], fba, 0.5)[..., 0] if False else cv2.remap(fb_err(fba, fab), gx + 0.5 * fba[..., 0], gy + 0.5 * fba[..., 1], cv2.INTER_LINEAR)
    eb = cv2.remap(fb_err(fab, fba), gx + 0.5 * fab[..., 0], gy + 0.5 * fab[..., 1], cv2.INTER_LINEAR)
    wa = 1.0 / (1.0 + ea * ea); wb = 1.0 / (1.0 + eb * eb)
    w = (wa / np.maximum(wa + wb, 1e-6))[..., None]
    M = Ma * w + Mb * (1 - w)
    cov = np.clip(M[..., 3:4], 0, 1)
    rgb = np.where(cov > 1e-4, M[..., :3] / np.maximum(cov, 1e-4), 0.5 * (A[..., :3] + B[..., :3]))
    return np.dstack([np.clip(rgb, 0, 1), cov]).astype(np.float32)


def fix_video(path, check=False):
    path = Path(path)
    tmp = Path(tempfile.mkdtemp(prefix="twos_"))
    try:
        subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-vf", "scale=in_color_matrix=bt709:in_range=tv,format=rgb24",
                        str(tmp / "%04d.png")], check=True)
        files = sorted(tmp.glob("*.png"))
        fr = [np.asarray(Image.open(f).convert("RGB")).astype(np.float32) / 255 for f in files]
        H = fr[0].shape[0] // 2
        col = [f[:H] for f in fr]; cov = [f[H:, :, 1:2] for f in fr]
        fig = (np.stack([c[..., 0] for c in cov]) > 0.5).any(0)
        g = [cv2.cvtColor(c, cv2.COLOR_RGB2GRAY) * 255 for c in col]
        steps = [np.abs(g[i + 1] - g[i])[fig].mean() for i in range(len(g) - 1)]
        st = stalls(steps)
        print(f"{path.name}: {len(fr)} frames, {len(st)} stalls at {st}")
        if check or not st:
            return st
        for t in st:                                   # frame t+1 repeats frame t: it becomes the midpoint of t and t+2
            A = np.dstack([col[t], cov[t]]); B = np.dstack([col[t + 2], cov[t + 2]])
            M = midpoint(A, B)
            packed = np.concatenate([M[..., :3], np.repeat(M[..., 3:4], 3, 2)], 0)
            Image.fromarray((np.clip(packed, 0, 1) * 255 + 0.5).astype(np.uint8)).save(files[t + 1])
        out = tmp / "out.mp4"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(tmp / "%04d.png")] + ENC + [str(out)], check=True)
        bk = ROOT / "ArtDirection/giants/pre_twos" / path.name       # outside StreamingAssets (it would ship)
        bk.parent.mkdir(parents=True, exist_ok=True)
        if not bk.exists():
            shutil.copy(path, bk)
        shutil.copy(out, path)
        print(f"{path.name}: {len(st)} held frames replaced by their neighbours' midpoints (original: {bk})")
        return st
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def fix_book(book, key, check=False):
    """An in-place v2 book clip (tools/art/flipbook.py v2), as HeroFrameBuilder.Flip2 reads it: loops[key] holds the
    files, offsets (box px, x scale = the drawing's px, float) and sizes (padded w, padded h, drawn w, drawn h); a drawing
    sits at its padded image's bottom-left, its top-left at round(offset * scale) in the scaled box."""
    import hashlib
    book = Path(book)
    jp = book / f"{book.name}.json"
    j = json.loads(jp.read_text())
    sc = j.get("scale", 1.0)
    lp = next(l for l in j["loops"] if l["key"] == key)
    files, offs, sizes = lp["files"], lp["offsets"], lp["sizes"]
    n = len(files)
    bw, bh = int(round(j["size_px"][0] * sc)) + 8, int(round(j["size_px"][1] * sc)) + 8
    def canvas(i):
        im = np.asarray(Image.open(book / files[i]).convert("RGBA")).astype(np.float32) / 255
        wp, hp, w, h = sizes[4 * i:4 * i + 4]
        ox, oy = int(round(offs[2 * i] * sc)), int(round(offs[2 * i + 1] * sc))
        cv = np.zeros((bh, bw, 4), np.float32)
        cv[oy:oy + h, ox:ox + w] = im[hp - h:hp, 0:w]
        return cv
    cvs = [canvas(i) for i in range(n)]
    fig = (np.stack([c_[..., 3] for c_ in cvs]) > 0.3).any(0)
    lum = [c_[..., :3].mean(-1) * c_[..., 3] * 255 for c_ in cvs]
    steps = [np.abs(lum[i + 1] - lum[i])[fig].mean() for i in range(n - 1)]
    st = stalls(steps)
    print(f"{book.name}/{key}: {n} frames, {len(st)} stalls at {st}")
    if check or not st:
        return st
    bk = ROOT / "ArtDirection/flipbooks_pre_twos" / book.name
    bk.mkdir(parents=True, exist_ok=True)
    if not (bk / jp.name).exists():
        shutil.copy(jp, bk / jp.name)
    ink_p = book / "ink.json"
    ink = json.loads(ink_p.read_text()) if ink_p.exists() else None
    clip = j.get("clips", {}).get(key)
    for t in st:
        M = midpoint(cvs[t], cvs[t + 2])
        ys, xs = np.nonzero(M[..., 3] > 1.0 / 255)
        x0, y0, x1, y1 = int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1
        w, h = x1 - x0, y1 - y0
        wp, hp = int(np.ceil(w / 4) * 4), int(np.ceil(h / 4) * 4)
        img = np.zeros((hp, wp, 4), np.float32)
        img[hp - h:, :w] = M[y0:y1, x0:x1]
        f = files[t + 1]
        dst_bk = bk / f
        dst_bk.parent.mkdir(parents=True, exist_ok=True)
        if not dst_bk.exists():
            shutil.copy(book / f, dst_bk)
        Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(book / f)
        offs[2 * (t + 1)], offs[2 * (t + 1) + 1] = x0 / sc, y0 / sc
        sizes[4 * (t + 1):4 * (t + 1) + 4] = [wp, hp, w, h]
        if clip is not None:
            clip["offsets_px"][t + 1] = [int(round(x0 / sc)), int(round(y0 / sc))]
            clip["sizes"][t + 1] = [wp, hp, w, h]
        if ink is not None and f in ink:                 # already softened (it is made of softened drawings)
            ink[f]["sha"] = hashlib.sha256((book / f).read_bytes()).hexdigest()
    jp.write_text(json.dumps(j))
    if ink is not None:
        ink_p.write_text(json.dumps(ink))
    print(f"{book.name}/{key}: {len(st)} held frames replaced (originals in {bk}); rebuild the Hero Frame scene")
    return st


if __name__ == "__main__":
    a = sys.argv[1:]
    chk = "--check" in a
    a = [x for x in a if x != "--check"]
    if a[0] == "video":
        fix_video(a[1], chk)
    elif a[0] == "book":
        fix_book(a[1], a[2], chk)
