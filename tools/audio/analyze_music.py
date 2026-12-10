#!/usr/bin/env python3
"""Measures every piece of music in Ochrebound: key and scale, tempo and bar, loudness, true peak, length and silence,
and how well the day's and the night's themes cross-fade.

    ~/.venvs/ochrebound/bin/python -I tools/audio/analyze_music.py [--extra FILE ...]

Reads tools/audio/soundtrack.json, writes audio/ost/analysis.json and prints the table. Needs ffmpeg, numpy and scipy.
The key and the tempo are measurements of the recording, not what it was asked to be.
"""
import argparse
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np

import ochre_dsp as dsp

ROOT = Path(__file__).resolve().parents[2]


def measure(path):
    info = dsp.probe(path); x = dsp.decode(path); mono = dsp.decode(path, 22050, 1)[:, 0].astype(float)
    loud = np.abs(x).max(1) > 1e-3; n = len(x)
    ranked, pcs, bass, cents = dsp.key_of(mono, 22050); bpm, strength, cands = dsp.tempo_of(mono, 22050)
    return {"duration_s": round(n / dsp.SR, 3), "sample_rate": info["sample_rate"], "channels": info["channels"], "codec": info["codec"],
            "bytes": Path(path).stat().st_size, "lead_silence_s": round(int(np.argmax(loud)) / dsp.SR, 3), "tail_silence_s": round(int(np.argmax(loud[::-1])) / dsp.SR, 3),
            **dsp.ebur128(path), "key": f"{ranked[0][1]} {ranked[0][2]}", "key_runners_up": [f"{r[1]} {r[2]} ({r[0]:.2f})" for r in ranked[:4]], "tuning_cents": round(cents, 1),
            "pitch_classes": {k: round(float(v), 3) for k, v in zip(dsp.NOTE, pcs)},
            "bpm": round(bpm, 2), "beat_s": round(60 / bpm, 4), "bar_s": round(240 / bpm, 4), "beat_strength": round(strength, 2), "tempo_candidates": cands}


def blend(day, night):
    """What a cross-fade between the two would meet: shared tonic, shared notes, and how far apart their beats drift."""
    top = lambda m: {k for k, v in sorted(m["pitch_classes"].items(), key=lambda z: -z[1])[:7]}
    d, n = top(day), top(night); drift = abs(1 - day["bpm"] / night["bpm"])
    a = np.array(list(day["pitch_classes"].values())); b = np.array(list(night["pitch_classes"].values()))
    return {"tonic_day": day["key"], "tonic_night": night["key"], "same_tonic": day["key"].split()[0] == night["key"].split()[0],
            "shared_of_seven_strongest_notes": len(d & n), "pitch_class_correlation": round(float(np.corrcoef(a, b)[0, 1]), 2),
            "tempo_ratio": round(night["bpm"] / day["bpm"], 4), "beat_drift_over_5s_cross_ms": round(drift * 5000, 0),
            "loudness_gap_lu": round(night["lufs"] - day["lufs"], 1)}


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--extra", nargs="*", default=[]); a = ap.parse_args()
    spec = json.loads((ROOT / "tools/audio/soundtrack.json").read_text())["tracks"]; out = {}
    rows = [(t["catalog"], t["id"], t["title"], ROOT / t["file"]) for t in spec] + [("extra", Path(e).stem, Path(e).name, Path(e)) for e in a.extra]
    print(f"{'':9}{'title':27}{'key':20}{'BPM':>7}{'bar s':>8}{'LUFS':>7}{'LRA':>6}{'dBTP':>7}{'length':>9}{'lead':>7}{'tail':>7}{'MB':>6}")
    for cat, tid, title, path in rows:
        if not path.is_file(): print(f"{cat:9}{title:27}missing: {path}"); continue
        m = out[tid] = measure(path); m["catalog"], m["title"] = cat, title
        print(f"{cat:9}{title:27}{m['key']:20}{m['bpm']:7.2f}{m['bar_s']:8.4f}{m['lufs']:7.1f}{m['lra']:6.1f}{m['true_peak']:7.1f}{m['duration_s']:9.2f}{m['lead_silence_s']:7.3f}{m['tail_silence_s']:7.3f}{m['bytes'] / 1e6:6.2f}", flush=True)
    rep = {"tracks": out}
    if "street" in out and "night" in out:
        rep["day_to_night"] = blend(out["street"], out["night"]); print(json.dumps(rep["day_to_night"], ensure_ascii=False, indent=1))
    (ROOT / "audio/ost/analysis.json").write_text(json.dumps(rep, indent=1, ensure_ascii=False) + "\n")


if __name__ == "__main__":
    main()
