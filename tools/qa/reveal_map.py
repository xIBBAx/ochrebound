"""Where the walk shows paint that no painting ever showed (owner, 24 Nov: "when walking ahead the background is getting
torn; that burn or blur effect must be resolved; it must look like a platform game").

The street is the owner's paintings split into parallax planes. As the camera slides, each plane moves at its own
rate and uncovers what the planes in front of it hid in the painting. That uncovered paint was invented when the
planes were split (inpainting, haze washes, stretched edges) and it is what reads as torn, burnt or blurred. This
tool mirrors the game's parallax exactly (ParallaxLayer: plane offset = (1 - scroll) * (cam - refCam); StreetFraming:
camera clamped to the street for 4:3, 16:9 and 21:9 windows; Panel 1's mid-town shown everywhere since 25 Nov) and, for every depth,
accumulates over every camera position:

    seen      the most of each plane pixel that reaches the screen (through every plane in front of it)
    original  how much of it a painting's own view shows (each panel's camera at its painting's centre)

A pixel that is seen on the walk but was hidden in every painting is INVENTED. Where invented paint also lacks the
painting's brushwork (local detail energy far below what the same plane shows in the paintings), it is a WASH: the
blur/burn the owner sees. Output: per-depth maps (green = the paintings' own pixels, yellow = invented with real
detail, red = invented wash) and numbers, so every repaint can be checked against them.

    ~/.venvs/ochrebound/bin/python -I tools/qa/reveal_map.py OUTDIR [--step 0.25] [--grid 4]
"""
import argparse
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
ROOT = Path(__file__).resolve().parents[2]
A = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame"
ORDER = ["L0", "L1", "L2", "L3", "L4", "L5"]
CANVAS_H = 2174                     # every panel canvas (painted size)


def load_planes(grid):
    """Every plane, grouped by depth, on one global canvas grid (global px = Panel 1 canvas px; panel p at origin_px).
    Returns {depth: (rgba grid, scroll)} and the street geometry."""
    hf = json.loads((A / "hero_frame.json").read_text())
    ppm, pad = hf["ppm"], hf["pad_px"]
    ps = json.loads((A / "pad4.json").read_text()).get("scale", 1.0)
    panels = [(1, 0, hf, A)]
    for pn in (2, 3, 4, 5):
        pj = A / f"Panel{pn}/panel{pn}.json"
        if not pj.exists():
            break
        m = json.loads(pj.read_text())
        panels.append((pn, m["origin_px"][0], m, A / f"Panel{pn}"))
    gw = max(ox + m["canvas_px"][0] for _, ox, m, _ in panels)
    GX = np.arange(0, gw, grid) + grid / 2
    GY = np.arange(0, CANVAS_H, grid) + grid / 2
    depth = {}
    for pn, ox, m, d in panels:
        for k, lj in m["layers"].items():
            im = np.asarray(Image.open(d / lj["file"]).convert("RGBA")).astype(np.float32) / 255
            ih, iw = im.shape[:2]
            xi = np.round((GX - ox) * ps).astype(int)
            yi = np.round(ih - (CANVAS_H - GY) * ps).astype(int)
            okx = (xi >= 0) & (xi < iw); oky = (yi >= 0) & (yi < ih)
            sub = im[np.clip(yi, 0, ih - 1)][:, np.clip(xi, 0, iw - 1)].copy()
            sub[..., 3] *= okx[None, :] * oky[:, None]
            # canvas columns of this panel only (its padded margin is not street)
            if k in depth:
                base, s = depth[k]
                a = sub[..., 3:4]
                base[..., :3] = sub[..., :3] * a + base[..., :3] * (1 - a)
                base[..., 3] = a[..., 0] + base[..., 3] * (1 - a[..., 0])
            else:
                depth[k] = (sub, lj["scroll"])
    Wm, Hm = hf["plate_px"][0] / ppm, hf["plate_px"][1] / ppm
    # each painting's own extent in plate px (Panel 1 from 0; a later panel from its seam with the one before)
    plates = []
    for pn, ox, m, _ in panels:
        x0 = 0.0 if pn == 1 else float(np.mean(m["seam_px"]))
        plates.append((pn, x0, float(m["plate_px"][0])))
    WmAll = (gw - 2 * pad) / ppm
    rows = ((GY >= pad) & (GY < pad + hf["plate_px"][1])).astype(np.float32)   # the camera sees the plate's rows only
    return depth, dict(ppm=ppm, pad=pad, Wm=Wm, Hm=Hm, ref=Wm / 2, WmAll=WmAll, grid=grid, plates=plates,
                       GX=GX, GY=GY, rows=rows)


