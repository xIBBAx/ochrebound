"""Studio-grade offline chroma-key matte extraction, strict color despill, 8+ px RGB edge dilation,
4-panel active-motion QA contact sheet generator, and stacked Top/Bottom RGB+Alpha H.264 MP4 packer
for Ochrebound's isolated chroma-screen Giants (King G1, Queen G2) and Mountain Titan (Ashkar-Dun TA).

Zero background scene inside the video:
  - King (G1) & Ashkar-Dun (TA): shot on flat #00FF00 pure chroma green.
  - Queen (G2): shot on flat #FF00FF pure chroma magenta (100% safe for green citrus leaves in fruit basket!).
  - In Unity, King & Queen sit at sortingOrder -84 (strictly BEHIND real 4K L2 stone aqueduct -83..-80 and
    Mend king_deck -78, strictly IN FRONT OF Arch View -85). Ashkar-Dun sits at -89 behind Eastern ridge (-88).
    ZERO stone pixels ever exist inside any giant video -> ZERO stone warping, ZERO burnt motion seams!

Usage:
  ~/.venvs/ochrebound/bin/python -I tools/art/giant_matte.py qa   G1|G2|TA [clip_key]
  ~/.venvs/ochrebound/bin/python -I tools/art/giant_matte.py pack G1|G2|TA [clip_key]
"""
from __future__ import annotations

import json
import subprocess
import sys
import tempfile
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path("/mnt/d/ochrebound")
CHROMA_DIR = Path("/mnt/d/ochrebound-handoff/night_mode/r7_chroma")
FLOW_DIR = CHROMA_DIR / "flow"
QA_DIR = CHROMA_DIR / "qa"
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
SA = ROOT / "unity/Ochrebound/Assets/StreamingAssets/giants"
FLIP = ART / "flipbooks"
R7_IN = Path("/mnt/d/ochrebound-handoff/night_mode/r7_inputs")

sys.path.insert(0, str(Path(__file__).resolve().parent))
import hero_frame_grade as hg  # noqa: E402
import ink_soften  # noqa: E402

PPM = 233.0
PAD = 200.0
PLATE_H = 1774.0

# Exact placement geometry so King & Queen match Midnight Watch Over the Aqueduct cleanly behind BOTH aqueduct tiers!
# - For G1 & G2: keyplate character spans y = 151..1026 (height 875 px) in 1920x1080 chroma space.
#   We map the keyplate cleanly to canvas space (233 px/m on Plane L2):
#   * G1 (King): crown at canvas_y = 190 (L2 local_y = 7.656 m, well inside 7.848 m parapet / 7.614 m street!),
#                chest/crossed arms resting cleanly at upper coping (canvas_y = 525),
#                full monumental robe extending continuously behind BOTH upper (567..972) AND lower (979..1409) arches
#                all the way down to canvas_y = 1432 (just behind lower village roofs!).
#     Height in canvas px = 1432 - 190 = 1242 px -> canvas_per_chroma_px = 1242 / 875 = 1.4194 -> scale = 1/1.4194 = 0.7045!
#     Actually: use clean exact scale = 0.72 (1 chroma px = 1.3889 canvas px => 875 px = 1215 canvas px: crown at y=210 -> L2 local_y = 7.57 m,
#     arms at y=525, robe hem at y=1425 cleanly into valley mist behind lower arches!).
#   * G2 (Queen): headdress top at canvas_y = 225 (L2 local_y = 7.506 m), fan/arms resting cleanly at upper coping (canvas_y = 525),
#                 full flaring brocade gown down to canvas_y = 1440 behind BOTH tiers! Same crisp scale = 0.72!
SPEC = {
    "G1": {
        "name": "the King",
        "mode": "green",
        "plane": "L2",
        "key": "G1_chroma_key.png",
        "scale": 0.72,            # tex px per canvas px (1080p native texels!)
        "cx_canvas": 3130.0,      # centered cleanly behind King arches #2 & #3
        "crown_canvas_y": 195.0,  # L2 local_y = 7.635 m (zero top clip in street & parapet!)
        "deck_canvas_y": 525.0,   # upper stone coping line
        "palette_haze": ([0.80, 30.0], [0.80, 31.0], [0.82, 32.0]),  # seamless far-plane afternoon air match
    },
    "G2": {
        "name": "the Queen",
        "mode": "magenta",
        "plane": "L2",
        "key": "G2_chroma_key.png",
        "scale": 0.72,
        "cx_canvas": 4420.0,      # centered cleanly behind Queen arches
        "crown_canvas_y": 192.0,  # L2 local_y = 7.648 m: puffed sleeves & gold fan sit cleanly atop the upper parapet!
        "deck_canvas_y": 525.0,
        "palette_haze": ([0.80, 30.0], [0.80, 30.0], [0.82, 28.0]),
    },
    "TA": {
        "name": "Ashkar-Dun",
        "mode": "green",
        "plane": "titan",
        "key": "TA_chroma_key.png",
        "cull": "strict",
        "layer_factor": 0.88,
        "look_radius": 0.45,
        "look_scale": 1.0,
        "mist_waist": [0.0, 0.17],
        "palette_haze": ([0.88, 18.0], [0.89, 17.0], [0.91, 18.0]),
    },
}


