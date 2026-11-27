"""Repack a giant's shipped loops without re-rendering them (27 Nov 2026, the border audit after the 27 Nov renders):

  --top N    N rows of clear air added above every loop's content (and the rest drawing's), the json box raised to
             match: the Queen's completed crown (crown_cap) rose to within 4-18 px of her box's top in four loops,
             under the 20 px of air a giant must keep (her box allowed 48 px over Flow's frame; the cap can use 40).
  --foot N   alpha faded to nothing over the content's last N rows (in linear light): the box ends at the far view's
             foot, and what Flow let fall that far (the King's splash, the Queen's fruit) ended on that line where the
             nearer planes do not cover it (they do not at every camera: 7-50 % of the foot band shows at some).
  --side N   below the deck (the json's deck_y_px + 15), the same fade on the box's left and right sides: for the pour
             loops only (help_water), whose splashes spread to the box's side; props elsewhere stay as drawn.
  --soft-top ROW  where a frame's drawing meets texture row ROW (Flow's own frame top: the King's plume reaches it
             at the top of his lean, laugh_lean 100-108), its alpha rolls off over the 10 rows below, in those columns
             only (feathered 3 px): the tip ends soft, as a feather does, instead of on Flow's straight line.
  --air M    of those N rows (and columns), the last M carry nothing at all (the fade runs over the N - M above them): a giant keeps
             20 px of clear air on every side of its box, the foot included. N stays under every frame's robe / hem
             (the King's ends 72 rows above his box foot, the Queen's 60), so only what falls that far is touched.

Each loop is decoded exactly as twos_fix.py does (BT.709 limited), the packed halves (straight colour over sRGB-encoded
coverage, content at each half's bottom-left) are rebuilt and re-encoded with giants.py's own settings; the rest drawing
(RGBA, the same layout) gets the same air. giants.py video() applies both rules itself from now on (CAP_ROOM, FOOT_FADE),
so a fresh render gives the same result.

    ~/.venvs/ochrebound/bin/python -I tools/art/giant_repack.py G2 --top 47 --foot 56 --air 22
    ~/.venvs/ochrebound/bin/python -I tools/art/giant_repack.py G1 --foot 56 --air 22 --only help_water

(47 / 56 / 22 texture rows = CAP_ROOM 50 / FOOT_FADE 60 / FOOT_AIR 23 box px at the loops' 0.94 pack scale.)
"""
from __future__ import annotations

import argparse
import json
import shutil
import subprocess
import tempfile
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
A = ROOT / "unity/Ochrebound/Assets"
FB = A / "Ochrebound/Art/HeroFrame/flipbooks"
SA = A / "StreamingAssets"
BACK = ROOT / "ArtDirection/giants/pre_repack"
ENC = ["-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p", "-c:v", "libx264", "-preset", "slow", "-crf", "12",
       "-tune", "animation", "-profile:v", "high", "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709",
       "-color_trc", "bt709", "-color_range", "tv", "-movflags", "+faststart", "-an"]


def lin(g):
    return np.where(g <= 0.04045, g / 12.92, ((g + 0.055) / 1.055) ** 2.4)


def srgb(x):
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, 1), 1 / 2.4) - 0.055)


def foot_ramp(h_, n, air=0):
    r = np.ones(h_, np.float32)
    if n > 0:
        t = np.clip((h_ - 1 - np.arange(h_) - air) / float(max(1, n - air)), 0, 1)
        r = t * t * (3 - 2 * t)
    return r