def shift_cols(a, s):
    """a shifted so that out[:, x] = a[:, x + s] (zero outside)."""
    out = np.zeros_like(a)
    w = a.shape[1]
    if s >= 0:
        if s < w:
            out[:, :w - s] = a[:, s:]
    else:
        if -s < w:
            out[:, -s:] = a[:, :w + s]
    return out


def fade_l3(c):
    # 25 Nov 2026: the game no longer fades Panel 1's mid-town out (its right end is a painted house corner)
    return 1.0


def visibility(depth, geo, cams, windows):
    """max over cameras of how much of each depth's pixels reach the screen."""
    ppm, pad, ref, grid = geo["ppm"], geo["pad"], geo["ref"], geo["grid"]
    keys = [k for k in ORDER if k in depth]
    seen = {k: np.zeros(depth[k][0].shape[:2], np.float32) for k in keys}
    best = {k: np.zeros(depth[k][0].shape[:2], np.float32) for k in keys}      # the camera that sees it most
    for c, half in zip(cams, windows):
        for i, k in enumerate(keys):
            ak = depth[k][0][..., 3] * (fade_l3(c) if k == "L3" else 1.0)
            Fk = 1 - depth[k][1]
            T = np.ones_like(ak)
            for j in keys[i + 1:]:
                Fj = 1 - depth[j][1]
                aj = depth[j][0][..., 3] * (fade_l3(c) if j == "L3" else 1.0)
                s = int(round((Fk - Fj) * (c - ref) * ppm / grid))
                T *= 1 - shift_cols(aj, s)
            # the window: world x = lx + Fk (c - ref), lx = (G - pad) / ppm
            G = geo["GX"]
            xw = (G - pad) / ppm + Fk * (c - ref)
            win = ((xw >= c - half) & (xw <= c + half)).astype(np.float32)
            v = ak * T * win[None, :] * geo["rows"][:, None]
            upd = v > seen[k] + 1e-4
            best[k][upd] = c
            np.maximum(seen[k], v, out=seen[k])
    visibility.best = best
    return seen


