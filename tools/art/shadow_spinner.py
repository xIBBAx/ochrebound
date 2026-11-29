"""The loader's running silhouette (owner, 28-29 Nov 2026): a pure-2D "Shadow Fight" ink silhouette sprinting, one
terracotta scarf streaming behind, < 30 KB, GPU-composited on the web and a RawImage strip on Win64. Never a 3D spinner,
never a game rig (29 Nov: the first take, rendered from Ishia's rig, read as a stiff upright jog and was dropped).

Sources (ArtDirection/spinner/sources/, see LEDGER.md there):
  RUN    a side-on, camera-locked sprint VIDEO (Google Flow, flat black silhouette + red scarf on white)
  READY  a still of the same figure in a low, wide, knee-bent martial ready crouch (ChatGPT), for Reduced Motion / Eco

Pipeline:
  1. segment every video frame: ink = dark and not red (soft, from luminance), scarf = red (soft, from redness); the
     source's thin grey ground rule is removed (only true-black feet survive on its rows);
  2. loop finder: pairwise IoU of the whole silhouettes (body + scarf) over periods of --pmin..--pmax frames: the period P
     with the highest mean IoU between frame s and s + P, and the start s whose seam IoU(s, s + P) is best. The body
     alone repeats every STEP, but the scarf only every STRIDE (two steps): the default window finds the stride;
  3. signed distance fields (cv2.distanceTransform, inside and out) of ink and scarf at the source resolution (the
     figure is ~258 px tall there: a 2.3x supersample of the 112 px output), lightly smoothed;
  4. N output drawings sampled evenly over the period, in-betweened by blending the two nearest frames' SDFs (no ghosted
     double images, no uneven spacing);
  5. centre-of-mass lock (the body's ink centroid on one column in every drawing, sub-pixel) and baseline lock (the
     ground row on one output row); the ready crouch is scaled to the run's body area and stood on the same ground;
  6. re-threshold at the output size with a one-pixel anti-aliased edge: crisp sumi-e contours, no grey halos, no stair
     steps; colours iron-gall ink #1E1410 and terracotta #9A3B22 only (palette PNG);
  7. checks: no drawing touches its frame border (no clipped silhouette), seam IoU reported, < 30 KB as data URIs.

Output (default tools/web/menu/, and --unity copies to the Win64 menu's Resources/Menu/):
  runner.png        N drawings side by side
  runner_ready.png  the ready crouch, same frame size and ground row
  runner.json       frame size, count, cycle seconds, ground row, loop stats, bytes (the page and MenuRoot read it)

Usage: python tools/art/shadow_spinner.py RUN.mp4 READY.png [--frames 12] [--cycle 0.5] [--height 112] [--unity]
"""
from __future__ import annotations

import argparse
import base64
import io
import json
import shutil
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
INK = np.array([0x1E, 0x14, 0x10], np.float32)
SCARF = np.array([0x9A, 0x3B, 0x22], np.float32)


def read_video(path: Path) -> list[np.ndarray]:
    cap = cv2.VideoCapture(str(path))
    out = []
    while True:
        ok, f = cap.read()
        if not ok:
            break
        out.append(f[..., ::-1].astype(np.float32))
    cap.release()
    if len(out) < 8:
        raise SystemExit(f"{path}: only {len(out)} frames decoded")
    return out


def segment(rgb: np.ndarray, rule_rows: tuple[int, int] | None = None) -> tuple[np.ndarray, np.ndarray]:
    """Soft ink and scarf coverage (0..1) of one white-background frame."""
    L = rgb.mean(-1)
    red = rgb[..., 0] - np.maximum(rgb[..., 1], rgb[..., 2])
    scarf = np.clip((red - 22.0) / 38.0, 0, 1) * (L < 235)
    ink = np.clip((200.0 - L) / 150.0, 0, 1) * (1 - scarf)
    if rule_rows is not None:                                  # the source's ground rule: only true black survives there
        y0, y1 = rule_rows
        band = ink[y0:y1 + 1]
        band[L[y0:y1 + 1] > 60] = 0
    return ink, scarf