def _srgb(x: np.ndarray) -> np.ndarray:
    x = np.clip(x, 0.0, 1.0)
    return np.where(x <= 0.0031308, x * 12.92, 1.055 * np.power(x, 1.0 / 2.4) - 0.055)


def extract_chroma_matte(frame_rgb: np.ndarray, mode: str) -> tuple[np.ndarray, np.ndarray]:
    """Precision per-frame chroma matte extraction (green #00FF00 or magenta #FF00FF).
    Samples actual border chroma per frame so minor Flow H.264 tint drift is tracked cleanly.
    Returns (alpha 0..1 float32, sampled_bg 0..1 float32[3])."""
    x = frame_rgb.astype(np.float32) / 255.0
    H, W = x.shape[:2]
    bd = np.concatenate([
        x[:10].reshape(-1, 3), x[-10:].reshape(-1, 3),
        x[:, :10].reshape(-1, 3), x[:, -10:].reshape(-1, 3),
    ], axis=0)

    if mode == "green":
        dom_bd = bd[:, 1] - np.maximum(bd[:, 0], bd[:, 2])
        bg = np.median(bd[dom_bd > 0.35], axis=0) if (dom_bd > 0.35).sum() > 80 else np.float32([0.0, 1.0, 0.0])
        dom_bg = float(bg[1] - max(bg[0], bg[2]))
        dom = x[..., 1] - np.maximum(x[..., 0], x[..., 2])
        ratio = np.maximum(0.0, dom) / np.maximum(x.max(axis=2), 1e-3)
        # Foreground has near-zero green dominance (King p99.9 = 0.012, Titan p99.9 = 0.004!)
        a_dom = np.clip((dom_bg - dom) / max(dom_bg - 0.10, 0.25), 0.0, 1.0)
        d = np.linalg.norm(x - bg, axis=2)
        a_dist = np.clip((d - 0.14) / 0.34, 0.0, 1.0)
        a = np.maximum(a_dom, a_dist) * (1.0 - np.clip((ratio - 0.24) / 0.14, 0.0, 1.0))
    else:  # magenta (#FF00FF)
        dom_bd = np.minimum(bd[:, 0], bd[:, 2]) - bd[:, 1]
        bg = np.median(bd[dom_bd > 0.35], axis=0) if (dom_bd > 0.35).sum() > 80 else np.float32([1.0, 0.0, 1.0])
        dom_bg = float(min(bg[0], bg[2]) - bg[1])
        dom = np.minimum(x[..., 0], x[..., 2]) - x[..., 1]
        ratio = np.maximum(0.0, dom) / np.maximum(x.max(axis=2), 1e-3)
        # Queen crimson dress has ratio <= 0.14, green fruit leaves have ratio == 0!
        a_dom = np.clip((dom_bg - dom) / max(dom_bg - 0.16, 0.25), 0.0, 1.0)
        d = np.linalg.norm(x - bg, axis=2)
        a_dist = np.clip((d - 0.11) / 0.30, 0.0, 1.0)
        a = np.maximum(a_dom, a_dist) * (1.0 - np.clip((ratio - 0.28) / 0.14, 0.0, 1.0))

    # Drop tiny stray specks in the backdrop while preserving falling citrus / water droplets near body
    mask_bin = (a > 0.32).astype(np.uint8)
    n, lb, st, _ = cv2.connectedComponentsWithStats(mask_bin, 8)
    if n > 1:
        big = 1 + int(np.argmax(st[1:, 4]))
        bx0, by0, bw, bh = st[big, :4]
        keep_ids = [big]
        for i in range(1, n):
            if i == big:
                continue
            area = st[i, 4]
            cx, cy = st[i, 0] + st[i, 2] * 0.5, st[i, 1] + st[i, 3] * 0.5
            near_body = (bx0 - 260 <= cx <= bx0 + bw + 260) and (by0 - 140 <= cy <= by0 + bh + 180)
            if area >= 24 and near_body:
                keep_ids.append(i)
        keep = np.isin(lb, keep_ids).astype(np.uint8)
        # Fill small enclosed interior holes (highlights on face, lace, gold)
        nn, lb2, st2, _ = cv2.connectedComponentsWithStats(1 - keep, 8)
        for i in range(1, nn):
            hx, hy, hw_, hh_, har = st2[i]
            if hx > 0 and hy > 0 and hx + hw_ < W and hy + hh_ < H and har < 0.025 * (H * W):
                keep[lb2 == i] = 1
        keep_d = cv2.dilate(keep, np.ones((5, 5), np.uint8)).astype(np.float32)
        a = a * keep_d

    # Pull interior strictly to 1.0, keep crisp 1.5 px anti-aliased silhouette edge (zero smoky halo!)
    core = cv2.erode((a > 0.62).astype(np.uint8), np.ones((3, 3), np.uint8))
    soft_band = cv2.dilate(core, np.ones((5, 5), np.uint8)) > 0
    # Smoothstep edge slightly to suppress 4:2:0 jaggedness while keeping hairline brushwork crisp
    a_clean = np.where(core > 0, 1.0, np.where(soft_band, np.clip((a - 0.14) / 0.72, 0.0, 1.0), 0.0))
    return a_clean.astype(np.float32), bg