def detail(rgba):
    """Local brushwork energy of a plane (premultiplied luminance high-pass, averaged over ~30 canvas px)."""
    lum = (rgba[..., :3] @ np.array([0.299, 0.587, 0.114], np.float32)) * rgba[..., 3]
    hp = np.abs(lum - cv2.GaussianBlur(lum, (0, 0), 1.2))
    e = cv2.blur(hp, (7, 7))
    return e


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("out")
    ap.add_argument("--step", type=float, default=0.25)
    ap.add_argument("--grid", type=int, default=4)
    a = ap.parse_args()
    out = Path(a.out); out.mkdir(parents=True, exist_ok=True)
    depth, geo = load_planes(a.grid)
    Hm, WmAll = geo["Hm"], geo["WmAll"]
    cams, wins = [], []
    for aspect in (4 / 3, 16 / 9, 21 / 9):
        half = Hm / 2 * aspect
        for c in np.arange(half, WmAll - half + 1e-6, a.step):
            cams.append(float(c)); wins.append(half)
    seen = visibility(depth, geo, cams, wins)
    bestcam = visibility.best
    # the paintings' own views: each panel's camera at its painting's centre, seeing the whole painting
    refs = [(x0 + x1) / 2 / geo["ppm"] for pn, x0, x1 in geo["plates"]]
    halves = [(x1 - x0) / 2 / geo["ppm"] for pn, x0, x1 in geo["plates"]]
    orig = visibility(depth, geo, refs, halves)
    report = {"cameras": len(cams), "range_m": [min(cams), max(cams)], "refs_m": refs, "depths": {}}
    sheets = []
    for k in [k for k in ORDER if k in depth]:
        rgba = depth[k][0]
        s, o = seen[k], orig[k]
        inv = (s > 0.04) & (o < 0.04)
        e = detail(rgba)
        ok = (o > 0.5) & (rgba[..., 3] > 0.5)
        ref_e = float(np.median(e[ok])) if ok.sum() > 500 else float(np.median(e[rgba[..., 3] > 0.5]))
        wash = inv & (e < 0.35 * ref_e)
        wash = cv2.morphologyEx(wash.astype(np.uint8), cv2.MORPH_OPEN, np.ones((3, 3), np.uint8)).astype(bool)
        n, lab, st, _ = cv2.connectedComponentsWithStats(wash.astype(np.uint8), 8)
        blobs = sorted([[int(v) * (a.grid if q < 4 else a.grid * a.grid) for q, v in enumerate(st[i])]
                        + [round(float(np.median(bestcam[k][lab == i])), 2)] for i in range(1, n)
                        if st[i, 4] * a.grid * a.grid >= 2000], key=lambda b: -b[4])
        g2 = a.grid * a.grid
        report["depths"][k] = {"scroll": depth[k][1], "seen_px": int((s > 0.04).sum() * g2),
                               "original_px": int(((s > 0.04) & (o >= 0.04)).sum() * g2),
                               "invented_px": int(inv.sum() * g2), "wash_px": int(wash.sum() * g2),
                               "detail_ref": round(ref_e, 5), "wash_blobs_canvas_px": blobs[:40]}
        # sheet: the plane over a checkerboard, tinted
        h, w = s.shape
        yy, xx = np.mgrid[0:h, 0:w]
        chk = (((yy // 16) + (xx // 16)) % 2 * 0.25 + 0.35).astype(np.float32)
        v = rgba[..., :3] * rgba[..., 3:4] + np.dstack([chk] * 3) * (1 - rgba[..., 3:4])
        v = v * 0.55 + 0.45 * np.dstack([chk] * 3) * (s < 0.04)[..., None]
        tint = np.zeros_like(v)
        tint[(s > 0.04) & (o >= 0.04)] = (0.1, 0.8, 0.2)
        tint[inv] = (0.95, 0.8, 0.1)
        tint[wash] = (1.0, 0.1, 0.1)
        m = (tint.sum(2) > 0)[..., None]
        v = np.where(m, v * 0.55 + tint * 0.45, v)
        im = (np.clip(v, 0, 1) * 255).astype(np.uint8)
        cv2.putText(im, f"{k} s={depth[k][1]} invented {report['depths'][k]['invented_px']} wash {report['depths'][k]['wash_px']}",
                    (8, 28), 0, 0.9, (255, 255, 255), 2)
        Image.fromarray(im).save(out / f"reveal_{k}.png")
        np.save(out / f"wash_{k}.npy", wash)
        np.save(out / f"seen_{k}.npy", s)
        np.save(out / f"orig_{k}.npy", o)
        sheets.append(cv2.resize(im, (1600, int(1600 * h / w)), interpolation=cv2.INTER_AREA))
    Image.fromarray(np.concatenate(sheets, 0)).save(out / "reveal_all.jpg", quality=88)
    (out / "reveal.json").write_text(json.dumps(report, indent=1))
    for k, d in report["depths"].items():
        print(f"{k} (scroll {d['scroll']}): seen {d['seen_px']:>9}  original {d['original_px']:>9}  invented {d['invented_px']:>9}  wash {d['wash_px']:>8}  blobs {len(d['wash_blobs_canvas_px'])}")


if __name__ == "__main__":
    main()
