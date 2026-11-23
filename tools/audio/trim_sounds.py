"""Choose, verify and trim the game's sounds from the sourced recordings (real-sound skill steps 2-3, for a game).

    /mnt/d/earshot/.local/bin/earshot-python -I tools/audio/trim_sounds.py

For each category: earshot ranks every sourced take against a plain description of the sound the game needs,
keeps strong/plausible matches, gates each on earshot `realness` ("real or pro-produced"), then
  * one-shots: earshot `find` returns sample-accurate trims of the best single events (skipping any marked as
    cutting into a sound); each is cut with its 5 ms pre-roll, faded out, and peak-normalised;
  * beds: a long stretch is cut and closed into a seamless loop with an equal-power crossfade, RMS-normalised.
Writes unity/Ochrebound/Assets/Ochrebound/Audio/<category>/*.ogg and audio/MANIFEST.json (provenance: source page,
author, licence, trim, rank z, p_real). Code only selects, trims, fades and levels: it never generates a sound.
"""
import json
import sys
from pathlib import Path

import numpy as np
import soundfile as sf
from earshot import api

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "audio/incoming"
DST = ROOT / "unity/Ochrebound/Assets/Ochrebound/Audio"
SR = 48000
# category: (source folder, description, kind, files to use, cuts per file, max seconds)
PLAN = {
    # Painterly revamp (23 Nov): the colossus's footfall across the valley, low, soft and far, felt more than heard
    "giant_step": ("giant_step", "a distant deep low thud, a heavy footstep far away", "event", 2, 2, 2.2),
    "stone_step": ("foot_stone", "a single boot footstep on stone", "event", 3, 3, 0.6),
    "wood_step": ("foot_wood", "a single footstep on a wooden plank", "event", 3, 3, 0.6),
    "land": ("land", "a person landing on the ground after a jump, a dull thud", "event", 3, 2, 0.8),
    "press": ("press", "a single dull heavy wooden thud", "event", 2, 3, 1.0),
    "plank_tap": ("plank_tap", "a single knock on a wooden plank", "event", 2, 4, 0.5),
    "lantern": ("lantern", "a metal hinge creak", "event", 2, 2, 1.8),
    "bridge": ("bridge", "a creak of old wood under weight", "event", 2, 3, 1.6),
    "paper": ("paper", "paper flapping in the wind", "event", 2, 3, 1.4),
    "wind": ("wind", "gentle outdoor wind breeze", "bed", 2, 1, 26.0),
    "town": ("town", "distant quiet town ambience", "bed", 1, 1, 30.0),
    "water": ("water", "a small stream of running water", "bed", 2, 1, 24.0),
    # repair pass (22 Nov)
    "dye_dip": ("dye_dip", "cloth plunged into a bucket of water, a splash and slosh", "event", 2, 2, 1.4),
    "dye_wring": ("dye_wring", "a wet cloth wrung out, water dripping", "event", 2, 2, 1.8),
    "cloth_hang": ("cloth_hang", "a piece of cloth flapped once", "event", 2, 2, 0.9),
    "paper_lay": ("paper_lay", "a sheet of paper laid down on a table", "event", 2, 2, 0.8),
    "mallet": ("mallet", "a wooden mallet striking a wooden plank once", "event", 2, 3, 0.6),
    "plane": ("plane", "a hand plane shaving along a wooden board", "event", 2, 2, 1.2),
    "paper_air": ("paper_air", "sheets of paper rustling in the air", "event", 2, 3, 1.6),
    "lamp_hiss": ("lamp_hiss", "a quiet oil lamp flame", "bed", 1, 1, 16.0),
    "shutter_iron": ("shutter_iron", "a metal shutter rattling briefly", "event", 2, 2, 1.4),
    "lattice_wind": ("lattice_wind", "wind whistling softly through wooden slats", "bed", 1, 1, 18.0),
    "meadow": ("meadow", "birds singing in a quiet summer meadow, a soft breeze through grass", "bed", 1, 1, 30.0),
}


def load(path):
    x, sr = sf.read(str(path), always_2d=True)
    x = x.mean(axis=1) if x.shape[1] > 1 else x[:, 0]
    if sr != SR:
        t = np.arange(int(len(x) * SR / sr)) / SR
        x = np.interp(t, np.arange(len(x)) / sr, x)
    return x


