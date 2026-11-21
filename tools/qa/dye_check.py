"""Numerical QA for every wardrobe dye on every drawing (no captures: the shader's own maths on the shipped atlases).

    ~/.venvs/ochrebound/bin/python tools/qa/dye_check.py [--out captures/qa/dye_report]

The dye table is parsed from Runtime/Game/Wardrobe.cs, so it cannot drift from the game. For each character and
each drawing of every shipped clip, the class page (`<id>_<page>_m.png`: R = paint class, G = ink coverage k) selects
the garment and the dye is applied exactly as Ochrebound/Sprite-Lit-Dye does it, in linear light (value transfer):
    dyed = W * (Y(c) - Y(ink)*k) + b * (c - ink*k) + ink*k,   W = (dye - b*class) / Y(class),  b = PaintKeep
(W and b exactly as DyeApplier computes them; b is parsed from DyeApplier.cs). Checks, per dye:
  coverage      the garment is painted in every drawing (a dye cannot silently miss a frame)
  leakage       share of the garment's paint pixels (k < 0.25) whose colour belongs to another class (skin, hair
                caught in a garment mask): far from the garment's colour and clearly nearer another class
  ink           fully inked pixels (k >= 254/255) keep their lightness within 3 L*: ink is never dyed. (Edge pixels are
                part cloth and correctly lighten beside a bright dye, exactly as the painted lines do beside cream.)
  line_reads    the line stays darker than the dyed cloth by at least min(15 L*, the gap in the drawn original):
                a dye never makes the outline read worse than the artist's own colour did
  fidelity      the dyed cloth reads as the named dye: its median colour is within 8 dE of the dye colour carried
                at the cloth's painted value, and within 10 degrees of the dye's hue
  shading       the dyed paint keeps its painted value structure (relative luminance spread, dyed / original)
  clipping      share of dyed channels driven past white
  distinct      a dye's garment differs from the original by >= 12 dE and from every sibling dye by >= 10 dE
Per outfit (every combination of the character's dyes, two slots):
  separation    each dyed garment stays >= 10 dE from every class it shares an outline with (skin, hair, the
                other garment), so the silhouette still reads as clothes on a person (gated wherever a dye is
                involved; the undyed original outfit is reported, as it is the character's drawn design)
"""
import argparse
import itertools
import json
import re
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Characters"
Y = np.array([0.2126, 0.7152, 0.0722])