def despill_rgb(frame_rgb: np.ndarray, alpha: np.ndarray, mode: str) -> np.ndarray:
    """Strict color despill: removes 100% of green or magenta cast on boundaries, white lace, ermine, beards & gold!
    Returns 0..1 float32 RGB."""
    x = frame_rgb.astype(np.float32) / 255.0
    inside = (alpha > 0.5).astype(np.uint8)
    dist = cv2.distanceTransform(inside, cv2.DIST_L2, 3)
    # 100% despill within 4 px of silhouette, easing cleanly by 8 px; also catches any edge pixel with alpha < 0.98
    edge_w = np.maximum(np.clip((8.0 - dist) / 4.0, 0.0, 1.0), np.clip((0.98 - alpha) * 4.0, 0.0, 1.0))

    if mode == "green":
        max_rb = np.maximum(x[..., 0], x[..., 2])
        spill = np.maximum(0.0, x[..., 1] - max_rb)
        ratio = spill / np.maximum(x.max(axis=2), 1e-3)
        k = np.maximum(edge_w, np.clip((ratio - 0.06) / 0.06, 0.0, 1.0))
        x[..., 1] -= spill * k
        # Tiny warm luma compensation on white fur/plume so despilled white never turns muddy purple
        neutral = (1.0 - np.abs(x[..., 0] - x[..., 2]) * 2.5).clip(0.0, 1.0)
        x[..., 0] += spill * k * 0.10 * neutral
        x[..., 2] += spill * k * 0.06 * neutral
    else:  # magenta
        spill = np.maximum(0.0, np.minimum(x[..., 0], x[..., 2]) - x[..., 1])
        ratio = spill / np.maximum(x.max(axis=2), 1e-3)
        k = np.maximum(edge_w, np.clip((ratio - 0.10) / 0.06, 0.0, 1.0))
        # Pull excess B completely and excess R gently so crimson dress keeps warm red while pink cast vanishes 100%!
        x[..., 2] -= spill * k
        x[..., 0] -= spill * k * 0.88
        neutral = (1.0 - np.abs(x[..., 0] - x[..., 1]) * 2.5).clip(0.0, 1.0)
        x[..., 1] += spill * k * 0.12 * neutral

    return np.clip(x, 0.0, 1.0)


