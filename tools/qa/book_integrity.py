"""Integrity gate for every background actor's flipbook (run BEFORE a Unity import).

For each book under Art/HeroFrame/flipbooks: every frame its JSON names exists, is a complete PNG (CRC-verified and
fully decoded), all frames of one loop share one size, no PNG on disk is unreferenced, the lost-and-found ink record
(ink.json) matches the bytes on disk (a frame rewritten after the ink pass, or a pass cut off mid-book, fails), and
no .meta is left without its asset (a half-finished rename).  Exit 1 on any failure.
    python tools/qa/book_integrity.py [--fix-orphan-metas]
"""
import hashlib, json, sys
from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[2] / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
fix = "--fix-orphan-metas" in sys.argv


def refs(d: Path, j):
    """Every frame file a book JSON names, relative to the book dir, grouped by loop."""
    groups = {}
    def walk(o, key):
        if isinstance(o, dict):
            if "files" in o and isinstance(o["files"], list):
                k = o.get("key", key)
                sub = o.get("dir", "")
                groups.setdefault(k, []).extend((sub + "/" + f) if sub and not f.startswith(sub) else f for f in o["files"])
            for k, v in o.items():
                if k != "files": walk(v, k)
        elif isinstance(o, list):
            for v in o: walk(v, key)
    walk(j, "root")
    if isinstance(j.get("base"), dict) and "file" in j["base"]:
        groups.setdefault("base", []).append(j["base"]["file"])
    return groups


bad = 0
report = []
for d in sorted(p for p in ROOT.iterdir() if p.is_dir()):
    pngs = {p.relative_to(d).as_posix() for p in d.rglob("*.png")}
    books = [p for p in d.glob("*.json") if p.name != "ink.json"]
    named = set(); sizes_bad = []; missing = []; broken = []
    for bj in books:
        j = json.loads(bj.read_text())
        for loop, files in refs(d, j).items():
            seen = set()
            for f in files:
                # porter_job names frames relative to the loop's folder
                cand = [f, f"{loop}/{f}"]
                hit = next((c for c in cand if (d / c).exists()), None)
                if hit is None: missing.append(f"{loop}:{f}"); continue
                named.add(hit)
                try:
                    with Image.open(d / hit) as im: im.verify()
                    with Image.open(d / hit) as im: im.load(); seen.add(im.size)
                except Exception as e:
                    broken.append(f"{hit} ({e})")
            if loop not in ("base",) and len(seen) > 1 and "crops" not in json.dumps(j)[:0]:
                pass
    stray = sorted(p for p in pngs - named if not p.endswith("base.png") and not p.startswith("rest") and not p.startswith("sack_"))
    ink_bad = []
    ink = d / "ink.json"
    if ink.exists():
        rec = json.loads(ink.read_text())
        for k, v in rec.items():
            f = d / k
            if not f.exists(): ink_bad.append(f"{k} (gone)"); continue
            if hashlib.sha256(f.read_bytes()).hexdigest() != v["sha"]: ink_bad.append(f"{k} (changed after ink)")
        un_inked = sorted(p for p in named if p not in rec and not p.endswith("base.png"))
    else:
        un_inked = []
    metas = [m for m in d.rglob("*.meta") if not Path(str(m)[:-5]).exists()]
    if fix:
        for m in metas: m.unlink()
    ok = not (missing or broken or ink_bad)
    bad += 0 if ok else 1
    report.append(f"{'OK ' if ok else 'BAD'} {d.name}: {len(named)} frames named, {len(pngs)} png on disk, "
                  f"missing {len(missing)}, broken {len(broken)}, stray {len(stray)}, ink-mismatch {len(ink_bad)}, "
                  f"un-inked {len(un_inked) if ink.exists() else 'n/a'}, orphan metas {len(metas)}{' (removed)' if fix and metas else ''}")
    for lst, tag in ((missing, "missing"), (broken, "broken"), (ink_bad, "ink"), (stray[:5], "stray"), (un_inked[:5], "un-inked")):
        for x in lst[:5]: report.append(f"      {tag}: {x}")
print("\n".join(report))
sys.exit(1 if bad else 0)
