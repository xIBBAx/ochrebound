"""Ashkar-Dun, the second Titan (owner, 28 Nov 2026: "restore the dropped second Titan ... one good-looking, one ugly";
"a little story manipulation would be done to bring the other titan back").

The scarred, weathered Titan of 24-25 Nov 2026 (ArtDirection/titan/titan_T_key.png: a pitted stone face with a gap-toothed
mouth rising out of the range, both hands on the slope) shipped on 25 Nov with six depth-true Flow loops (commit
1785b4bd), then lost the northern ridge to Orom-Bael (0e7a1012). He returns on the EASTERN skyline, beyond the Giants'
last aqueduct tower: in the lore he is the Titan who lay under the Eastern Terrace when it fell (docs/lore, "The Eastern
Scar"), awake and unsedated ever since, opposite the serene, sedated Orom-Bael in the north.

Input (never modified): ArtDirection/titan/t1_revival/packs_1785b4bd/ = the shipped packs T_<loop>.mp4, rest.png,
rest_relief.png and giant_T_video.json as they were at 1785b4bd (restored from git LFS).
Per frame of every loop, and the rest drawing:
  * 32 rows of air are added above and 16 below (pack canvas 160 -> 208 rows per half): his crown sat on the box's top
    border, and his faded waist ended 12-13 rows above its bottom (inside the border audit's 20 px giant margin);
  * the sky tab Flow hung on his crown (a flat-topped 33 px strip of repainted sky reaching the box's top row, the defect
    the King's help_bread had on 27 Nov) goes: tools/art/giants.py sky_tabs, seeded in the first 3 rows of the old
    content, then top_slivers on the same band (the tab's soft side columns);
  * nothing else changes: colour, coverage, every pose and every frame. H.264 settings as giants.py.
Placement (--cam/--left/--top/--width): at camera x CAM (16:9) his figure's left edge sits LEFT of the view's width in from
the left, his box's top TOP of the view's height down from the top, the figure WIDTH of the view's width wide.
Gate: refuses to write if any frame of any loop puts coverage > 0.02 on a border row or column of the box.
Outputs: StreamingAssets/giants/TA_<loop>.mp4, flipbooks/giant_TA/{rest.png, rest_relief.png, giant_TA_video.json}.

    ~/.venvs/ochrebound/bin/python -I tools/art/titan_east.py [--dry] [--cam 48 --left 0.72 --top 0.015 --width 0.27]
"""
from __future__ import annotations

import argparse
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
sys.path.insert(0, str(ROOT / "tools/art"))
from giants import sky_tabs, top_slivers  # noqa: E402  (the pipeline's own cleanups)

SRC = ROOT / "ArtDirection/titan/t1_revival/packs_1785b4bd"
A = ROOT / "unity/Ochrebound/Assets"
OUT = A / "Ochrebound/Art/HeroFrame/flipbooks/giant_TA"
SA = A / "StreamingAssets/giants"
ENC = ["-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p", "-c:v", "libx264", "-preset", "slow", "-crf", "12",
       "-tune", "animation", "-profile:v", "high", "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709",
       "-color_trc", "bt709", "-color_range", "tv", "-movflags", "+faststart", "-an"]
AIR = 32                                         # rows of air added above the old 160-row half
# rows of air added BELOW (29 Nov 2026, Stage B gate): his coverage fades out 12-13 rows above the half's bottom, inside
# border_clip_audit.py's 20 px giant margin; 16 more keep every loop's content >= 28 px clear and both halves 16-row aligned
BOT_AIR = 16
HALF_H = 3.807                                   # the street camera's orthographic size (StreetFraming)
VIEW_W = 2 * HALF_H * 16 / 9                     # the 16:9 view's width in metres
REF = 3548 / 233.0 / 2                           # the plate's centre x (the parallax reference camera)
FACTOR = 0.88                                    # the range's depth (L1), as Orom-Bael


def lin(g):
    return np.where(g <= 0.04045, g / 12.92, ((g + 0.055) / 1.055) ** 2.4)


def srgb(x):
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, 1), 1 / 2.4) - 0.055)


