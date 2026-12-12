"""Typography gates for Ochrebound, from measurements only (no captures).

    Run TextNeverCollides in the GUI, then tools/unity.sh typeaudit to join the runtime and scene measurements.
    ~/.venvs/ochrebound/bin/python -I tools/qa/type_check.py [--out captures/qa/type_report]

Gates (each text the game draws; diegetic decals such as the rubber stamp are reported, not gated):
  glyphs      every character is in the font's static atlas or its fallback (Unity's own HasCharacters)
  size        body height (descender to ascender, measured on the font's outlines by type_eval) >= 18 px at 1080p and
              >= 12 px at 720p: the PC floor of the Xbox Accessibility Guidelines (XAG 101), scaled to 720p
  hairline    the face's thinnest stroke >= 0.5 px at 720p, so strokes stay continuous instead of breaking to grey
  contrast    text over what is painted behind it (sampled from the sprite, lit by the scene light), at the opacity it
              is shown: >= 4.5:1 for reading text, >= 3:1 for display type (WCAG 2 contrast ratio, as XAG 102 uses)
  fit         no overflow of its box; inside its paper when it has one; camera-held type on screen at 4:3-21:9
Project-wide:
  literals    every character in every string literal of the game's code and in places.json is in the static atlas
              of every text font or in its fallbacks, Plex then Cormorant (a static atlas cannot draw a glyph it was
              not given)
  plates      the HarfBuzz/Amiri plates are current (tools/art/arabic_plates.py --check), with their strokes >= 0.5 px
              at 720p and their ink at >= 4.5:1 on the card paper
"""
import argparse
import json
import re
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
U = ROOT / "unity/Ochrebound/Assets/Ochrebound"
FONTS = U / "Fonts"
sys.path.insert(0, str(ROOT / "tools/qa"))
import type_eval  # noqa: E402

PAPER = (0.937, 0.894, 0.796)       # slip.png median colour (measured)
INK = (0.165, 0.11, 0.09)


