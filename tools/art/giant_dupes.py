"""Take Flow's copies of the parapet's pennants off the King and the Queen (owner, 28 Nov 2026: "the stray detached red
flag/block fragment ... zero clipped limbs, King 100% solid & opaque").

Flow repainted the rail's small red pennants (and a pale stub of their poles) onto the giants' robes in many frames; the
shipped clips carry them fully opaque, so a red block rides on the King's sleeve at the parapet, and the notch cut round a
pennant leaves a hard vertical edge in his robe. Per frame of every shipped loop:
  * pennant copies: orange-red blobs (H <= 5 or >= 172, S >= 44: hazed, measured), small (12-1200 texels), wider than tall, at most 40 rows high, in the rail
    band (140 rows above the deck to 25 below); a blob touching a large red area is part of a costume (the Queen's gown)
    and is left alone; pale thin vertical pole stubs within 18 texels of one go with it;
  * the giant's outline is taken row by row without the copies (his own leftmost..rightmost texel after a 5 x 5 opening, median of 17 rows):
    inside it, the copies, their reddish fringe, the stubs
    and any notch round them are made opaque robe (colour inpainted from the robe round it, Telea radius 7); outside it
    (a flag tail that stuck out past him) they go to air; everything else is untouched.
Re-encoded exactly as giant_repack.py does (same packing and H.264 settings); the originals are kept once in
ArtDirection/giants/pre_dupes/ (never overwritten).

    ~/.venvs/ochrebound/bin/python -I tools/art/giant_dupes.py G1 [--only loop,loop] [--dry] [--pinholes]
--pinholes also closes small see-through holes fully enclosed by the giant (<= 160 texels, ringed by opaque giant).
"""
from __future__ import annotations

import argparse
import json
import shutil
import subprocess
import tempfile
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path("/mnt/d/ochrebound")
A = ROOT / "unity/Ochrebound/Assets"
FB = A / "Ochrebound/Art/HeroFrame/flipbooks"
SA = A / "StreamingAssets"
BACK = ROOT / "ArtDirection/giants/pre_dupes"
ENC = ["-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p", "-c:v", "libx264", "-preset", "slow", "-crf", "12",
       "-tune", "animation", "-profile:v", "high", "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709",
       "-color_trc", "bt709", "-color_range", "tv", "-movflags", "+faststart", "-an"]


def lin(g):
    return np.where(g <= 0.04045, g / 12.92, ((g + 0.055) / 1.055) ** 2.4)


def srgb(x):
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(np.clip(x, 0, 1), 1 / 2.4) - 0.055)