def lin(c):
    c = np.asarray(c, np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lab_lin(x):
    x = np.asarray(x, np.float64) @ np.array([[0.4124, 0.2126, 0.0193], [0.3576, 0.7152, 0.1192], [0.1805, 0.0722, 0.9505]])
    x = x / np.array([0.9505, 1.0, 1.089])
    f = np.where(x > 0.008856, np.cbrt(np.maximum(x, 0)), 7.787 * x + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def lab(rgb):
    return lab_lin(lin(rgb))


def hexrgb(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])


def dyes():
    src = (ROOT / "unity/Ochrebound/Assets/Ochrebound/Runtime/Game/Wardrobe.cs").read_text()
    out = []
    for m in re.finditer(r'D\("([a-z_]+)",\s*"([a-z]+)",\s*"([a-z]+)",\s*"([a-z_]+)",\s*(null|"#[0-9a-fA-F]{6}")\)', src):
        item, ch, slot, cls, hx = m.groups()
        out.append({"item": item, "character": ch, "slot": slot, "class": cls, "hex": None if hx == "null" else hx.strip('"')})
    return out


def paint_keep():
    src = (ROOT / "unity/Ochrebound/Assets/Ochrebound/Runtime/Game/DyeApplier.cs").read_text()
    return float(re.search(r"PaintKeep\s*=\s*([0-9.]+)f", src).group(1))


B = paint_keep()


def transfer(dy, ref):
    """W for this dye (None for an original: the shader leaves it untouched)."""
    if dy["hex"] is None:
        return None
    c = lin(ref)
    return (lin(hexrgb(dy["hex"])) - B * c) / max(float(c @ Y), 0.002)


def apply(px, k, w, ink):
    """px: linear colours (N,3); k: ink coverage (N,1). Exactly the shader's DyeTap."""
    if w is None:
        return px
    return np.maximum(w * ((px @ Y)[:, None] - float(ink @ Y) * k) + B * (px - ink * k) + ink * k, 0)


def load(cid):
    d = ART / cid.capitalize()
    atlas = json.loads((d / f"{cid}_atlas.json").read_text())
    pages = []
    for p in atlas["pages"]:
        col = np.asarray(Image.open(d / p["color"]).convert("RGBA"), np.float64) / 255
        m = np.asarray(Image.open(d / p["color"].replace(".png", "_m.png")))
        if m.ndim == 2:
            m = np.dstack([m, np.zeros_like(m)])
        pages.append((col, m[..., 0], m[..., 1].astype(np.float64) / 255))
    drawings = []
    for clip in atlas["clips"]:
        for dr in clip["drawings"]:
            col, cls, k = pages[dr["page"]]
            H = col.shape[0]
            x, y, w, h = dr["rect"]
            sl = (slice(H - y - h, H - y), slice(x, x + w))
            drawings.append((dr["name"], col[sl], cls[sl], k[sl]))
    return atlas, drawings


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(ROOT / "captures/qa/dye_report"))
    a = ap.parse_args()
    table = dyes()
    report, findings = {}, []

    def finding(cid, item, check, ok, value, limit):
        findings.append({"character": cid, "item": item, "check": check, "pass": bool(ok), "value": value, "limit": limit})

    for cid in ("ishia", "kai"):
        atlas, drawings = load(cid)
        ink_lin = lin(hexrgb(atlas.get("ink", "#2a1c17")))
        classes = {c["name"]: c for c in atlas["classes"]}
        by_id = {c["id"]: c["name"] for c in atlas["classes"]}
        ref_lab = {n: lab(np.array(c["rgb"])[None])[0] for n, c in classes.items()}
        # each class's painted colour (paint pixels only) and its outline neighbours, from every drawing
        paint_px = {n: [] for n in classes}
        border = {}
        for _name, c, m, k in drawings:
            on = c[..., 3] > 0.5
            for n, cl in classes.items():
                sel = on & (m == cl["id"]) & (k < 0.25)
                if sel.any():
                    paint_px[n].append(lin(c[..., :3][sel])[::7])
            for a_, b_ in ((m[:, :-1], m[:, 1:]), (m[:-1, :], m[1:, :])):
                both = (a_ != b_) & (a_ > 0) & (b_ > 0)
                for i, j in zip(a_[both].tolist(), b_[both].tolist()):
                    border[(i, j)] = border.get((i, j), 0) + 1
                    border[(j, i)] = border.get((j, i), 0) + 1
        paint_px = {n: np.concatenate(v) if v else np.zeros((0, 3)) for n, v in paint_px.items()}
        med = {n: (lab_lin(np.median(v, axis=0)) if len(v) else ref_lab[n]) for n, v in paint_px.items()}

        def neighbours(name):
            cid_ = classes[name]["id"]
            tot = sum(v for (i, _j), v in border.items() if i == cid_)
            return [by_id[j] for (i, j), v in border.items() if i == cid_ and v >= 0.05 * max(1, tot) and j in by_id]

        dyed_med, original_gap = {}, {}
        mine = sorted([t for t in table if t["character"] == cid], key=lambda t: t["hex"] is not None)   # originals first
        for dy in mine:
            cls = classes.get(dy["class"])
            if cls is None:
                finding(cid, dy["item"], "class_exists", False, dy["class"], "class in atlas"); continue
            w = transfer(dy, np.array(cls["rgb"]))
            missing, n_paint, leak, n_ink, ink_bad, clipped, shade = [], 0, 0, 0, 0, 0, []
            line_L, cloth_L = [], []
            others = [n for n in classes if n != dy["class"]]
            for name, c, m, k in drawings:
                sel = (m == cls["id"]) & (c[..., 3] > 0.5)
                if not sel.any():
                    missing.append(name); continue
                px, kk = lin(c[..., :3][sel]), k[sel][:, None]
                dyed = apply(px, kk, w, ink_lin)
                clipped += int((dyed > 1.0).sum())
                paint = kk[:, 0] < 0.25
                if paint.any():
                    L0 = lab_lin(px[paint])
                    d_own = np.linalg.norm(L0 - med[dy["class"]], axis=1)
                    d_oth = np.min(np.stack([np.linalg.norm(L0 - med[o], axis=1) for o in others], 1), 1)
                    leak += int(((d_own > 30) & (d_oth < d_own - 10)).sum()); n_paint += int(paint.sum())
                    y0, y1 = px[paint] @ Y, dyed[paint] @ Y
                    if y0.std() > 1e-4 and y1.mean() > 1e-4:
                        shade.append(float((y1.std() / y1.mean()) / (y0.std() / y0.mean())))
                    cloth_L.append(lab_lin(dyed[paint][::5])[:, 0])
                inkp = kk[:, 0] >= 254 / 255
                if inkp.any():
                    dl = np.abs(lab_lin(dyed[inkp])[:, 0] - lab_lin(px[inkp])[:, 0])
                    ink_bad += int((dl > 3).sum()); n_ink += int(inkp.sum())
                line = kk[:, 0] >= 0.6
                if line.any():
                    line_L.append(lab_lin(dyed[line][::3])[:, 0])
            P = paint_px[dy["class"]]
            dyedP = apply(P, np.zeros((len(P), 1)), w, ink_lin)
            dm = lab_lin(np.median(dyedP, axis=0))
            dyed_med[dy["item"]] = dm
            line_gap = float(np.median(np.concatenate(cloth_L)) - np.median(np.concatenate(line_L))) if line_L and cloth_L else None
            fid_de, fid_dh = None, None
            if dy["hex"] is not None:
                ref_lin = lin(np.array(cls["rgb"]))
                expect = lab_lin(lin(hexrgb(dy["hex"])) * float(np.median(P @ Y)) / max(float(ref_lin @ Y), 0.002))
                fid_de = float(np.linalg.norm(dm - expect))
                h = lambda v: np.degrees(np.arctan2(v[2], v[1]))
                fid_dh = float(abs((h(dm) - h(expect) + 180) % 360 - 180)) if np.hypot(expect[1], expect[2]) > 10 else 0.0
            res = {"slot": dy["slot"], "class": dy["class"], "hex": dy["hex"], "drawings_missing": len(missing),
                   "missing_examples": missing[:4], "leak_share": round(leak / max(1, n_paint), 4),
                   "ink_moved_share": round(ink_bad / max(1, n_ink), 4), "ink_pixels": n_ink,
                   "line_gap_L": round(line_gap, 1) if line_gap is not None else None,
                   "fidelity_dE": round(fid_de, 1) if fid_de is not None else None,
                   "fidelity_dHue": round(fid_dh, 1) if fid_dh is not None else None,
                   "clip_share": round(clipped / max(1, 3 * (n_paint + n_ink)), 4),
                   "shading_ratio_median": round(float(np.median(shade)), 3) if shade else None,
                   "dE_vs_original": round(float(np.linalg.norm(dm - med[dy["class"]])), 1),
                   "garment_lab": [round(float(v), 1) for v in dm]}
            report.setdefault(cid, {})[dy["item"]] = res
            finding(cid, dy["item"], "coverage", not missing, len(missing), "every drawing")
            finding(cid, dy["item"], "leakage", res["leak_share"] <= 0.02, res["leak_share"], "<= 2%")
            finding(cid, dy["item"], "ink", res["ink_moved_share"] <= 0.01, res["ink_moved_share"], "<= 1% of fully inked pixels move > 3 L*")
            if dy["hex"] is None:
                original_gap[dy["class"]] = line_gap
            else:
                bar = min(15.0, original_gap.get(dy["class"]) or 15.0)
                finding(cid, dy["item"], "line_reads", line_gap is not None and line_gap >= bar - 0.05, res["line_gap_L"], f">= {bar:.1f} L* (min of 15, original)")
            finding(cid, dy["item"], "shading", res["shading_ratio_median"] is not None and 0.7 <= res["shading_ratio_median"] <= 1.4,
                    res["shading_ratio_median"], "0.7-1.4")
            finding(cid, dy["item"], "clipping", res["clip_share"] <= 0.01, res["clip_share"], "<= 1%")
            if dy["hex"] is not None:
                finding(cid, dy["item"], "distinct_from_original", res["dE_vs_original"] >= 12, res["dE_vs_original"], ">= 12 dE")
                finding(cid, dy["item"], "fidelity", fid_de <= 8 and fid_dh <= 10, [res["fidelity_dE"], res["fidelity_dHue"]], "<= 8 dE, <= 10 deg hue")
        for slot in {t["slot"] for t in mine}:
            sib = [t["item"] for t in mine if t["slot"] == slot and t["item"] in dyed_med]
            for x, y in itertools.combinations(sib, 2):
                de = float(np.linalg.norm(dyed_med[x] - dyed_med[y]))
                finding(cid, f"{x}|{y}", "distinct_siblings", de >= 10, round(de, 1), ">= 10 dE")
        # every outfit: dyed garments against what they touch
        slots = sorted({t["slot"] for t in mine})
        outfits = list(itertools.product(*[[t for t in mine if t["slot"] == s] for s in slots]))
        worst, original = {}, {}
        for outfit in outfits:
            colours = dict(med)
            for t in outfit:
                colours[t["class"]] = dyed_med[t["item"]]
            for t in outfit:
                for nb in neighbours(t["class"]):
                    de = float(np.linalg.norm(colours[t["class"]] - colours[nb]))
                    key = "+".join(o["item"] for o in outfit)
                    nb_dyed = any(o["class"] == nb and o["hex"] is not None for o in outfit)
                    if t["hex"] is None and not nb_dyed:       # the drawn design itself: reported, not a dye defect
                        original[f"{t['class']}~{nb}"] = round(de, 1); continue
                    finding(cid, key, f"separation:{t['class']}~{nb}", de >= 10, round(de, 1), ">= 10 dE")
                    worst[key] = min(worst.get(key, 999), round(de, 1))
        report.setdefault(cid, {})["_outfits_min_separation"] = worst
        report[cid]["_original_design_separation"] = original
        report[cid]["_neighbours"] = {t["class"]: neighbours(t["class"]) for t in mine}
    out = Path(a.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.with_suffix(".json").write_text(json.dumps({"report": report, "findings": findings}, indent=1))
    fails = [f for f in findings if not f["pass"]]
    print(f"{len(findings) - len(fails)}/{len(findings)} dye checks pass")
    for f in fails:
        print("FAIL", f["character"], f["item"], f["check"], f["value"], f["limit"])
    for cid, items in report.items():
        for it, r in items.items():
            if it.startswith("_"):
                print(cid, it, r)
            else:
                print(cid, it, {k: r[k] for k in ("drawings_missing", "leak_share", "ink_moved_share", "line_gap_L", "clip_share",
                                                 "shading_ratio_median", "dE_vs_original", "fidelity_dE", "fidelity_dHue")})


if __name__ == "__main__":
    main()