def manifest_index():
    idx = {}
    for m in (SRC / "manifests").glob("*.json"):
        for e in json.loads(m.read_text()):
            idx[Path(e["file"]).name] = e
    return idx


def main():
    DST.mkdir(parents=True, exist_ok=True)
    idx = manifest_index()
    out = []
    only = set(sys.argv[1:])
    for cat, (folder, query, kind, nfiles, ncuts, maxlen) in PLAN.items():
        if only and cat not in only:
            continue
        files = sorted(str(p) for p in (SRC / folder).glob("*.ogg"))
        if not files:
            print("no sources", cat); continue
        ranked = api.rank(files, query)["results"]
        keep = [r for r in ranked if r["verdict"] in ("strong", "plausible") and not r.get("near_silent")]
        d = DST / cat
        d.mkdir(parents=True, exist_ok=True)
        used = 0
        for r in keep:
            if used >= nfiles:
                break
            rl = api.realness(r["path"])
            if rl["verdict"] != "real or pro-produced":
                print("  reject (realness)", cat, r["name"], rl["verdict"]); continue
            x = load(r["path"])
            src = idx.get(r["name"], {})
            base = Path(r["name"]).stem[:48]
            if kind == "event":
                segs = [s for s in api.find(r["path"], query, top=ncuts + 3)["segments"]
                        if not s.get("cut") and s["verdict"] in ("strong", "plausible")][:ncuts]
                for k, s in enumerate(segs):
                    a, b = int(s["start"] * SR), int(min(s["end"], s["start"] + maxlen) * SR)
                    y = x[a:b].copy()
                    if len(y) < int(0.04 * SR):
                        continue
                    f = min(len(y) // 3, int(0.04 * SR))
                    y[-f:] *= np.linspace(1, 0, f) ** 2
                    y[: int(0.002 * SR)] *= np.linspace(0, 1, int(0.002 * SR))
                    y *= 10 ** (-3 / 20) / max(1e-6, np.abs(y).max())
                    fn = d / f"{base}_{k}.ogg"
                    sf.write(str(fn), y.astype(np.float32), SR, format="OGG", subtype="VORBIS")
                    out.append({"file": str(fn.relative_to(ROOT)), "category": cat, "trim_s": [s["start"], round(b / SR, 3)],
                                "match_z": s["z"], "p_real": rl["p_real"], **{k2: src.get(k2) for k2 in ("source", "id", "user", "title", "page", "licence_seen")}})
            else:
                start = min(2.0, max(0.0, len(x) / SR - maxlen))
                a, b = int(start * SR), int(min(len(x), (start + maxlen) * SR))
                y = x[a:b].copy()
                xf = int(min(1.5, len(y) / SR / 4) * SR)
                if len(y) < 4 * xf or xf <= 0:
                    continue
                head, tail = y[:xf], y[-xf:]
                t = np.linspace(0, np.pi / 2, xf)
                y = np.concatenate([tail * np.cos(t) + head * np.sin(t), y[xf:-xf]])   # seamless loop: tail -> head
                y *= 10 ** (-24 / 20) / max(1e-6, np.sqrt(np.mean(y ** 2)))
                y = np.clip(y, -0.95, 0.95)
                fn = d / f"{base}_loop.ogg"
                sf.write(str(fn), y.astype(np.float32), SR, format="OGG", subtype="VORBIS")
                out.append({"file": str(fn.relative_to(ROOT)), "category": cat, "trim_s": [round(start, 3), round(b / SR, 3)],
                            "loop_crossfade_s": round(xf / SR, 3), "match_z": r["z"], "p_real": rl["p_real"],
                            **{k2: src.get(k2) for k2 in ("source", "id", "user", "title", "page", "licence_seen")}})
            used += 1
        print(cat, "->", len([o for o in out if o["category"] == cat]), "clips from", used, "recordings", flush=True)
    mf = ROOT / "audio/MANIFEST.json"
    prev = json.loads(mf.read_text()) if mf.exists() and only else []
    prev = [p for p in prev if p["category"] not in {o["category"] for o in out}]
    mf.write_text(json.dumps(prev + out, indent=1))
    print("manifest", mf, len(prev + out))


if __name__ == "__main__":
    main()
