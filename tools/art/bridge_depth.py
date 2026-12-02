"""The walkway bridge's stone, joined end to end, for its depth (BridgeDepth.cs, OchreBridgeDepth.shader).

The bridge under the street is painted on the four street plates (Plane L4, panels 1-4), each its own texture with
feathered seams. Its arches are holes in those plates. To give the arcade real thickness (the inner faces of the piers
and the haunches turning into view as the camera passes, the way a stone bridge seen from its side does) a ray is
marched from each hole pixel into the bridge's depth; it needs one continuous picture of where the stone is, without
the seams. This joins the four plates' bridge band into world-space strips at STRIP_PPM px/m, composited in the
plates' own draw order, colour edge-bled into the holes, and writes them with their rects to
Assets/Ochrebound/Resources/Atmosphere/bridge_depth_<i>.png + bridge_depth.json.

Panel placement is read from the saved scene (each L4 renderer's local position), never typed in here.
Run: ~/.venvs/ochrebound/bin/python -I tools/art/bridge_depth.py
"""
import json
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "unity/Ochrebound/Assets/Ochrebound"
SCENE = ASSETS / "Scenes/HeroFrame_OldQuarter.unity"
OUT = ASSETS / "Resources/Atmosphere"

STRIP_PPM = 112.0           # the strips' pixels per metre (the street draws ~132 px/m at 1080p; the faces are in shade)
BAND_Y = (-0.15, 1.35)      # world metres: the pier feet (cut at y 0) up past the arch crowns (~1.0); the deck is solid
CHUNKS = 3                  # quads along the street; each texture carries MARGIN m of its neighbours for the march
MARGIN = 1.0
ALPHA_SOFT = 1.1            # px (gaussian sigma) on the stone's coverage


def clear_openings(alpha):
    """What the painter put inside an arch's opening is the town far behind it (a house, a wall's foot), not the
    bridge: marched as stone it was pulled into a pale slab. Openings touching the strip's ends are left alone."""
    H, W = alpha.shape
    hole = alpha < 0.5
    cut = H - int(np.argmax((alpha[::-1] > 0.5).any(1)))   # the last row with stone: the piers' feet
    lab, n = ndimage.label(hole[:cut])
    out = alpha.copy()
    for i, sl in enumerate(ndimage.find_objects(lab), 1):
        if sl is None:
            continue
        ys, xs = sl
        if xs.start == 0 or xs.stop >= W or ys.start == 0:
            continue                          # the strip's ends; the open sky over the deck (touches the top)
        comp = lab[sl] == i
        L, R = xs.start, xs.stop
        width = R - L
        if width < 0.6 * STRIP_PPM or width > 2.4 * STRIP_PPM:   # a chink between stones; openings run together
            continue
        # an arch is symmetric and never narrows going down: each row's half-width is the wider of its two sides
        # about the centre, carried down from the crown (a sliver on one side, or a house across the foot, is
        # filled in from the other side or the row above)
        # from where the arch is already 80 % open (above that the crown's curve is left as painted)
        c = 0.5 * (L + R - 1)
        hw = 0.0
        widths = [np.ptp(np.nonzero(comp[k])[0]) + 1 if comp[k].any() else 0 for k in range(comp.shape[0])]
        open80 = [k for k, w in enumerate(widths) if w >= 0.8 * width]
        if not open80:
            continue
        for r in range(ys.start + open80[0], cut):
            row = comp[r - ys.start] if r < ys.stop else np.zeros(width, bool)
            xs_r = np.nonzero(row)[0]
            if xs_r.size:
                hw = max(hw, c - (L + xs_r.min()), (L + xs_r.max()) - c)
            if hw <= 0:
                continue
            a, b = int(np.floor(c - hw)), int(np.ceil(c + hw)) + 1
            out[r, max(L, a):min(R, b)] = 0.0
    return out


def panel_positions():
    s = SCENE.read_text(encoding="utf-8")
    blocks = re.split(r"\n(?=--- !u!)", s)
    names, pos = {}, {}
    for b in blocks:
        m = re.match(r"--- !u!(\d+) &(-?\d+)", b)
        if not m:
            continue
        t, i = m.groups()
        if t == "1":
            n = re.search(r"m_Name: (.*)", b)
            names[i] = n.group(1).strip() if n else ""
        elif t == "4":
            g = re.search(r"m_GameObject: \{fileID: (-?\d+)\}", b)
            p = re.search(r"m_LocalPosition: \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}", b)
            if g and p:
                pos[g.group(1)] = (float(p.group(1)), float(p.group(2)))
    out = {}
    for i, n in names.items():
        m = re.fullmatch(r"L4(?: \(panel (\d)\))?", n)
        if m and i in pos:
            out[int(m.group(1) or 1)] = pos[i]
    if sorted(out) != [1, 2, 3, 4]:
        sys.exit(f"bridge_depth: expected the four L4 panels in the scene, found {sorted(out)}")
    return out


def ppu_of(png):
    meta = (Path(str(png) + ".meta")).read_text()
    return float(re.search(r"spritePixelsToUnits: ([0-9.]+)", meta).group(1))