TAB_ROWS, TAB_PAD = 14, 3                        # the tab hangs <= 14 rows from the old top (measured: skull from row ~5)


def clean(col: np.ndarray, cov: np.ndarray, top: int) -> tuple[np.ndarray, int]:
    """Drop the crown's sky tab from coverage (col, cov: the content, rows from the new top). Returns (cov, texels).

    giants.sky_tabs finds the tab (repainted sky in the matte's first rows) but its flood runs on through any connected
    sky-coloured matte: on help_watch it ran down his pale blue right slope (measured 28 Nov 2026: ~1,100 texels a frame
    and a floating speck). So the flood is kept to the tab's own box (its seed columns +- 3, the first 14 rows), where
    a texel goes when it is cool or neutral and pale (his skull and hair are warm: R exceeds B by 10-40 there); then
    top_slivers takes the tab's soft side columns."""
    band = 60
    sub_m = (cov[top:top + band] > 0.02).astype(np.uint8)
    sub_c = (np.clip(col[top:top + band], 0, 1) * 255).astype(np.uint8)
    flood = (sub_m > 0) & (sky_tabs(sub_m, sub_c, band=band) == 0)
    keep = np.zeros_like(flood)
    seeds = np.nonzero(flood[:3].any(0))[0]
    if seeds.size:
        x0, x1 = max(0, seeds.min() - TAB_PAD), seeds.max() + TAB_PAD + 1
        r, g, b = (sub_c[:TAB_ROWS, x0:x1, k].astype(np.int16) for k in range(3))
        v = np.maximum(np.maximum(r, g), b)
        pale_cool = (b - r >= -2) & (v >= 128)
        keep[:TAB_ROWS, x0:x1] = (sub_m[:TAB_ROWS, x0:x1] > 0) & (flood[:TAB_ROWS, x0:x1] | pale_cool)
    m1 = np.where(keep, 0, sub_m).astype(np.uint8)
    m2 = top_slivers(m1, band=40)
    drop = (sub_m > 0) & (m2 == 0)
    out = cov.copy()
    out[top:top + band][drop] = 0.0
    if seeds.size:
        dome(col, out, top, x0, x1)
    return out, int(drop.sum())


def dome(col: np.ndarray, cov: np.ndarray, top: int, x0: int, x1: int, reach: int = 30, margin: int = 4):
    """Flow painted sky where his crown continues, so under the tab the skull ends on a flat line (measured on every
    loop: the outline sits flat at the tab's last row, with 1-2 texel ticks at its sides). The crown is completed from
    his own curvature: a parabola fitted to the outline's top row just outside the tab box (x0 - 30 .. x0 - 4 and
    x1 + 4 .. x1 + 30) gives the dome across the box; texels between the dome and the outline become skull (colour
    copied down each column from the texel just inside the old outline, the top texel's coverage fractional, so the
    edge stays as soft as the rest of him), and anything left above the dome inside the box (tab residue) goes."""
    H, W = cov.shape
    rows = slice(top, min(H, top + 40))
    m = cov[rows] > 0.5
    xs, ts = [], []
    for x in list(range(max(0, x0 - reach), max(0, x0 - margin))) + list(range(min(W, x1 + margin), min(W, x1 + reach))):
        col_m = m[:, x]
        if col_m.any():
            t = int(np.argmax(col_m))
            if t < 30:
                xs.append(x); ts.append(t)
    if len(xs) < 12:
        return
    a, b, c = np.polyfit(np.array(xs, float), np.array(ts, float), 2)
    if a <= 0:                                        # not a dome (opens the wrong way): leave the outline as it is
        return
    new = np.zeros((40, W), bool); frac = {}
    for x in range(max(0, x0 - margin), min(W, x1 + margin)):
        d = max(0.0, a * x * x + b * x + c)           # the dome's top in band rows (float)
        col_m = m[:, x]
        t = int(np.argmax(col_m)) if col_m.any() else 40
        d0 = int(np.floor(d))
        for r in range(0, max(0, d0)):                # above the dome: tab residue
            cov[top + r, x] = 0.0
        if d0 < t:
            new[d0:t, x] = True
            frac[x] = (d0, 1.0 - (d - d0))
    if not new.any():
        return
    # the new texels' colour: inpainted from his own skull only (everything outside his matte is unknown too, so no sky
    # colour can bleed in); a single texel copied down each column showed as a rectangular patch where hair meets skin
    xa, xb = max(0, x0 - margin - 10), min(W, x1 + margin + 10)
    crop = (np.clip(col[top:top + 40, xa:xb], 0, 1) * 255).astype(np.uint8)
    unknown = ((cov[top:top + 40, xa:xb] < 0.5) | new[:, xa:xb]).astype(np.uint8) * 255
    filled = cv2.inpaint(crop, unknown, 4, cv2.INPAINT_TELEA).astype(np.float32) / 255
    sel = new[:, xa:xb]
    col[top:top + 40, xa:xb][sel] = filled[sel]
    cov[top:top + 40][new] = 1.0
    for x, (d0, f) in frac.items():
        cov[top + d0, x] = f                          # the top texel: partly covered
        if d0 > 0:                                    # and one faint texel above it: his painted edge falls off over ~2
            cov[top + d0 - 1, x] = max(cov[top + d0 - 1, x], 0.3 * f)
            col[top + d0 - 1, x] = col[top + d0, x]


