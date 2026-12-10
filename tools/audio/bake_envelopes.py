#!/usr/bin/env python3
"""Bakes what each piece of music does, moment by moment, for the Sound Folio's machines.

    ~/.venvs/ochrebound/bin/python -I tools/audio/bake_envelopes.py

A browser's audio graph does not give a Unity web build a usable spectrum (AudioSource.GetSpectrumData answers zeros), so
the machines never ask for one: each track ships a small table read at the track's own playing position. Thirty rows a
second, 21 bytes a row: overall, low, mid, high, attack, and sixteen tines from 82 Hz to 4.2 kHz for the acoustic comb.
Every column is normalised to its own loudest moments, so a quiet tine still moves.

Writes Resources/Soundtrack/Envelopes/<id>.bytes: "OCHE", version, rows a second, columns, rows (four little-endian
int32), then the rows. SoundtrackEnvelope.cs reads them.
"""
import json
import struct
import sys
import zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from scipy.signal import stft

import ochre_dsp as dsp

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Soundtrack/Envelopes"
SR, RATE, TINES = 24000, 30, 16
HOP = SR // RATE


def fall(v, per_second):
    """Instant rise, steady fall: the way a struck tine or a pen settles (dB-linear)."""
    k = 10 ** (-per_second / 20 / RATE); out = v.copy()
    for i in range(1, len(out)): out[i] = max(out[i], out[i - 1] * k)
    return out


def column(v, gamma=0.8):
    lo, hi = np.percentile(v, 8), max(np.percentile(v, 99.2), 1e-9)
    return np.clip((v - lo) / max(hi - lo, 1e-9), 0, 1) ** gamma


def bake(path):
    y = dsp.decode(path, SR, 1)[:, 0].astype(float); rows = len(y) // HOP
    f, _, Z = stft(y, SR, nperseg=2048, noverlap=2048 - HOP); M = np.abs(Z)[:, :rows]
    band = lambda lo, hi: np.sqrt((M[(f >= lo) & (f < hi)] ** 2).sum(0))
    cols = [column(fall(band(30, 12000), 24)), column(fall(band(30, 160), 18)), column(fall(band(160, 1800), 24)), column(fall(band(1800, 11000), 36))]
    L = np.log1p(60 * M); fl = np.maximum(np.diff(L, axis=1, prepend=L[:, :1]), 0).sum(0); fl = np.maximum(fl - np.convolve(fl, np.ones(13) / 13, "same"), 0)
    cols.append(column(fall(fl, 40), 1.0))
    edges = np.geomspace(82, 4200, TINES + 1)
    for lo, hi in zip(edges[:-1], edges[1:]):
        b = band(lo, max(hi, lo + 12)); rise = np.maximum(b - 0.75 * np.concatenate([[b[0]], b[:-1]]), 0)   # a tine is plucked, not held
        cols.append(column(fall(rise, 30), 0.9))
    t = (np.stack(cols, 1) * 255 + 0.5).astype(np.uint8)
    return b"OCHE" + struct.pack("<4i", 1, RATE, t.shape[1], t.shape[0]) + t.tobytes()


OUT.mkdir(parents=True, exist_ok=True); total = 0
for t in json.loads((ROOT / "tools/audio/soundtrack.json").read_text())["tracks"]:
    data = bake(ROOT / t["file"]); (OUT / (t["id"] + ".bytes")).write_bytes(data); total += len(data)
    print(f"{t['catalog']} {t['id']:8} {len(data) / 1024:6.1f} KB ({len(zlib.compress(data, 9)) / 1024:.1f} KB packed)")
print(f"all {total / 1024:.0f} KB")