def main():
    pos = panel_positions()
    files = {1: ASSETS / "Art/HeroFrame/L4.png"}
    for n in (2, 3, 4):
        files[n] = ASSETS / f"Art/HeroFrame/Panel{n}/L4.png"

    # the street's extent in the band: from the first panel's left edge to the last stone of the last
    left, right = 1e9, -1e9
    layers = []
    for n in (1, 2, 3, 4):              # the plates' draw order: a later panel over the earlier across the seam
        im = Image.open(files[n]).convert("RGBA")
        ppu = ppu_of(files[n])
        W, H = im.size
        x0, y0 = pos[n]
        r_top = H - (BAND_Y[1] - y0) * ppu
        r_bot = H - (BAND_Y[0] - y0) * ppu
        crop = im.crop((0, int(np.floor(r_top)), W, int(np.ceil(r_bot))))
        a = np.asarray(crop)[..., 3]
        cols = np.nonzero((a > 32).any(0))[0]
        if cols.size:
            left = min(left, x0 + cols.min() / ppu)
            right = max(right, x0 + (cols.max() + 1) / ppu)
        layers.append((n, crop, ppu, x0 + 0.0, y0 + (H - np.ceil(r_bot)) / ppu))
    left -= 0.25; right += 0.25
    total = right - left
    span = total / CHUNKS
    rects = []
    meta = {"ppm": STRIP_PPM, "band_y": BAND_Y, "chunks": []}
    for c in range(CHUNKS):
        q0 = left + c * span
        q1 = q0 + span
        t0, t1 = q0 - MARGIN, q1 + MARGIN
        Wp = int(round((t1 - t0) * STRIP_PPM))
        Hp = int(round((BAND_Y[1] - BAND_Y[0]) * STRIP_PPM))
        acc = np.zeros((Hp, Wp, 4), np.float64)          # premultiplied, linear-ish (display values; edges only)
        for n, crop, ppu, px0, py_bottom in layers:
            s = STRIP_PPM / ppu
            cw, ch = crop.size
            # the crop's left edge at px0, its bottom row at py_bottom (metres); place it on the strip's grid
            ox = (px0 - t0) * STRIP_PPM
            oy_top = (BAND_Y[1] - (py_bottom + ch / ppu)) * STRIP_PPM
            nw, nh = max(1, int(round(cw * s))), max(1, int(round(ch * s)))
            arr = np.asarray(crop, np.float64) / 255.0
            pm = arr.copy(); pm[..., :3] *= pm[..., 3:4]
            pim = Image.fromarray((pm * 255.0 + 0.5).astype(np.uint8), "RGBA").resize((nw, nh), Image.LANCZOS)
            p = np.asarray(pim, np.float64) / 255.0
            ix, iy = int(round(ox)), int(round(oy_top))
            xa, xb = max(0, ix), min(Wp, ix + nw)
            ya, yb = max(0, iy), min(Hp, iy + nh)
            if xa >= xb or ya >= yb:
                continue
            src = p[ya - iy:yb - iy, xa - ix:xb - ix]
            dst = acc[ya:yb, xa:xb]
            dst[...] = src + dst * (1.0 - src[..., 3:4])
        alpha = np.clip(acc[..., 3], 0, 1)
        rgb = np.where(alpha[..., None] > 1e-4, acc[..., :3] / np.maximum(alpha[..., None], 1e-4), 0.0)
        alpha = clear_openings(alpha)
        # bleed the stone's colour outward into the holes so a bilinear tap at an edge never pulls black
        known = alpha > 0.5
        col = rgb * known[..., None]
        wgt = known.astype(np.float64)
        for _ in range(24):
            if wgt.min() > 0:
                break
            pc = np.pad(col, ((1, 1), (1, 1), (0, 0)), mode="edge")
            pw = np.pad(wgt, 1, mode="edge")
            sc = sum(pc[1 + dy:1 + dy + Hp, 1 + dx:1 + dx + Wp] for dy in (-1, 0, 1) for dx in (-1, 0, 1))
            sw = sum(pw[1 + dy:1 + dy + Hp, 1 + dx:1 + dx + Wp] for dy in (-1, 0, 1) for dx in (-1, 0, 1))
            grow = (wgt == 0) & (sw > 0)
            col[grow] = sc[grow] / sw[grow][:, None]
            wgt[grow] = 1.0
        rgb = np.where(known[..., None], rgb, col)
        # the march finds the far edge of the stone from this alpha: a soft ramp of ~3 px antialiases that edge on
        # screen (a 1-texel ramp stepped like a staircase) and reads as the depth it lies at
        alpha = ndimage.gaussian_filter(alpha, ALPHA_SOFT)
        out = np.dstack([np.clip(rgb, 0, 1), alpha])
        name = f"bridge_depth_{c}.png"
        Image.fromarray((out * 255.0 + 0.5).astype(np.uint8), "RGBA").save(OUT / name, optimize=True)
        meta["chunks"].append({"file": name[:-4], "quad": [round(q0, 4), round(q1, 4)],
                               "tex": [round(t0, 4), round(BAND_Y[0], 4), round(t1 - t0, 4), round(BAND_Y[1] - BAND_Y[0], 4)],
                               "px": [Wp, Hp]})
        print(f"{name}: {Wp}x{Hp}, quad x {q0:.2f}..{q1:.2f} m, stone {known.mean() * 100:.1f} %")
    (OUT / "bridge_depth.json").write_text(json.dumps(meta, indent=1))
    print(f"street band {left:.2f}..{right:.2f} m -> {OUT / 'bridge_depth.json'}")


if __name__ == "__main__":
    main()