def edges(cov: np.ndarray) -> int:
    t = cov > 0.02
    return int(t[0].sum() + t[-1].sum() + t[:, 0].sum() + t[:, -1].sum())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dry", action="store_true")
    ap.add_argument("--cam", type=float, default=48.0)
    ap.add_argument("--left", type=float, default=0.72)
    ap.add_argument("--top", type=float, default=0.015)
    ap.add_argument("--width", type=float, default=0.27)
    a = ap.parse_args()
    j0 = json.loads((SRC / "giant_T_video.json").read_text())
    wp, hp, w_, h_ = j0["tex"]                                         # 672, 160, 661, 152 (content at each half's bottom)
    pad_top = hp - h_                                                  # 8
    HP = hp + AIR + BOT_AIR                                            # 208: the new half
    old_top = AIR + pad_top                                            # the old content's first row in the new half

    # the rest drawing and its relief, padded the same way
    rest = np.asarray(Image.open(SRC / "rest.png").convert("RGBA")).astype(np.float32) / 255
    rest = np.concatenate([np.zeros((AIR, wp, 4), np.float32), rest, np.zeros((BOT_AIR, wp, 4), np.float32)], 0)
    rcol = rest[..., :3]; rcov = rest[..., 3]
    rcov, rdrop = clean(rcol, rcov, old_top)
    rest[..., 3] = rcov
    relief = np.asarray(Image.open(SRC / "rest_relief.png").convert("L"))
    relief = np.concatenate([np.zeros((AIR, relief.shape[1]), np.uint8), relief, np.zeros((BOT_AIR, relief.shape[1]), np.uint8)], 0)
    xs = np.nonzero((rcov > 0.02).any(0))[0]
    fig_x0, fig_x1 = int(xs.min()), int(xs.max())                      # the figure's own extent in texels
    print(f"rest: {rdrop} sky-tab texels dropped; figure x {fig_x0}..{fig_x1}; border texels {edges(rcov[:, :w_])}")

    report, bad = {}, []
    tmp_root = Path(tempfile.mkdtemp(prefix="titan_east_", dir="/tmp"))
    try:
        for lp in j0["loops"]:
            key = lp["key"]
            src = SRC / Path(lp["file"]).name
            tmp = tmp_root / key; tmp.mkdir()
            subprocess.run(["ffmpeg", "-v", "error", "-i", str(src), "-vf", "scale=in_color_matrix=bt709:in_range=tv,format=rgb24",
                            str(tmp / "%04d.png")], check=True)
            files = sorted(tmp.glob("*.png")); dropped = 0; worst = 0
            for f in files:
                im = np.asarray(Image.open(f).convert("RGB")).astype(np.float32) / 255
                col = np.concatenate([np.zeros((AIR, wp, 3), np.float32), im[:hp], np.repeat(im[hp - 1:hp], BOT_AIR, 0)], 0)
                cov = np.concatenate([np.zeros((AIR, wp), np.float32), lin(im[hp:2 * hp, :, 0]), np.zeros((BOT_AIR, wp), np.float32)], 0)
                cov, d = clean(col, cov, old_top)
                dropped += d
                e = edges(cov[:, :w_]); worst = max(worst, e)
                packed = np.concatenate([col, np.repeat(srgb(np.clip(cov, 0, 1))[..., None], 3, 2)], 0)
                Image.fromarray((np.clip(packed, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f)
            report[key] = {"frames": len(files), "sky_tab_texels": dropped, "border_texels_max": worst}
            print(key, report[key], flush=True)
            if worst > 0:
                bad.append(key)
            if not a.dry and worst == 0:
                out = tmp / "out.mp4"
                subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(tmp / "%04d.png")] + ENC + [str(out)], check=True)
                SA.mkdir(parents=True, exist_ok=True)
                dst = SA / f"TA_{key}.mp4"
                shutil.copy(out, dst)
                report[key]["bytes"] = dst.stat().st_size
            shutil.rmtree(tmp, ignore_errors=True)
    finally:
        shutil.rmtree(tmp_root, ignore_errors=True)
    if bad:
        raise SystemExit(f"REFUSED: coverage on the box border in {bad} (nothing written for them)")

    # placement: at camera CAM (16:9) the figure's left edge at LEFT of the view, the box's top at TOP, WIDTH wide
    fig_w = fig_x1 - fig_x0 + 1
    ppm_tex = fig_w / (a.width * VIEW_W)
    view_left = a.cam - VIEW_W / 2
    xw = view_left + a.left * VIEW_W - fig_x0 / ppm_tex               # the box's top-left, world, at that camera
    yw = 2 * HALF_H - a.top * 2 * HALF_H
    local = [xw - FACTOR * (a.cam - REF), yw]
    sc = j0["scale"]
    j = {
        "version": 4, "kind": "titan", "fps": 24, "scale": sc, "plane": "titan", "name": "Ashkar-Dun",
        "size_px": j0["size_px"], "canvas_x0": 0, "canvas_y0": 0,
        "neck_px": j0["neck_px"], "deck_y_px": j0["deck_y_px"],
        "box": [j0["box"][0], j0["box"][1] - old_top / sc, j0["box"][2], j0["box"][3] + (old_top + BOT_AIR) / sc],
        "tex": [wp, HP, w_, HP],
        "loops": [{"key": lp["key"], "laugh": lp["laugh"], "file": f"giants/TA_{lp['key']}.mp4", "frames": report[lp["key"]]["frames"],
                   "src": lp["src"], "bytes": report[lp["key"]].get("bytes", 0)} for lp in j0["loops"]],
        "local_m": local, "layer_factor": FACTOR, "ppm_tex": ppm_tex, "relief": "rest_relief.png",
        # the shader's bands are in uv height: the same texels as on 25 Nov on the taller canvas
        "look_radius": 0.45 * hp / HP, "mist_waist": [0.0, (BOT_AIR + 0.17 * hp) / HP],
        "cull": "strict",
        "placement": {"cam": a.cam, "left": a.left, "top": a.top, "width": a.width, "figure_px": [fig_x0, fig_x1]},
        "source": "commit 1785b4bd (25 Nov 2026) giant_T, revived by tools/art/titan_east.py on 28 Nov 2026",
        "cleanup": {"rest_sky_tab_texels": rdrop, "loops": report},
    }
    if a.dry:
        print(json.dumps({k: j[k] for k in ("box", "tex", "local_m", "ppm_tex", "look_radius", "mist_waist")}, indent=1))
        return
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray((np.clip(rest, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / "rest.png")
    Image.fromarray(relief, "L").save(OUT / "rest_relief.png")
    (OUT / "giant_TA_video.json").write_text(json.dumps(j, indent=1))
    print("written", OUT)


if __name__ == "__main__":
    main()