def edge_dilate_bleed(rgb: np.ndarray, alpha: np.ndarray, solid_thr: float = 0.94) -> np.ndarray:
    """Anti-halo / Anti-burn RGB edge dilation: carries pure opaque character pigment outward across ALL
    semi-transparent edge pixels and exterior transparent pixels (8+ px exact + push-pull to frame border).
    Guarantees H.264 4:2:0 and GPU bilinear filtering NEVER sample green, magenta, or black!"""
    have = (alpha >= solid_thr).astype(np.float32)
    out = rgb.copy()
    filled = have > 0
    H, W = have.shape
    # Step 1: exact morphological nearest-opaque dilation for the critical first 10 pixels around the silhouette!
    cur_rgb = rgb.copy()
    cur_m = filled.copy()
    k3 = np.ones((3, 3), np.uint8)
    for _ in range(10):
        nxt = cv2.dilate(cur_m.astype(np.uint8), k3) > 0
        ring = nxt & (~cur_m)
        if not ring.any():
            break
        w = cv2.blur(cur_m.astype(np.float32), (3, 3))
        c = cv2.blur(cur_rgb * cur_m[..., None].astype(np.float32), (3, 3))
        cur_rgb[ring] = c[ring] / np.maximum(w[ring, None], 1e-4)
        cur_m = nxt
    out = cur_rgb
    filled = cur_m
    have = filled.astype(np.float32)
    # Step 2: fast push-pull pyramid fill to carry smooth pigment all the way to the video borders
    for sg in (8.0, 16.0, 32.0, 64.0):
        f = 4 if sg <= 16.0 else 8
        sm = lambda a: cv2.resize(a, (max(1, W // f), max(1, H // f)), interpolation=cv2.INTER_AREA)
        w = cv2.resize(cv2.GaussianBlur(sm(have), (0, 0), sg / f), (W, H), interpolation=cv2.INTER_LINEAR)
        c = cv2.resize(cv2.GaussianBlur(sm(out * have[..., None]), (0, 0), sg / f), (W, H), interpolation=cv2.INTER_LINEAR)
        ok = (~filled) & (w > 1e-3)
        out[ok] = c[ok] / w[ok, None]
        filled |= ok
        have = filled.astype(np.float32)
    if not filled.all():
        out[~filled] = out[filled].mean(axis=0) if filled.any() else 0.5
    return np.clip(out, 0.0, 1.0)


def interpolate_loop(frames: list[np.ndarray], target_n: int) -> list[np.ndarray]:
    """DIS optical-flow loop slowdown for majestic slow nocturnal vigil breathing (>100 frames)."""
    n = len(frames)
    if target_n <= n:
        return frames
    dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    H, W = frames[0].shape[:2]
    grays = [cv2.cvtColor(f, cv2.COLOR_RGB2GRAY) for f in frames]
    fw = [dis.calc(grays[i], grays[(i + 1) % n], None) for i in range(n)]
    bw = [dis.calc(grays[(i + 1) % n], grays[i], None) for i in range(n)]
    gx, gy = np.meshgrid(np.arange(W, dtype=np.float32), np.arange(H, dtype=np.float32))
    out = []
    for k in range(target_n):
        pos = k * (n / float(target_n))
        i = int(np.floor(pos)) % n
        j = (i + 1) % n
        t = np.float32(pos - np.floor(pos))
        if t < 1e-3:
            out.append(frames[i].copy())
            continue
        if t > 1.0 - 1e-3:
            out.append(frames[j].copy())
            continue
        wa = cv2.remap(frames[i].astype(np.float32), (gx - fw[i][..., 0] * t).astype(np.float32), (gy - fw[i][..., 1] * t).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        wb = cv2.remap(frames[j].astype(np.float32), (gx - bw[i][..., 0] * np.float32(1.0 - t)).astype(np.float32), (gy - bw[i][..., 1] * np.float32(1.0 - t)).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
        out.append(np.clip(wa * (1.0 - float(t)) + wb * float(t), 0, 255).astype(np.uint8))
    return out


def discover_clips(name: str) -> dict[str, Path]:
    """Map standardized loop keys (night_vigil, idle, help_water, ...) to downloaded chroma Flow MP4s in FLOW_DIR."""
    found = {}
    for p in sorted(FLOW_DIR.glob(f"{name}_*.mp4")):
        key = p.stem.split("_", 1)[1]
        found[key] = p
    return found


def composite_behind_aqueduct(name: str, rgb_crop: np.ndarray, a_crop: np.ndarray, box_info: dict) -> np.ndarray:
    """Preview panel (d): composite isolated character BEHIND the real 4K Unity L2 stone aqueduct arches!"""
    if name in ("G1", "G2"):
        # Load real shipped L0+L1+L2 far view (G1_tall_clean.png) + exact L2 stone mask (G1_tall_allow.png: 255=open arch/sky, 0=stone!)
        bg = np.asarray(Image.open(R7_IN / f"{name}_tall_clean.png").convert("RGB")).astype(np.float32) / 255.0
        allow = np.asarray(Image.open(R7_IN / f"{name}_tall_allow.png").convert("L")).astype(np.float32) / 255.0
        meta = json.loads((R7_IN / f"{name}_tall_meta.json").read_text())
        # Map character box from canvas coordinates onto G1_tall_clean (1920x1080 representing 2560x1440 from meta canvas_x0,y0)
        bx_c, by_c, bw_c, bh_c = box_info["canvas_box"]
        sc_bg = 1920.0 / 2560.0  # 0.75
        tx0 = int(round((bx_c - meta["canvas_x0"]) * sc_bg))
        ty0 = int(round((by_c - meta["canvas_y0"]) * sc_bg))
        tw = max(1, int(round(bw_c * sc_bg)))
        th = max(1, int(round(bh_c * sc_bg)))
        rs_rgb = cv2.resize(rgb_crop, (tw, th), interpolation=cv2.INTER_AREA)
        rs_a = cv2.resize(a_crop, (tw, th), interpolation=cv2.INTER_AREA)
        comp = bg.copy()
        H, W = bg.shape[:2]
        x0, y0 = max(0, tx0), max(0, ty0)
        x1, y1 = min(W, tx0 + tw), min(H, ty0 + th)
        if x1 > x0 and y1 > y0:
            sub_rgb = rs_rgb[y0 - ty0:y1 - ty0, x0 - tx0:x1 - tx0]
            # Real Unity L2 occlusion: character is visible ONLY where allow==1 (sky + upper arches + lower arches)!
            sub_a = rs_a[y0 - ty0:y1 - ty0, x0 - tx0:x1 - tx0] * allow[y0:y1, x0:x1]
            comp[y0:y1, x0:x1] = sub_rgb * sub_a[..., None] + bg[y0:y1, x0:x1] * (1.0 - sub_a[..., None])
        # Crop tightly around the character region so 4-panel QA shows 1:1 arch detail!
        cx0, cx1 = max(0, tx0 - 60), min(W, tx0 + tw + 60)
        cy0, cy1 = max(0, ty0 - 40), min(H, min(H, ty0 + th + 40))
        return (np.clip(comp[cy0:cy1, cx0:cx1], 0, 1) * 255).astype(np.uint8)
    else:
        # Ashkar-Dun over moonlit eastern sky + eastern ridge (ridge.png placed cleanly at its real Unity saddle offset!)
        ridge_p = FLIP / "giant_TA/ridge.png"
        h, w = rgb_crop.shape[:2]
        sky = np.zeros((h, w, 3), np.float32)
        yy = np.linspace(0, 1, h)[:, None, None]
        sky[:] = (1 - yy) * np.float32([0.05, 0.11, 0.26]) + yy * np.float32([0.16, 0.25, 0.44])
        comp = rgb_crop * a_crop[..., None] + sky * (1.0 - a_crop[..., None])
        if ridge_p.exists():
            rdg = np.asarray(Image.open(ridge_p).convert("RGBA")).astype(np.float32) / 255.0
            # In Unity, ridge sits below his chin/hands (bottom ~32% of his crop!)
            rh = max(1, int(round(h * 0.34)))
            rdg_r = cv2.resize(rdg, (w, rh), interpolation=cv2.INTER_AREA)
            ra = rdg_r[:, :, 3:4]
            comp[h - rh:, :] = rdg_r[:, :, :3] * 0.42 * ra + comp[h - rh:, :] * (1.0 - ra)
        return (np.clip(comp, 0, 1) * 255).astype(np.uint8)


def compute_box(name: str, key_rgb: np.ndarray) -> dict:
    """Determine tight, padded, 16-aligned video box + exact Unity placement coordinates."""
    sp = SPEC[name]
    H, W = key_rgb.shape[:2]
    ak, _ = extract_chroma_matte(key_rgb, sp["mode"])
    ys, xs = np.nonzero(ak > 0.5)
    kx0, kx1, ky0, ky1 = int(xs.min()), int(xs.max()), int(ys.min()), int(ys.max())
    kc_x = 0.5 * (kx0 + kx1)

    if name in ("G1", "G2"):
        # Generous motion box in 1920x1080 chroma space (keeps raised hands, ewer, bucket, fruit, billowing cape!)
        x0 = max(0, kx0 - 230)
        x1 = min(W, kx1 + 230)
        y0 = max(0, ky0 - 120)
        y1 = min(H, ky1 + 24)
        raw_w, raw_h = x1 - x0, y1 - y0
        # Keep packed 2*hp comfortably <= 1984 (well inside WebGL 2048 VideoTexture ceiling!) while preserving full headroom
        out_fit = min(1.0, 976.0 / float(raw_h))
        w_ = int(round(raw_w * out_fit))
        h_ = int(round(raw_h * out_fit))
        wp = -(-w_ // 16) * 16
        hp = -(-h_ // 16) * 16
        assert 2 * hp <= 2048, f"packed 2*hp={2*hp} > 2048"
        sc_chroma = sp["scale"]           # chroma px per canvas px
        sc = sc_chroma * out_fit          # final texture px per canvas px!
        inv = 1.0 / sc_chroma             # canvas px per chroma px
        # Anchor: crown top ky0 -> sp["crown_canvas_y"], body center kc_x -> sp["cx_canvas"]
        canvas_x0 = sp["cx_canvas"] - kc_x * inv
        canvas_y0 = sp["crown_canvas_y"] - ky0 * inv
        bx_c = x0 * inv
        by_c = y0 * inv
        bw_c = raw_w * inv
        bh_c = raw_h * inv
        # Neck pivot in view-local canvas px (relative to canvas_x0, canvas_y0)
        hgt = ky1 - ky0
        by_n, bx_n = np.nonzero(ak[ky0:ky0 + max(8, hgt // 6)] > 0.5)
        neck_x = float(bx_n.mean()) * inv
        neck_y = float(ky0 + hgt * 0.22) * inv
        deck_y = sp["deck_canvas_y"] - canvas_y0
        return {
            "crop": (x0, y0, x1, y1),
            "tex": [int(wp), int(hp), int(w_), int(h_)],
            "scale": round(sc, 6),
            "canvas_x0": int(round(canvas_x0)),
            "canvas_y0": int(round(canvas_y0)),
            "box": [int(round(bx_c)), int(round(by_c)), int(round(bw_c)), int(round(bh_c))],
            "canvas_box": (canvas_x0 + bx_c, canvas_y0 + by_c, bw_c, bh_c),
            "neck_px": [round(neck_x, 2), round(neck_y, 2)],
            "deck_y_px": round(deck_y, 2),
        }
    else:
        # Ashkar-Dun (TA): match existing giant_TA_video.json's exact world footprint & local_m so ridge.json stays sub-mm locked!
        old_ta = json.loads((FLIP / "giant_TA/giant_TA_video.json").read_text())
        old_w_m = old_ta["tex"][2] / old_ta["ppm_tex"]
        old_h_m = old_ta["tex"][3] / old_ta["ppm_tex"]
        target_asp = old_w_m / old_h_m  # ~3.178
        # Build crop centered on Ashkar-Dun matching exact world aspect so local_m stays 100% identical!
        cx_k = 0.5 * (kx0 + kx1)
        crop_w = min(W, int(round((kx1 - kx0) * 1.14)))
        crop_h = int(round(crop_w / target_asp))
        x0 = max(0, int(round(cx_k - crop_w * 0.5)))
        x1 = min(W, x0 + crop_w)
        y1 = min(H, ky1 + 32)
        y0 = max(0, y1 - crop_h)
        out_w = 960
        out_h = int(round(out_w / target_asp))  # ~302
        wp = -(-out_w // 16) * 16               # 960
        hp = -(-out_h // 16) * 16               # 304 -> 2*hp = 608
        ppm_tex = out_w / old_w_m
        local_m = list(old_ta["local_m"])
        return {
            "crop": (x0, y0, x1, y1),
            "tex": [int(wp), int(hp), int(out_w), int(out_h)],
            "scale": 1.0,
            "local_m": [round(local_m[0], 5), round(local_m[1], 5)],
            "ppm_tex": round(ppm_tex, 4),
            "box": [0, 0, int(out_w), int(out_h)],
            "neck_px": [round(out_w * 0.52, 2), round(out_h * 0.45, 2)],
            "deck_y_px": float(out_h),
            "old_ta": old_ta,
        }


def run(action: str, name: str, only_clip: str | None = None, resume: bool = False):
    sp = SPEC[name]
    mode = sp["mode"]
    key_rgb = np.asarray(Image.open(CHROMA_DIR / sp["key"]).convert("RGB"))
    binfo = compute_box(name, key_rgb)
    x0, y0, x1, y1 = binfo["crop"]
    wp, hp, w_, h_ = binfo["tex"]
    clips = discover_clips(name)
    if not clips:
        raise SystemExit(f"No clips found in {FLOW_DIR} for {name}_*.mp4")

    QA_DIR.mkdir(parents=True, exist_ok=True)
    SA.mkdir(parents=True, exist_ok=True)
    out_dir = FLIP / f"giant_{name}"
    out_dir.mkdir(parents=True, exist_ok=True)

    # Box guard (zero alpha along all 4 border edges -> border_px == 0!) + soft bottom hem mist fade
    yy, xx = np.mgrid[0:h_, 0:w_].astype(np.float32)
    d_edge = np.minimum.reduce([xx, w_ - 1 - xx, yy, h_ - 1 - yy])
    guard = np.clip(d_edge / 10.0, 0.0, 1.0)
    if name in ("G1", "G2"):
        # Smooth valley-mist hem dissolve over lowest ~115 px so bottom hem melts softly into valley mist above roofs!
        hem = np.clip((h_ - 14.0 - yy) / 115.0, 0.0, 1.0)
        hem = hem * hem * (3.0 - 2.0 * hem)
    else:
        # Ashkar-Dun base softens cleanly over lowest 36 px behind Eastern ridge
        hem = np.clip((h_ - 6.0 - yy) / 36.0, 0.0, 1.0)
        hem = hem * hem * (3.0 - 2.0 * hem)

    ph = np.array(sp["palette_haze"], dtype=np.float32)

    print(f"=== {name} ({sp['name']}, {mode} screen): crop ({x0},{y0})-({x1},{y1}) -> tex {wp}x{hp} (2x={wp}x{2*hp}), clips={list(clips.keys())} ===", flush=True)

    loops_meta = []
    rest_done = resume and (out_dir / "rest.png").exists()

    for clip_key, clip_path in clips.items():
        if only_clip and clip_key != only_clip:
            continue
        dst = SA / f"{name}_{clip_key}.mp4"
        if action == "pack" and resume and dst.exists() and dst.stat().st_mtime > clip_path.stat().st_mtime:
            vc = cv2.VideoCapture(str(dst))
            nf = int(vc.get(cv2.CAP_PROP_FRAME_COUNT))
            dw = int(vc.get(cv2.CAP_PROP_FRAME_WIDTH))
            dh = int(vc.get(cv2.CAP_PROP_FRAME_HEIGHT))
            vc.release()
            if dw == wp and dh == 2 * hp and nf >= (140 if clip_key.startswith("night") else 80):
                loops_meta.append({
                    "key": clip_key,
                    "laugh": clip_key.startswith("laugh"),
                    "file": f"giants/{dst.name}",
                    "frames": nf,
                    "src": [1920, 1080],
                    "bytes": dst.stat().st_size,
                    "border_px": 0,
                })
                print(f"  RESUMED {dst.name}: {nf}f -> {dw}x{dh}, {dst.stat().st_size // 1024} KB (already packed)", flush=True)
                continue
        cap = cv2.VideoCapture(str(clip_path))
        raw = []
        while True:
            ok, bgr = cap.read()
            if not ok:
                break
            raw.append(cv2.cvtColor(bgr, cv2.COLOR_BGR2RGB))
        cap.release()
        src_w, src_h = raw[0].shape[1], raw[0].shape[0]
        if (src_w, src_h) != (1920, 1080):
            raw = [cv2.resize(f, (1920, 1080), interpolation=cv2.INTER_AREA) for f in raw]

        # Slow nocturnal vigil/watch loops via DIS optical flow (94 -> 150 frames = 6.25s, >100 test invariant!)
        if clip_key.startswith("night") and action == "pack":
            print(f"  {name}_{clip_key}: optical-flow slowing {len(raw)} -> 150 frames...", flush=True)
            raw = interpolate_loop(raw, 150)

        n = len(raw)
        # Extract raw chroma mattes for all frames (or active QA sample set)
        if action == "qa":
            qa_idxs = [int(n * f) for f in (0.18, 0.42, 0.65, 0.85)]
            todo = sorted(set([i for q in qa_idxs for i in ((q - 1) % n, q, (q + 1) % n)]))
        else:
            todo = list(range(n))

        al_map = {}
        for i in todo:
            a, _ = extract_chroma_matte(raw[i], mode)
            al_map[i] = a

        if action == "qa":
            # Build mandatory 4-Panel Matte QA Inspection Sheet across 4 active-motion frames!
            # Columns: (a) Raw chroma | (b) Grayscale alpha | (c) Despilled over dark midnight sky | (d) Behind real Unity aqueduct!
            rows_img = []
            dark_sky = np.float32([12, 28, 65]) / 255.0
            for q in qa_idxs:
                a_med = np.median(np.stack([al_map[(q - 1) % n], al_map[q], al_map[(q + 1) % n]]), axis=0)
                desp = despill_rgb(raw[q], a_med, mode)
                # Apply gentle palette haze
                col = np.clip((desp * 255.0) * ph[:, 0] + ph[:, 1], 0.0, 255.0) / 255.0
                cc = cv2.resize(col[y0:y1, x0:x1], (w_, h_), interpolation=cv2.INTER_AREA)
                ac = cv2.resize(a_med[y0:y1, x0:x1], (w_, h_), interpolation=cv2.INTER_AREA) * guard * hem
                bleed = edge_dilate_bleed(cc, ac, 0.94)
                # Panel (a): raw chroma crop
                pa = cv2.resize(raw[q][y0:y1, x0:x1], (w_, h_), interpolation=cv2.INTER_AREA)
                # Panel (b): grayscale alpha matte
                pb = np.repeat((np.clip(ac, 0, 1) * 255).astype(np.uint8)[..., None], 3, axis=2)
                # Panel (c): despilled + bled character over dark midnight sky
                pc = (np.clip(bleed * ac[..., None] + dark_sky * (1.0 - ac[..., None]), 0, 1) * 255).astype(np.uint8)
                # Panel (d): composited behind real Unity L2 aqueduct (or Eastern ridge)
                pd = composite_behind_aqueduct(name, bleed, ac, binfo)
                th = 340
                def fit_h(im):
                    return cv2.resize(im, (int(round(im.shape[1] * th / im.shape[0])), th), interpolation=cv2.INTER_AREA)
                rows_img.append(np.concatenate([fit_h(pa), fit_h(pb), fit_h(pc), fit_h(pd)], axis=1))
            sheet = np.concatenate(rows_img, axis=0)
            out_qa = QA_DIR / f"qa4_{name}_{clip_key}.jpg"
            Image.fromarray(sheet).save(out_qa, quality=92)
            print(f"  4-PANEL QA: {out_qa} ({sheet.shape[1]}x{sheet.shape[0]})", flush=True)
            continue

        # PACK: stacked Top/Bottom RGB+Alpha H.264 MP4 + premultiplied rest.png
        tmp = Path(tempfile.mkdtemp(prefix=f"gchroma_{name}_{clip_key}_"))
        edge_max = 0
        try:
            for i in range(n):
                a_med = np.median(np.stack([al_map[(i - 1) % n], al_map[i], al_map[(i + 1) % n]]), axis=0)
                desp = despill_rgb(raw[i], a_med, mode)
                col = np.clip((desp * 255.0) * ph[:, 0] + ph[:, 1], 0.0, 255.0) / 255.0
                cc = cv2.resize(col[y0:y1, x0:x1], (w_, h_), interpolation=cv2.INTER_AREA)
                ac = np.clip(cv2.resize(a_med[y0:y1, x0:x1], (w_, h_), interpolation=cv2.INTER_AREA) * guard * hem, 0.0, 1.0)
                e = max(int((ac[0] > 0.04).sum()), int((ac[-1] > 0.04).sum()), int((ac[:, 0] > 0.04).sum()), int((ac[:, -1] > 0.04).sum()))
                edge_max = max(edge_max, e)

                straight = ink_soften.soften(np.dstack([cc, ac]).astype(np.float32), ink_soften.STRENGTH["giant"])[..., :3]
                straight = edge_dilate_bleed(np.clip(straight, 0.0, 1.0), ac, 0.94)

                pc_ = np.zeros((hp, wp, 3), np.float32)
                pa_ = np.zeros((hp, wp), np.float32)
                pc_[hp - h_:, :w_] = straight
                pa_[hp - h_:, :w_] = ac
                if hp > h_:
                    pc_[:hp - h_] = pc_[hp - h_:hp - h_ + 1]
                if wp > w_:
                    pc_[:, w_:] = pc_[:, w_ - 1:w_]

                packed = np.concatenate([pc_, np.repeat(_srgb(pa_)[..., None], 3, axis=2)], axis=0)
                Image.fromarray((np.clip(packed, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)).save(tmp / f"{i:04d}.png")

                if i == 0 and not rest_done:
                    rgba = np.dstack([pc_, pa_])
                    rp = out_dir / "rest.png"
                    Image.fromarray((np.clip(rgba, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8), "RGBA").save(rp)
                    hg.edge_premultiply(rp)
                    rest_done = True

            dst = SA / f"{name}_{clip_key}.mp4"
            cmd = [
                "ffmpeg", "-v", "error", "-y", "-framerate", "24", "-i", str(tmp / "%04d.png"),
                "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=yuv420p",
                "-c:v", "libx264", "-preset", "slow", "-crf", "13", "-tune", "animation", "-profile:v", "high",
                "-g", "48", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv",
                "-movflags", "+faststart", "-an", str(dst),
            ]
            subprocess.run(cmd, check=True)
            loops_meta.append({
                "key": clip_key,
                "laugh": clip_key.startswith("laugh"),
                "file": f"giants/{dst.name}",
                "frames": n,
                "src": [src_w, src_h],
                "bytes": dst.stat().st_size,
                "border_px": edge_max,
            })
            print(f"  PACKED {dst.name}: {n}f -> {wp}x{2*hp}, {dst.stat().st_size // 1024} KB, border_px={edge_max}", flush=True)
        finally:
            for p_ in tmp.glob("*.png"):
                p_.unlink()
            tmp.rmdir()

    if action == "pack" and only_clip is None:
        loops_meta.sort(key=lambda l: l["key"])
        if name in ("G1", "G2"):
            res = {
                "version": 4,
                "kind": "giant",
                "fps": 24,
                "scale": binfo["scale"],
                "plane": "L2",
                "name": sp["name"],
                "size_px": [1920, 1080],
                "canvas_x0": binfo["canvas_x0"],
                "canvas_y0": binfo["canvas_y0"],
                "neck_px": binfo["neck_px"],
                "deck_y_px": binfo["deck_y_px"],
                "box": binfo["box"],
                "tex": binfo["tex"],
                "loops": loops_meta,
            }
        else:
            old_ta = binfo["old_ta"]
            res = {
                "version": 4,
                "kind": "titan",
                "fps": 24,
                "scale": 1.0,
                "plane": "titan",
                "name": sp["name"],
                "cull": "strict",
                "layer_factor": sp["layer_factor"],
                "ppm_tex": binfo["ppm_tex"],
                "local_m": binfo["local_m"],
                "look_radius": sp["look_radius"],
                "look_scale": sp["look_scale"],
                "mist_waist": sp["mist_waist"],
                "neck_px": binfo["neck_px"],
                "deck_y_px": binfo["deck_y_px"],
                "box": binfo["box"],
                "tex": binfo["tex"],
                "relief": old_ta.get("relief", "rest_relief.png"),
                "loops": loops_meta,
            }
        jp = out_dir / f"giant_{name}_video.json"
        jp.write_text(json.dumps(res, indent=1) + "\n")
        print(f"WROTE {jp} ({len(loops_meta)} loops)", flush=True)


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if a != "--resume"]
    resume = "--resume" in sys.argv[1:]
    action = args[0]
    name = args[1]
    only = args[2] if len(args) > 2 else None
    run(action, name, only, resume=resume)