def find_rule(frames: list[np.ndarray]) -> tuple[int, int] | None:
    """Rows of a full-width grey ground rule (dark at both frame edges in every frame), or None."""
    L = np.stack([f.mean(-1) for f in frames])
    w = L.shape[2]
    side = np.concatenate([L[:, :, : w // 8], L[:, :, -w // 8:]], axis=2).mean(axis=(0, 2))
    rows = np.nonzero(side < 235)[0]
    if len(rows) == 0:
        return None
    if rows.max() - rows.min() > 6:
        raise SystemExit(f"ground rule rows {rows.tolist()} are not one thin rule: the source has more than a rule at its edges")
    return int(rows.min()), int(rows.max())


def keep_figure(cov: np.ndarray, min_share: float = 0.004) -> np.ndarray:
    """Drop specks: coverage islands smaller than min_share of the largest island (compression dust, a stray hair)."""
    n, lab, stats, _ = cv2.connectedComponentsWithStats((cov > 0.5).astype(np.uint8), connectivity=8)
    if n <= 2:
        return cov
    areas = stats[1:, cv2.CC_STAT_AREA]
    keep = np.zeros(n, bool); keep[1:] = areas >= areas.max() * min_share
    grown = cv2.dilate(keep[lab].astype(np.uint8), np.ones((3, 3), np.uint8))   # keep each kept island's soft rim
    return cov * grown


def sdf(cov: np.ndarray, sigma: float = 1.0) -> np.ndarray:
    """Signed distance (px; negative inside) of the 0.5 contour, refined by the soft coverage, then lightly smoothed."""
    inside = (cov >= 0.5).astype(np.uint8)
    din = cv2.distanceTransform(inside, cv2.DIST_L2, 5)
    dout = cv2.distanceTransform(1 - inside, cv2.DIST_L2, 5)
    d = np.where(inside > 0, -din + 0.5, dout - 0.5).astype(np.float32)
    edge = (din <= 1.5) & (dout <= 1.5)
    d[edge] = (0.5 - cov[edge])                                 # sub-pixel along the contour from the coverage itself
    return cv2.GaussianBlur(d, (0, 0), sigma) if sigma > 0 else d


def iou(a: np.ndarray, b: np.ndarray) -> float:
    u = np.logical_or(a, b).sum()
    return float(np.logical_and(a, b).sum() / u) if u else 0.0


def find_loop(bodies: list[np.ndarray], pmin: int, pmax: int) -> tuple[int, int, float, dict]:
    """The period P and start s of the best loop: P maximises the mean IoU(f[s], f[s+P]) over every s (the motion's own
    period), s maximises IoU(f[s], f[s+P]) for that P (the cleanest seam)."""
    small = [cv2.resize(b.astype(np.uint8), None, fx=0.5, fy=0.5, interpolation=cv2.INTER_AREA) > 0 for b in bodies]
    n = len(small)
    scores = {}
    for P in range(pmin, min(pmax, n - 2) + 1):
        scores[P] = float(np.mean([iou(small[s], small[s + P]) for s in range(n - P)]))
    P = max(scores, key=scores.get)
    seams = [(iou(small[s], small[s + P]), s) for s in range(n - P)]
    best, s = max(seams)
    return P, s, best, scores


def smoothstep(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def lean_deg(cov: np.ndarray, ground: float) -> float:
    """Trunk lean from vertical (degrees, + = forward/right): the head's ink centroid (top 14 % of the figure) over the
    pelvis's (rows at 50-58 % of the height from the top)."""
    rows = np.nonzero((cov > 0.5).any(1))[0]
    top = rows.min(); h = ground - top
    def c(y0, y1):
        band = cov[int(y0):int(y1)]
        m = band.sum()
        xs = (band.sum(0) * np.arange(cov.shape[1])).sum() / m
        ys = (band.sum(1) * np.arange(int(y0), int(y1))).sum() / m
        return xs, ys
    hx, hy = c(top, top + 0.14 * h)
    px, py = c(top + 0.50 * h, top + 0.58 * h)
    return float(np.degrees(np.arctan2(hx - px, py - hy)))


def centroid_x(cov: np.ndarray) -> float:
    m = cov.sum()
    return float((cov.sum(0) * np.arange(cov.shape[1])).sum() / m) if m > 0 else cov.shape[1] / 2


def shift(d: np.ndarray, dx: float, dy: float = 0.0, fill: float = 64.0) -> np.ndarray:
    M = np.float32([[1, 0, dx], [0, 1, dy]])
    return cv2.warpAffine(d, M, (d.shape[1], d.shape[0]), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=fill)


def render(d: np.ndarray, scale: float, box: tuple[int, int, int, int], out_wh: tuple[int, int]) -> np.ndarray:
    """Coverage at the output size from a source-resolution SDF: crop, resample the distance (not the coverage), scale
    the distance to output pixels, then a one-pixel anti-aliased threshold."""
    x0, y0, x1, y1 = box
    crop = d[y0:y1, x0:x1]
    small = cv2.resize(crop, out_wh, interpolation=cv2.INTER_AREA) * scale
    return np.clip(0.5 - small, 0, 1)


def compose(ink: np.ndarray, scarf: np.ndarray) -> np.ndarray:
    """RGBA: the scarf behind, the ink figure over it (her neck covers the knot)."""
    a = ink; s = scarf * (1 - a)
    alpha = a + s
    rgb = (INK[None, None] * a[..., None] + SCARF[None, None] * s[..., None]) / np.maximum(alpha[..., None], 1e-4)
    return np.dstack([np.where(alpha[..., None] > 1e-4, rgb, 0), alpha * 255]).clip(0, 255).astype(np.uint8)


def palette_png(img: Image.Image, colours: int = 24) -> bytes:
    """A small palette PNG: ink, scarf and their anti-aliased steps."""
    q = img.quantize(colors=colours, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE)
    buf = io.BytesIO(); q.save(buf, "PNG", optimize=True)
    return buf.getvalue()


def ready_from_still(path: Path, body_area: float, ground_y: float, body_cx: float, canvas_hw: tuple[int, int]):
    """The ready crouch: segmented from its still, scaled so its ink covers the run's mean body area (the same figure),
    its lowest ink on the run's ground row, its ink centroid on the run's centroid column. The distance field is made at
    the still's own resolution (smoothed by ~1 run-source pixel there) and then scaled, so thin strands (hair, fingers)
    round off cleanly instead of breaking into fragments."""
    rgb = np.asarray(Image.open(path).convert("RGB"), np.float32)
    ink, scarf = segment(rgb)
    ink, scarf = keep_figure(ink), keep_figure(scarf, 0.02)
    k = float(np.sqrt(body_area / max(1.0, (ink > 0.5).sum())))
    H, W = canvas_hw
    di, ds = sdf(ink, sigma=2.0 / k), sdf(scarf, sigma=2.0 / k)       # ~2 run-source px: strands thinner than an output px round off
    ys = np.nonzero((ink > 0.5).any(1))[0]
    cxi = centroid_x(ink)
    # still px -> run canvas px: scale k about the origin, then put the lowest ink on the ground and the centroid on cx
    dx, dy = body_cx - cxi * k, ground_y - ys.max() * k
    M = np.float32([[k, 0, dx], [0, k, dy]])
    def onto(d):
        return cv2.warpAffine(d * k, M, (W, H), flags=cv2.INTER_AREA, borderMode=cv2.BORDER_CONSTANT, borderValue=64.0)
    return onto(di), onto(ds), k


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("run"); ap.add_argument("ready")
    ap.add_argument("--frames", type=int, default=12, help="drawings in the loop (10-14)")
    ap.add_argument("--cycle", type=float, default=0.62, help="seconds per loop on the page (one stride, two steps)")
    ap.add_argument("--height", type=int, default=112, help="output frame height (px; shown at half size: retina-sharp)")
    ap.add_argument("--pmin", type=int, default=20); ap.add_argument("--pmax", type=int, default=30)
    ap.add_argument("--lean", type=float, default=28.0, help="target mean trunk lean, degrees (0: keep the source's)")
    ap.add_argument("--out", default=str(ROOT / "tools/web/menu"))
    ap.add_argument("--unity", action="store_true", help="also copy runner.png / runner_ready.png / runner.json to Resources/Menu")
    ap.add_argument("--sheet", default="", help="write a review sheet (frames at 1:1 and 3x on vellum and gold) here")
    a = ap.parse_args()
    if not 10 <= a.frames <= 14:
        raise SystemExit("--frames must be 10-14 (owner's spec)")

    frames = read_video(Path(a.run))
    rule = find_rule(frames)
    segs = [segment(f, rule) for f in frames]
    inks = [keep_figure(i) for i, _ in segs]
    scarves = [keep_figure(s, 0.02) for _, s in segs]
    bodies = [(i > 0.5) | (s > 0.5) for i, s in zip(inks, scarves)]
    P, s0, seam, scores = find_loop(bodies, a.pmin, a.pmax)
    if s0 + P >= len(frames):
        raise SystemExit("loop runs past the video's end")
    ground = float(rule[1]) if rule else float(max(np.nonzero(b.any(1))[0].max() for b in bodies))

    # SDFs over the loop (P + 1 frames, for in-betweening the final drawing). The body is drawn straight from its frames
    # (its seam IoU is the loop finder's, ~0.93: the seam is just another step; blending two stride instances of a body
    # only frays the fast feet). The scarf, whose seam is looser, is blended over the loop's LAST 40 % with the same phase
    # one period earlier (weight 0 -> 1), so the drawing after the last is exactly the first and the cloth never jumps.
    if s0 - P < 0:
        raise SystemExit(f"the loop starts at frame {s0}: one period ({P}) before it is needed for the seamless blend")
    d_ink = [sdf(inks[s0 + j]) for j in range(P + 1)]
    d_scarf = []
    for j in range(P + 1):
        w = float(smoothstep((j / P - 0.6) / 0.4))
        d_scarf.append((1 - w) * sdf(scarves[s0 + j]) + w * sdf(scarves[s0 + j - P]) if w > 0 else sdf(scarves[s0 + j]))
    N = a.frames
    samp_i, samp_s = [], []
    for k in range(N):
        t = k * P / N; i = int(np.floor(t)); f = t - i
        samp_i.append((1 - f) * d_ink[i] + f * d_ink[i + 1])
        samp_s.append((1 - f) * d_scarf[i] + f * d_scarf[i + 1])
    # the lean (owner: 25-35 degrees, an assassin's glide, never an upright jog): measured head-over-pelvis per drawing,
    # then given from the ankles by a shear about the ground row (the feet stay planted, the whole body tips forward)
    lean0 = float(np.mean([lean_deg(np.clip(0.5 - d, 0, 1), ground) for d in samp_i]))
    shear = 0.0
    if a.lean > 0:
        shear = float(np.tan(np.radians(a.lean)) - np.tan(np.radians(lean0)))
        Ms = np.float32([[1, -shear, shear * ground], [0, 1, 0]])
        tilt = lambda d: cv2.warpAffine(d, Ms, (d.shape[1], d.shape[0]), flags=cv2.INTER_LINEAR, borderMode=cv2.BORDER_CONSTANT, borderValue=64.0)
        samp_i = [tilt(d) for d in samp_i]; samp_s = [tilt(d) for d in samp_s]
    lean1 = float(np.mean([lean_deg(np.clip(0.5 - d, 0, 1), ground) for d in samp_i]))
    # centre-of-mass lock: each drawing's body centroid onto the loop's mean column (sub-pixel)
    cxs = [centroid_x(np.clip(0.5 - d, 0, 1)) for d in samp_i]
    cx = float(np.mean(cxs))
    samp_i = [shift(d, cx - c) for d, c in zip(samp_i, cxs)]
    samp_s = [shift(d, cx - c) for d, c in zip(samp_s, cxs)]
    body_area = float(np.mean([(d < 0).sum() for d in samp_i]))

    Hs, Ws = frames[0].shape[:2]
    d_ready_i, d_ready_s, r_k = ready_from_still(Path(a.ready), body_area, ground, cx, (Hs, Ws))

    # crop: the union of every drawing (+ the ground row), padded by PAD OUTPUT pixels
    allc = [d < 0.5 for d in samp_i + samp_s + [d_ready_i, d_ready_s]]
    union = np.logical_or.reduce(allc)
    ys, xs = np.nonzero(union)
    y_top, y_bot = ys.min(), max(int(np.ceil(ground)), ys.max())
    PAD = 3
    scale = (a.height - 2 * PAD) / float(y_bot + 1 - y_top)
    m = int(np.ceil(PAD / scale)) + 1
    x0, y0, x1, y1 = xs.min() - m, y_top - m, xs.max() + m + 1, y_bot + m + 1
    if x0 < 0 or y0 < 0 or x1 > Ws or y1 > Hs:
        raise SystemExit(f"the figure plus its padding leaves the source frame ({x0},{y0},{x1},{y1} of {Ws}x{Hs}): a clipped source")
    W = int(round((x1 - x0) * scale)); H = a.height
    if W % 2:                                                  # even: the page shows it at half size on whole pixels
        W += 1; x1 = x0 + int(round(W / scale))
        if x1 > Ws:
            raise SystemExit("no room in the source frame to even out the frame width")
    # make the source box exactly W/scale x H/scale so the resample is uniform in x and y
    sx, sy = (x1 - x0) / W, (y1 - y0) / H
    box = (x0, y0, x1, y1)
    tiles = []
    for di, ds in list(zip(samp_i, samp_s)) + [(d_ready_i, d_ready_s)]:
        ci = render(di, 1.0 / ((sx + sy) / 2), box, (W, H))
        cs = render(ds, 1.0 / ((sx + sy) / 2), box, (W, H))
        tiles.append(compose(ci, cs))
    for i, t in enumerate(tiles):
        al = t[..., 3]
        if al[0].max() > 2 or al[-1].max() > 2 or al[:, 0].max() > 2 or al[:, -1].max() > 2:
            raise SystemExit(f"drawing {i} touches its frame border (a clipped silhouette)")
    strip = Image.new("RGBA", (W * N, H), (0, 0, 0, 0))
    for i in range(N):
        strip.paste(Image.fromarray(tiles[i], "RGBA"), (W * i, 0))
    ready = Image.fromarray(tiles[-1], "RGBA")
    out = Path(a.out); out.mkdir(parents=True, exist_ok=True)
    pb, rb = palette_png(strip), palette_png(ready)
    (out / "runner.png").write_bytes(pb)
    (out / "runner_ready.png").write_bytes(rb)
    b64 = len(base64.b64encode(pb)) + len(base64.b64encode(rb))
    # loop quality at the output: the last drawing to the first, against the mean drawing-to-drawing step
    outs = [(t[..., 3] > 127) for t in tiles[:N]]
    steps = [iou(outs[i], outs[(i + 1) % N]) for i in range(N)]
    # toe-off: a drawing whose ink still touches the ground row while the next one is airborne (the dust flecks kick up here)
    g = int(round((ground - y0) / sy))
    ink_out = [(t[..., 3] > 127) & (t[..., 0] < 80) for t in tiles[:N]]
    touch = [bool(m[max(0, g - 2):g + 1].any()) for m in ink_out]
    toe_off = [k for k in range(N) if touch[k] and not touch[(k + 1) % N]]
    info = {"frame_w": W, "frame_h": H, "frames": N, "cycle_s": a.cycle, "ground_row": round((ground - y0) / sy, 2),
            "source": {"run": Path(a.run).name, "ready": Path(a.ready).name, "period_frames": P, "start_frame": s0,
                       "seam_iou_source": round(seam, 4), "period_scores": {str(k): round(v, 4) for k, v in sorted(scores.items())},
                       "ready_scale": round(r_k, 4), "rule_rows": list(rule) if rule else None,
                       "lean_source_deg": round(lean0, 2), "lean_deg": round(lean1, 2), "shear": round(shear, 4)},
            "loop": {"step_iou_min": round(min(steps), 4), "step_iou_mean": round(float(np.mean(steps)), 4), "seam_step_iou": round(steps[-1], 4)},
            "toe_off": toe_off, "ground_touch": touch,
            "png_bytes": len(pb), "ready_bytes": len(rb), "data_uri_bytes": b64}
    (out / "runner.json").write_text(json.dumps(info, indent=1) + "\n")
    print(json.dumps({k: v for k, v in info.items() if k != "source"}), "\nsource:", json.dumps(info["source"]))
    if b64 > 30 * 1024:
        raise SystemExit(f"the loader art is {b64} bytes as data URIs: over the 30 KB budget")
    if a.unity:
        dst = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Menu"
        for f in ("runner.png", "runner_ready.png", "runner.json"):
            shutil.copyfile(out / f, dst / f)
        print("copied to", dst)
    if a.sheet:
        # review: every drawing at 1:1 (the page's 2x pixels) and 3x, on the Folio's vellum and on the gold veil
        rows = []
        for bg in ((0xF3, 0xE9, 0xDC), (0xF3, 0xC7, 0x7A)):
            row = Image.new("RGB", (W * (N + 1) + 4 * N, H), bg)
            for i, t in enumerate(tiles):
                im = Image.fromarray(t, "RGBA"); row.paste(im, (i * (W + 4), 0), im)
            rows.append(row)
        big = Image.new("RGB", (W * 3 * 6 + 50, H * 3), (0xF3, 0xE9, 0xDC))
        for j, i in enumerate((0, N // 6, 2 * N // 6, 3 * N // 6, 4 * N // 6, N)):
            im = Image.fromarray(tiles[i], "RGBA").resize((W * 3, H * 3), Image.Resampling.NEAREST)
            big.paste(im, (j * (W * 3 + 10), 0), im)
        sheet = Image.new("RGB", (max(rows[0].width, big.width), H * 2 + 10 + big.height + 10), (40, 40, 40))
        sheet.paste(rows[0], (0, 0)); sheet.paste(rows[1], (0, H + 5)); sheet.paste(big, (0, 2 * H + 15))
        sheet.save(a.sheet)
        print("sheet", a.sheet)


if __name__ == "__main__":
    main()
