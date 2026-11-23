"""Test A (owner, 23 Nov): the visual identity audit of the living Old Quarter, on real Unity captures.

    ~/.venvs/ochrebound/bin/python -I tools/qa/audit_a.py [--shots D:/ochrebound-tools/um] [--out captures/qa/audit_a]

1. palette contract: semantic roles sampled with reference-to-game's own sampler (r2g palette) on the owner's
   reference_target.png and at the same painted spot in the hero-frame capture; CIEDE2000 per role
2. the near street across both seams: roles on the stitched plate vs the capture at the same world point (the street
   plane moves 1:1 with the camera, so the mapping is exact)
3. seams: the bridge's top edge just left and right of each seam (px step) and the colour step across the seam line
4. blotches: dark, unhazed scraps on every far plane (the detector used to remove them) and parallax gaps along the
   whole street (gap_scan); 0 = pass
5. side-by-side sheets with r2g compare (reference | implementation) for Panel 1, seam 1-2, seam 2-3
"""
import argparse, json, subprocess, sys
from pathlib import Path
import cv2
import numpy as np
from PIL import Image
from skimage.color import deltaE_ciede2000, rgb2lab

Image.MAX_IMAGE_PIXELS = None
ROOT = Path(__file__).resolve().parents[2]
R2G = Path("/mnt/d/ochrebound-tools/ext/reference-to-game/skills/reference-to-game/scripts")
PPM, HM, HALF_W = 233.0, 1774 / 233.0, (1774 / 233.0) / 2 * 16 / 9
SHOTS = {"A_t0.0": 7.614, "B_b1": 14.9, "B_b2": 21.2, "B_b3": 29.0, "B_b4": 37.0}
REF_ROLES = {                                                         # uv on reference_target.png (the owner's painting)
    "sky": (0.62, 0.05), "citadel_limestone": (0.535, 0.135), "upper_town_wall": (0.585, 0.205),
    "aqueduct_stone": (0.735, 0.43), "midtown_white_wall": (0.44, 0.69), "awning_terracotta": (0.33, 0.33),
    "press_house_wall": (0.06, 0.22), "door_wood": (0.91, 0.50), "door_stone": (0.86, 0.28),
    "bridge_stone": (0.45, 0.86), "foliage": (0.92, 0.12), "grass": (0.72, 0.74)}
STREET_ROLES = {"B_b1": {"forge_awning_red": (0.75, 0.45), "door_wood": (0.41, 0.48), "bridge_stone": (0.5, 0.86),
                         "stair_stone": (0.33, 0.73), "arch_stone": (0.55, 0.36)},
                "B_b3": {"bread_crust": (0.36, 0.62), "oven_brick": (0.49, 0.52), "scribe_awning": (0.69, 0.43),
                         "bridge_stone": (0.5, 0.86), "well_stone": (0.93, 0.68)}}


def r2g_palette(img, roles, out):
    pts = Path(str(out) + ".points.json"); pts.write_text(json.dumps([{"role": k, "uv": list(v), "radius": 4} for k, v in roles.items()]))
    subprocess.run([sys.executable, "r2g.py", "palette", "--points", str(pts), "--out", str(out), str(img)], cwd=R2G, check=True,
                   capture_output=True)
    return {r["role"]: np.array([int(r["hex"][i:i + 2], 16) for i in (1, 3, 5)]) for r in json.loads(Path(out).read_text())}


def de(a, b):
    return float(deltaE_ciede2000(rgb2lab(a[None, None] / 255.0), rgb2lab(b[None, None] / 255.0))[0, 0])