def soften_top(cov, row, k=10):
    """Alpha rolled off over the k rows below `row`, in the columns where the drawing meets that row (feathered 3 px)."""
    touch = (cov[row:row + 3] > 0.3).any(0).astype(np.float32)
    if not touch.any():
        return cov
    import cv2
    colm = np.clip(cv2.GaussianBlur(cv2.dilate(touch[None, :], np.ones((1, 7), np.float32)), (0, 0), 3.0)[0], 0, 1)
    t = np.clip((np.arange(cov.shape[0], dtype=np.float32) - row) / k, 0, 1)
    s = (t * t * (3 - 2 * t))[:, None]
    out = cov * (1 - colm[None, :] * (1 - s))
    out[:row] *= 1 - colm[None, :]
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("name"); ap.add_argument("--top", type=int, default=0); ap.add_argument("--foot", type=int, default=0)
    ap.add_argument("--air", type=int, default=0)
    ap.add_argument("--side", type=int, default=0)
    ap.add_argument("--soft-top", type=int, default=-1)
    ap.add_argument("--only", default=None, help="comma-separated loop keys (only with --top 0: the texture keeps its size)")
    a = ap.parse_args()
    jp = FB / f"giant_{a.name}" / f"giant_{a.name}_video.json"
    j = json.loads(jp.read_text())
    wp, hp, w_, h_ = j["tex"]; bx, by, bw, bh = j["box"]
    sc = j.get("scale", 1.0) or 1.0
    h2 = h_ + a.top; hp2 = -(-h2 // 16) * 16
    ramp = foot_ramp(h_, a.foot, a.air)[:, None]
    if a.side:                                             # below the deck: the sides fade by the same rule
        cs = np.arange(w_, dtype=np.float32)
        ts = np.clip((np.minimum(cs, w_ - 1 - cs) - a.air) / float(max(1, a.side - a.air)), 0, 1)
        deck = int(round((j["deck_y_px"] + 15 - by) * sc))
        ramp = ramp * np.where(np.arange(h_)[:, None] > deck, (ts * ts * (3 - 2 * ts))[None, :], 1.0)
    BACK.mkdir(parents=True, exist_ok=True)
    if not (BACK / jp.name).exists():                      # the first backup is the original: never overwrite it
        shutil.copy(jp, BACK / jp.name)
    only = set(a.only.split(",")) if a.only else None
    if only and a.top:
        raise SystemExit("--only needs --top 0: a taller texture must be applied to every loop")
    for lp in j["loops"]:
        if only and lp["key"] not in only:
            continue
        mp4 = SA / lp["file"]
        if not (BACK / mp4.name).exists():
            shutil.copy(mp4, BACK / mp4.name)
        tmp = Path(tempfile.mkdtemp(prefix="repack_", dir="/tmp/claude-1000"))
        try:
            subprocess.run(["ffmpeg", "-v", "error", "-i", str(mp4), "-vf", "scale=in_color_matrix=bt709:in_range=tv,format=rgb24",
                            str(tmp / "%04d.png")], check=True)
            files = sorted(tmp.glob("*.png"))
            edge = 0
            for f in files:
                im = np.asarray(Image.open(f).convert("RGB")).astype(np.float32) / 255
                col = im[hp - h_:hp, :w_]; cov = lin(im[2 * hp - h_:2 * hp, :w_, 0]) * ramp
                if a.soft_top >= 0:
                    cov = soften_top(cov, a.soft_top)
                pc = np.zeros((hp2, wp, 3), np.float32); pa = np.zeros((hp2, wp), np.float32)
                pc[hp2 - h_:, :w_] = col; pa[hp2 - h_:, :w_] = cov
                pc[:hp2 - h_] = pc[hp2 - h_:hp2 - h_ + 1]; pc[:, w_:] = pc[:, w_ - 1:w_]
                c2 = pa[hp2 - h2:, :w_]
                edge = max(edge, int((c2[0] > 15 / 255).sum()), int((c2[-1] > 15 / 255).sum()))
                packed = np.concatenate([pc, np.repeat(srgb(pa)[..., None], 3, 2)], 0)
                Image.fromarray((np.clip(packed, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f)
            out = tmp / "out.mp4"
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(tmp / "%04d.png")] + ENC + [str(out)], check=True)
            shutil.copy(out, mp4)
            lp["bytes"] = mp4.stat().st_size
            print(f"{mp4.name}: {len(files)} frames, {wp}x{hp} -> {wp}x{hp2} (x2), top/bottom content rows with alpha after: {edge}")
        finally:
            shutil.rmtree(tmp, ignore_errors=True)
    if only:                                               # same texture, same box: nothing else changes
        j["repack"] = {"top_rows": 0, "foot_fade_rows": a.foot, "foot_air_rows": a.air, "side_rows": a.side, "loops": sorted(only), "date": "2026-11-27"}
        jp.write_text(json.dumps(j, indent=1))
        return
    # the rest drawing: the same air above (it is the loops' shared first frame, already faded the same way)
    rp = FB / f"giant_{a.name}" / "rest.png"
    if not (BACK / f"rest_{a.name}.png").exists():
        shutil.copy(rp, BACK / f"rest_{a.name}.png")
    r = np.asarray(Image.open(rp).convert("RGBA")).astype(np.float32) / 255
    rc = r[hp - h_:hp, :w_].copy()
    rc[..., 3] *= ramp
    rc[..., :3] = srgb(lin(rc[..., :3]) * ramp[..., None])  # rest.png: sRGB(linear(rgb) x a) (edge_premultiply)
    r2 = np.zeros((hp2, wp, 4), np.float32); r2[hp2 - h_:, :w_] = rc
    Image.fromarray((np.clip(r2, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(rp)
    dy = int(round(a.top / sc))
    j["box"] = [bx, by - dy, bw, bh + dy]
    j["tex"] = [wp, hp2, w_, h2]
    j["repack"] = {"top_rows": a.top, "foot_fade_rows": a.foot, "foot_air_rows": a.air, "side_rows": a.side, "date": "2026-11-27"}
    jp.write_text(json.dumps(j, indent=1))
    print(f"{a.name}: box {[bx, by, bw, bh]} -> {j['box']}, tex -> {j['tex']}")


if __name__ == "__main__":
    main()
