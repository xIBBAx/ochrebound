"""Copy the painted prologue planes and the two characters' prologue drawings into Unity (Art/Prologue/), trimmed of
nothing (the planes register exactly: every one is the full frame of its tableau's camera).
    ~/.venvs/ochrebound/bin/python -I tools/art/prologue_export.py"""
import json, shutil
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "art/build/prologue/frames"
DST = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Prologue"
DST.mkdir(parents=True, exist_ok=True)
out = {}
for d in sorted(SRC.iterdir()):
    f = d / "000.png"
    if f.exists():
        shutil.copyfile(f, DST / f"{d.name}.png"); out[d.name] = f"{d.name}.png"
for ch, a in (("ishia", "pro_read"), ("kai", "pro_watch")):
    f = ROOT / f"art/build/{ch}/frames/{a}/000.png"
    if f.exists():
        shutil.copyfile(f, DST / f"{ch}_{a}.png"); out[f"{ch}_{a}"] = f"{ch}_{a}.png"
        meta = json.loads((ROOT / f"art/build/{ch}/frames/{a}/meta.json").read_text())
        d0 = meta["drawings"][0]; out[f"{ch}_{a}_pivot_px"] = meta.get("pivot_px"); out[f"{ch}_{a}_px_per_m"] = meta.get("px_per_m")
(DST / "prologue.json").write_text(json.dumps(out, indent=1))
print(json.dumps(out))