def plate_uv_for(shot, u, v):
    """Capture uv of the street plane -> uv on plate_123_x2 (world x = cam - halfW + u * 2 halfW)."""
    wx = SHOTS[shot] - HALF_W + u * 2 * HALF_W
    return wx * PPM, v * 1774


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--shots", default="/mnt/d/ochrebound-tools/um")
    ap.add_argument("--out", default=str(ROOT / "captures/qa/audit_a")); a = ap.parse_args()
    out = Path(a.out); out.mkdir(parents=True, exist_ok=True); shots = Path(a.shots)
    rep = {}
    # 1. palette contract on the hero frame
    ref = ROOT / "ArtDirection/reference_target.png"
    cap_roles = {k: ((u * 3548 - (7.614 - HALF_W) * PPM) / (2 * HALF_W * PPM), v) for k, (u, v) in REF_ROLES.items()}
    pr = r2g_palette(ref, REF_ROLES, out / "palette_reference.json")
    pc = r2g_palette(shots / "A_t0.0.png", cap_roles, out / "palette_hero_capture.json")
    rep["palette_hero"] = {k: round(de(pr[k], pc[k]), 1) for k in REF_ROLES}
    # 2. the street plane across both seams vs the stitched plate
    plate = Image.open(ROOT / "ArtDirection/plate_123_x2.png").convert("RGB")
    rep["palette_street"] = {}
    for shot, roles in STREET_ROLES.items():
        x0 = (SHOTS[shot] - HALF_W) * PPM; crop = plate.crop((int(x0), 0, int(x0 + 2 * HALF_W * PPM), 1774))
        cp = out / f"plate_{shot}.png"; crop.save(cp)
        p1 = r2g_palette(cp, roles, out / f"palette_plate_{shot}.json"); p2 = r2g_palette(shots / f"{shot}.png", roles, out / f"palette_capture_{shot}.json")
        rep["palette_street"][shot] = {k: round(de(p1[k], p2[k]), 1) for k in roles}
    # 3. seams: the capture against the plate (street plane, 1:1) on the bridge face below everyone's feet: the error
    #    in a strip along the seam must not stand out from the error in strips away from it
    rep["seams"] = {}
    hf_clean = Image.open(ROOT / "ArtDirection/hero_frame/plate_clean.png").convert("RGB")
    for shot, seam_px in (("B_b1", (3306 + 3470) / 2), ("B_b3", (6650 + 6850) / 2)):
        im = np.asarray(Image.open(shots / f"{shot}.png").convert("RGB")).astype(np.float32) / 255
        x0 = (SHOTS[shot] - HALF_W) * PPM
        pc_ = plate.copy(); pc_.paste(hf_clean, (0, 0))
        ref_im = np.asarray(pc_.crop((int(x0), 0, int(x0 + 2 * HALF_W * PPM), 1774)).resize((1920, 1080), Image.LANCZOS)).astype(np.float32) / 255
        err = np.linalg.norm(rgb2lab(im) - rgb2lab(ref_im), axis=2)
        rows = slice(int(1080 * 0.80), int(1080 * 0.97))
        sx = int(round((seam_px / PPM - (SHOTS[shot] - HALF_W)) / (2 * HALF_W) * 1920))
        def strip(c): return float(np.median(err[rows, max(0, c - 40):min(1920, c + 40)]))
        ctrl = [strip(c) for c in (sx - 360, sx - 240, sx + 240, sx + 360) if 40 <= c <= 1880]
        rep["seams"][shot] = {"seam_x_px": sx, "seam_strip_dE": round(strip(sx), 1), "control_strips_dE": [round(c, 1) for c in ctrl],
                              "stands_out": bool(strip(sx) > 1.5 * max(ctrl))}
    # 4. blotches on the far planes, parallax gaps
    sys.path.insert(0, str(ROOT / "tools/qa")); import gap_scan
    A = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
    scr = {}
    for d in (A, A / "Panel2", A / "Panel3"):
        for k in ("L1", "L2"):
            im = np.asarray(Image.open(d / f"{k}.png").convert("RGBA")); al = im[..., 3]
            labl = cv2.cvtColor(np.ascontiguousarray(im[..., :3]), cv2.COLOR_RGB2LAB)[..., 0].astype(np.float32) / 2.55
            hsv = cv2.cvtColor(np.ascontiguousarray(im[..., :3]), cv2.COLOR_RGB2HSV)
            green = (hsv[..., 0] >= 22) & (hsv[..., 0] <= 95) & (hsv[..., 1] > 25)
            dk = cv2.morphologyEx(((al > 200) & (labl < 45) & ~green).astype(np.uint8), cv2.MORPH_CLOSE, np.ones((5, 5), np.uint8))
            n, lab_, st, _ = cv2.connectedComponentsWithStats(dk, 8)
            outside = al < 30; cnt = 0
            for i in range(1, n):
                if st[i, 4] < 400: continue
                cm = lab_ == i; ring = cv2.dilate(cm.astype(np.uint8), np.ones((21, 21), np.uint8)).astype(bool) & ~cm
                if (outside & ring).sum() / max(1, ring.sum()) > 0.15: cnt += 1
            scr[f"{d.name}/{k}"] = cnt
    rep["far_plane_dark_edge_scraps"] = scr
    gaps = []
    for c in np.arange(6.77, 37.64, 0.5):
        cov, ys = gap_scan.coverage(c); band = (ys >= 1.55) & (ys <= 3.6)
        gaps.append(int(((cov < 0.5) & band[:, None]).sum()))
    rep["parallax_gap_px_per_480x270"] = {"max": max(gaps), "mean": round(float(np.mean(gaps)), 1),
                                          "cameras_over_1pct": int(sum(g > 0.01 * 480 * 270 for g in gaps)), "cameras": len(gaps)}
    # 5. r2g compare sheets
    for name, r, i in (("panel1", ref, shots / "A_t0.0.png"), ("seam_1_2", out / "plate_B_b1.png", shots / "B_b1.png"),
                       ("seam_2_3", out / "plate_B_b3.png", shots / "B_b3.png")):
        subprocess.run([sys.executable, "r2g.py", "compare", "--out", str(out / f"compare_{name}.png"), str(r), str(i)], cwd=R2G,
                       check=True, capture_output=True)
    (out / "audit_a.json").write_text(json.dumps(rep, indent=1))
    print(json.dumps(rep, indent=1))


if __name__ == "__main__":
    main()