def lin(c):
    c = np.asarray(c, np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lum(c):
    return float(lin(c) @ np.array([0.2126, 0.7152, 0.0722]))


def contrast(fg, bg):
    a, b = sorted([lum(fg), lum(bg)], reverse=True)
    return (a + 0.05) / (b + 0.05)


def over(fg, bg, alpha):
    """sRGB blend as TMP draws it (alpha blending of encoded values in a linear project is done in linear light)."""
    f, b = lin(fg), lin(bg)
    m = f * alpha + b * (1 - alpha)
    return np.where(m <= 0.0031308, m * 12.92, 1.055 * np.power(m, 1 / 2.4) - 0.055)


def font_file(stem):
    for ext in (".otf", ".ttf"):
        p = FONTS / (stem + ext)
        if p.exists():
            return p
    return None


def asset_chars(stem):
    """Unicode values in a TMP font asset's character table (the static atlas)."""
    p = FONTS / f"{stem} SDF.asset"
    if not p.exists():
        return set()
    return {int(m) for m in re.findall(r"m_Unicode: (\d+)", p.read_text(errors="ignore"))}


def literals():
    chars, sources = set(), {}
    for cs in list((U / "Runtime").rglob("*.cs")) + list((U / "Editor").rglob("*.cs")):
        src = cs.read_text(errors="ignore")
        src = re.sub(r"//[^\n]*", "", src)
        for m in re.finditer(r'\$?@?"((?:[^"\\\n]|\\.)*)"', src):
            s = m.group(1)
            if not s or "/" in s or "\\\\" in s or s.endswith((".png", ".json", ".asset", ".mat", ".unity", ".cs")):
                continue
            if not re.search(r"[A-Za-z]{2,}\s", s + " ") or re.fullmatch(r"[A-Za-z_][A-Za-z0-9_.]*", s):
                continue                                        # identifiers, keys, tags
            s = re.sub(r"\{[^}]*\}", "", s)                      # interpolation holes
            s = re.sub(r"<[^>]+>", "", s)                        # rich-text tags
            s = re.sub(r"\\u([0-9A-Fa-f]{4})", lambda k: chr(int(k.group(1), 16)), s)
            s = s.replace("\\n", "").replace('\\"', '"')
            for ch in s:
                if ch >= " ":
                    chars.add(ch); sources.setdefault(ch, f"{cs.name}: {s[:50]}")
    spec = json.loads((ROOT / "art/spec/world/places.json").read_text())
    for p in [spec["town"]] + spec["places"]:
        for key in ("name", "meaning"):
            for ch in p[key] + p[key].upper():
                chars.add(ch); sources.setdefault(ch, f"places.json: {p[key]}")
    return chars, sources


def plate_hairline(png):
    a = np.asarray(Image.open(png).convert("RGBA"))[..., 3]
    w = type_eval.skeleton_widths(a)
    return float(np.percentile(w, 5)) if len(w) else 0.0


def rect(r):
    return r["x"], r["y"], r["x"] + r["width"], r["y"] + r["height"]


def overlaps(a, b):
    return a[2] > b[0] and a[0] < b[2] and a[1] < b[3] and a[3] > b[1]


def collisions(blocks):
    """Reject intersecting ink, not adjacent boxes with shared leading or padding."""
    seen = []
    for block in blocks:
        glyphs = [rect(g) for g in block["ink"]]
        xs, ys, xe, ye = zip(*glyphs)
        box = min(xs), min(ys), max(xe), max(ye)
        for name, bounds, letters in seen:
            if overlaps(box, bounds) and any(overlaps(a, b) for a in glyphs for b in letters):
                yield name + " / " + block["name"]
        seen.append((block["name"], box, glyphs))


def runtime_checks(audit_path, captures, metrics, ok, fail):
    """Recompute from the GUI editor's glyphs. Reject truncated, stale or incomplete suites."""
    import hashlib

    expected = {(1280,720), (1920,1080), (2560,1440), (1440,1080), (2560,1080)}
    required = {name + "-glyphs.jsonl" for name in ("desk", "pages", "calm", "extras", "keys")}
    if required != {item["file"] for item in captures}:
        raise SystemExit("Run TextNeverCollides in the GUI and export typeaudit first.")
    count = 0
    for capture in captures:
        file = audit_path.with_name(capture["file"])
        digest = hashlib.sha256()
        resolutions = set()
        reviews = set()
        with file.open("rb") as frames:
            for number, line in enumerate(frames, 1):
                digest.update(line)
                frame = json.loads(line)
                w, h = frame["width"], frame["height"]
                resolutions.add((w, h))
                state, blocks = frame["state"], frame["blocks"]
                where = f"{file.stem}:{number} {state} {w}x{h}"
                count += len(blocks)
                sizes = sorted({round(b["size"], 3) for b in blocks})
                conflicts = list(collisions(blocks))
                (ok if not conflicts else fail)(where, "collide", conflicts, "disjoint glyphs")
                (ok if 0 < len(sizes) <= 4 else fail)(where, "sizes", sizes, "1 to 4 sizes")
                outside, small, faces = [], [], set()
                for block in blocks:
                    l, bottom, r, top = rect(block["paper"])
                    if any(x < max(l, 0) - .001 or y < max(bottom, 0) - .001 or
                           xx > min(w, r) + .001 or yy > min(h, top) + .001
                           for x, y, xx, yy in map(rect, block["ink"])):
                        outside.append(block["name"])
                    font = block["font"].removesuffix(" SDF")
                    if font not in {"CormorantGaramond-SemiBold", "CormorantGaramond-SemiBoldItalic"}:
                        faces.add(font)
                        continue
                    if font not in metrics:
                        metrics[font] = type_eval.measure(font_file(font))
                    body = block["em"] * metrics[font]["body"] * 1080 / h
                    if body < 18 - .001:
                        small.append([block["name"], round(body, 2)])
                (fail if faces else ok)(where, "family", sorted(faces), "only the two Cormorant masters")
                (fail if outside else ok)(where, "fits_paper", outside, "inside sheet and viewport")
                (fail if small else ok)(where, "size", small, "18px at 1080p, 12px at 720p")
                if "Review" in state and state.startswith("desk-"):
                    reviews.add((w, h, state.split("-")[1],state.split("-")[-1]))
        if number != capture["states"] or digest.hexdigest() != capture["sha256"]:
            raise SystemExit(f"{file.name} changed since the editor export")
        (ok if resolutions == expected else fail)(file.name, "coverage", sorted(resolutions), "all five resolutions")
        if file.name == "desk-glyphs.jsonl":
            missing = sorted((w,h,str(ch),calm) for w,h in expected for ch in range(1,6)
                             for calm in ("True","False") if (w,h,str(ch),calm) not in reviews)
            (fail if missing else ok)(file.name, "reviews", missing, "every lesson in both motion modes")
    return count


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--audit", default=str(ROOT / "unity/Ochrebound/Logs/type_audit.json"))
    ap.add_argument("--out", default=str(ROOT / "captures/qa/type_report"))
    a = ap.parse_args()
    audit = json.loads(Path(a.audit).read_text())
    rows = audit["rows"]
    metrics, findings = {}, []

    def fail(where, check, value, limit):
        findings.append({"where": where, "check": check, "value": value, "limit": limit, "pass": False})

    def ok(where, check, value, limit):
        findings.append({"where": where, "check": check, "value": value, "limit": limit, "pass": True})

    count = runtime_checks(Path(a.audit), audit.get("runtime", []), metrics, ok, fail)
    report = []
    for r in rows:
        f = r["font"]
        if f not in metrics:
            ff = font_file(f)
            metrics[f] = type_eval.measure(ff) if ff else None
        m = metrics[f]
        where = f"{Path(r['scene']).stem}:{r['path']}" + (f" [{r['role']}]" if r.get("role") else "")
        display = f.startswith("Cormorant") and r["em1080"] >= 36
        body1080 = m["body"] * r["em1080"] if m else 0
        body720 = m["body"] * r["em720"] if m else 0
        hair720 = (m["hairline"] + r.get("addedStrokeEm", 0)) * r["em720"] if m else 0
        fg = over(r["color"], r["backing"], r["alpha"])
        cr = contrast(fg, r["backing"])
        need = 3.0 if display else 4.5
        row = {"where": where, "font": f, "text": r["text"][:60], "body_px_1080": round(body1080, 1), "body_px_720": round(body720, 1),
               "hairline_px_720": round(hair720, 2), "contrast": round(cr, 2), "backing": r["backingFrom"], "decal": r["decal"]}
        report.append(row)
        if r["decal"]:
            continue
        (ok if not r["missing"] else fail)(where, "glyphs", r["missing"], "none missing")
        (ok if body1080 >= 18 and body720 >= 12 else fail)(where, "size", [row["body_px_1080"], row["body_px_720"]], ">= 18 px @1080, >= 12 px @720")
        (ok if hair720 >= 0.5 else fail)(where, "hairline", row["hairline_px_720"], ">= 0.5 px @720")
        (ok if cr >= need else fail)(where, "contrast", row["contrast"], f">= {need}:1 vs {r['backingFrom']}")
        (ok if r["overflow"] <= 0.02 else fail)(where, "overflow", round(r["overflow"], 3), "<= 0.02 m")
        if r["onPaper"]:
            (ok if r["fitsPaper"] else fail)(where, "fits_paper", r["fitsPaper"], "inside its paper")
        if r["anchored"]:
            x0, x1, y0, y1 = r["safeMinMax"]
            (ok if x0 >= 0.01 and x1 <= 0.99 and y0 >= 0.01 and y1 <= 0.99 else fail)(where, "on_screen", [round(v, 3) for v in r["safeMinMax"]], "inside 1-99% at 4:3..21:9")

    # texts that share a slip, a card or a panel must not print over each other
    groups = {}
    for r in rows:
        if r["decal"] or not r.get("bounds"):
            continue
        parts = r["path"].split("/")
        key = (r["scene"], r.get("role", ""), "/".join(parts[:-1]))
        groups.setdefault(key, []).append(r)
    for key, rs in groups.items():
        for i in range(len(rs)):
            for j in range(i + 1, len(rs)):
                a_, b_ = rs[i]["bounds"], rs[j]["bounds"]
                ox = min(a_[2], b_[2]) - max(a_[0], b_[0]); oy = min(a_[3], b_[3]) - max(a_[1], b_[1])
                where = f"{Path(key[0]).stem}:{key[2]} {rs[i]['path'].split('/')[-1]} x {rs[j]['path'].split('/')[-1]}" + (f" [{key[1]}]" if key[1] else "")
                (fail if ox > 0.005 and oy > 0.005 else ok)(where, "no_collision", [round(max(ox, 0), 3), round(max(oy, 0), 3)], "texts in one group do not overlap")

    # literals vs static atlases
    chars, sources = literals()
    chain = asset_chars("IBMPlexSans-Medium") | asset_chars("CormorantGaramond-SemiBold")   # TypeBuilder's fallbacks
    for stem in ("CormorantGaramond-SemiBold", "CormorantGaramond-SemiBoldItalic", "Newsreader16pt-Regular", "Newsreader16pt-Italic",
                 "Newsreader16pt-Medium", "IBMPlexSans-Medium", "IBMPlexSans-SemiBold"):
        have = asset_chars(stem) | chain
        lack = sorted(ch for ch in chars if ord(ch) not in have)
        (ok if not lack else fail)(f"atlas:{stem}", "literals", "".join(lack) + (f" e.g. {sources[lack[0]]}" if lack else ""), "every literal character drawable")

    # plates
    chk = subprocess.run([sys.executable, "-I", str(ROOT / "tools/art/arabic_plates.py"), "--check"], capture_output=True, text=True)
    (ok if chk.returncode == 0 else fail)("plates", "current", chk.stdout.strip().splitlines()[-1] if chk.stdout.strip() else chk.stderr[-200:], "all current")
    meta = json.loads((U / "Art/Places/places_art.json").read_text())["plates"]
    native_em_m, lens = 0.21, 2.8
    em720 = native_em_m * 720 / (2 * lens)
    for p in meta:
        h = plate_hairline(U / "Art/Places" / p["png"]) * em720 / p["em_px"]
        (ok if h >= 0.5 else fail)(f"plate:{p['id']}", "hairline", round(h, 2), ">= 0.5 px @720")
        cr = contrast(over(INK, PAPER, 0.9), PAPER)
        (ok if cr >= 4.5 else fail)(f"plate:{p['id']}", "contrast", round(cr, 2), ">= 4.5:1 on the card paper")

    out = Path(a.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.with_suffix(".json").write_text(json.dumps({"fonts": metrics, "texts": report, "findings": findings}, indent=1, ensure_ascii=False))
    fails = [f for f in findings if not f["pass"]]
    print(f"{len(findings) - len(fails)}/{len(findings)} type checks pass ({len(rows)} scene texts and {count} runtime blocks)")
    for f in fails:
        print("FAIL", f["check"], f["where"], f["value"], f["limit"])
    sys.exit(1 if fails else 0)


if __name__ == "__main__":
    main()