def dupes(col: np.ndarray, cov: np.ndarray, deck_t: int):
    """(mask to inpaint, notch to make opaque, pennant count) for one frame (col straight sRGB 0..1, cov linear 0..1)."""
    h, w = cov.shape
    c8 = (np.clip(col, 0, 1) * 255).astype(np.uint8)
    hsv = cv2.cvtColor(c8, cv2.COLOR_RGB2HSV)
    H, S, V = hsv[..., 0], hsv[..., 1], hsv[..., 2]
    solid = cov > 0.4
    # measured 28 Nov 2026 on G1 laugh_ear f88 / laugh_lean f86 / help_water f114 / help_shade f100: the copies are
    # orange-red H 1-5, S 47-63 (the clip's colour carries the far air's haze), V ~200; the King's own warm tones (skin,
    # gold) are H 6-22, S 37-44; the Queen's crimson gown is caught by the large-area guard below
    red = (((H <= 5) | (H >= 172)) & (S >= 44) & (V > 120) & solid).astype(np.uint8)
    band = np.zeros((h, w), bool); band[max(0, deck_t - 140):min(h, deck_t + 25)] = True
    n, lab, st, _ = cv2.connectedComponentsWithStats(red, 8)
    # a costume red (the Queen's gown) is a large area of any red, however hazed: measured on a looser red mask
    loose = (((H <= 8) | (H >= 168)) & (S >= 30) & solid).astype(np.uint8)
    nl, labl, stl, _ = cv2.connectedComponentsWithStats(loose, 8)
    big_red = np.zeros((h, w), bool)
    for i in range(1, nl):
        if stl[i, 4] > 1500:
            big_red |= labl == i
    big_red = cv2.dilate(big_red.astype(np.uint8), np.ones((9, 9), np.uint8)) > 0
    pen = np.zeros((h, w), bool); count = 0
    for i in range(1, n):
        x, y, ww, hh, area = st[i]
        if not (12 <= area <= 1200 and hh <= 40 and ww >= 1.15 * hh):
            continue
        m = lab == i
        if not (m & band).any() or (m & big_red).any():
            continue
        pen |= m; count += 1
    if count == 0:
        return None, None, None, 0
    # the flag's soft edge: reddish texels round a copy (its antialiased fringe left a pink smear when only the core went)
    k = lambda n: np.ones((n, n), np.uint8)
    reddish = ((H <= 12) | (H >= 160)) & (S >= 22) & solid
    pen_all = (cv2.dilate(pen.astype(np.uint8), k(3)) > 0) | ((cv2.dilate(pen.astype(np.uint8), k(9)) > 0) & reddish)
    # pale pole stubs / slivers of the rail Flow drew beside a copy: small pale pieces (the ermine and the cuffs are one
    # large pale area, never taken), within 22 texels of a copy, inside the rail band
    L = c8.astype(np.float32) @ np.float32([0.299, 0.587, 0.114]) / 255
    pale = ((L > 0.78) & (S < 45) & solid).astype(np.uint8)
    npl, labp, stp, _ = cv2.connectedComponentsWithStats(pale, 8)
    near = (cv2.dilate(pen.astype(np.uint8), k(45)) > 0) & band
    stubs = np.zeros((h, w), bool)
    for i in range(1, npl):
        if stp[i, 4] > 700:
            continue
        m = labp == i
        if (m & near).any():
            stubs |= m
    mask = cv2.dilate((pen_all | stubs).astype(np.uint8), k(5)) > 0
    # the giant's own outline without the copies, row by row: in each row of the rail band he spans from his leftmost to
    # his rightmost own texel (after a 5 x 5 opening, median over 17 rows, so a sliver cannot widen it). A copy inside that span becomes
    # robe (colour inpainted from the robe round it; any notch there made opaque); a flag's tail beyond it goes to air.
    # (A morphological closing cut square holes into the robe near the deck line, where the robe runs on below the cut.)
    body = solid & ~mask
    core = cv2.morphologyEx(body.astype(np.uint8), cv2.MORPH_OPEN, k(5)) > 0     # thin slivers never set the span
    xl = np.full(h, w, np.int32); xr = np.full(h, -1, np.int32)
    for y in range(h):
        xs = np.flatnonzero(core[y])
        if xs.size:
            xl[y], xr[y] = xs[0], xs[-1]
    pad = 8
    xlp = np.pad(xl, pad, mode="edge"); xrp = np.pad(xr, pad, mode="edge")
    xl_s = np.array([np.median(xlp[y:y + 2 * pad + 1]) for y in range(h)])
    xr_s = np.array([np.median(xrp[y:y + 2 * pad + 1]) for y in range(h)])
    xx = np.arange(w)[None, :]
    inside = (xx >= xl_s[:, None]) & (xx <= xr_s[:, None])
    zone = (cv2.dilate(pen.astype(np.uint8), k(51)) > 0) & band
    notch = inside & ~solid & zone
    air = mask & ~inside
    mask = mask & inside
    return mask, notch, air, count


def pinholes(cov: np.ndarray, max_area: int = 160) -> np.ndarray:
    """Small see-through holes fully enclosed by the giant (the bread basket's pinholes, 28 Nov 2026): every transparent
    piece that touches no edge of the frame, is at most max_area texels and is ringed (>= 90 % of a 2-texel ring) by
    opaque giant. Real gaps (between an arm and the body, inside a hand's ring of fingers) are far larger and stay."""
    solid = cov > 0.5
    holes = (~solid).astype(np.uint8)
    n, lab, st, _ = cv2.connectedComponentsWithStats(holes, 4)
    h, w = cov.shape
    out = np.zeros((h, w), bool)
    for i in range(1, n):
        x, y, ww, hh, area = st[i]
        if area > max_area or x == 0 or y == 0 or x + ww >= w or y + hh >= h:
            continue
        m = lab == i
        ring = (cv2.dilate(m.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0) & ~m
        if solid[ring].mean() >= 0.9:
            out |= m
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("name"); ap.add_argument("--only", default=None); ap.add_argument("--dry", action="store_true")
    ap.add_argument("--pinholes", action="store_true", help="also close small see-through holes enclosed by the giant")
    a = ap.parse_args()
    jp = FB / f"giant_{a.name}" / f"giant_{a.name}_video.json"
    j = json.loads(jp.read_text())
    wp, hp, w_, h_ = j["tex"]; bx, by, bw, bh = j["box"]
    deck_t = int(round((j["deck_y_px"] - by) * h_ / bh))
    only = set(a.only.split(",")) if a.only else None
    BACK.mkdir(parents=True, exist_ok=True)
    report = {}
    for lp in j["loops"]:
        if only and lp["key"] not in only:
            continue
        mp4 = SA / lp["file"]
        if not a.dry and not (BACK / mp4.name).exists():
            shutil.copy(mp4, BACK / mp4.name)
        tmp = Path(tempfile.mkdtemp(prefix="dupes_", dir="/tmp"))
        try:
            subprocess.run(["ffmpeg", "-v", "error", "-i", str(mp4), "-vf", "scale=in_color_matrix=bt709:in_range=tv,format=rgb24",
                            str(tmp / "%04d.png")], check=True)
            files = sorted(tmp.glob("*.png"))
            frames_hit = px = pens = notch_px = air_px = pin_px = 0
            for f in files:
                im = np.asarray(Image.open(f).convert("RGB")).astype(np.float32) / 255
                col = im[hp - h_:hp, :w_].copy(); cov = lin(im[2 * hp - h_:2 * hp, :w_, 0])
                mask, notch, air, count = dupes(col, cov, deck_t)
                pin = pinholes(cov) if a.pinholes else np.zeros(cov.shape, bool)
                if count == 0 and not pin.any():
                    continue
                if count == 0:
                    mask = np.zeros(cov.shape, bool); notch = np.zeros(cov.shape, bool); air = np.zeros(cov.shape, bool)
                notch = notch | pin
                frames_hit += 1; pens += count; pin_px += int(pin.sum())
                fix = mask | notch
                c8 = (np.clip(col, 0, 1) * 255).astype(np.uint8)
                filled = cv2.inpaint(c8, fix.astype(np.uint8) * 255, 7, cv2.INPAINT_TELEA).astype(np.float32) / 255
                col = np.where(fix[..., None], filled, col)
                cov = np.where(notch, 1.0, np.where(air, 0.0, cov))
                px += int(mask.sum()); notch_px += int(notch.sum()); air_px += int(air.sum())
                pc = im[:hp].copy(); pc[hp - h_:hp, :w_] = col
                pa = np.repeat(srgb(np.clip(cov, 0, 1))[..., None], 3, 2)
                packed = im.copy(); packed[:hp] = pc; packed[2 * hp - h_:2 * hp, :w_] = pa
                Image.fromarray((np.clip(packed, 0, 1) * 255 + 0.5).astype(np.uint8)).save(f)
            report[lp["key"]] = {"frames": len(files), "frames_with_copies": frames_hit, "copies": pens, "inpainted_px": px, "notch_px": notch_px, "air_px": air_px, "pinhole_px": pin_px}
            print(a.name, lp["key"], report[lp["key"]], flush=True)
            if not a.dry and frames_hit:
                out = tmp / "out.mp4"
                subprocess.run(["ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(tmp / "%04d.png")] + ENC + [str(out)], check=True)
                shutil.copy(out, mp4)
                lp["bytes"] = mp4.stat().st_size
        finally:
            shutil.rmtree(tmp, ignore_errors=True)
    if not a.dry:
        j.setdefault("repack", [])
        if isinstance(j["repack"], dict):
            j["repack"] = [j["repack"]]
        j["repack"].append({"dupes": report, "date": "2026-11-28"})
        jp.write_text(json.dumps(j, indent=1))


if __name__ == "__main__":
    main()
