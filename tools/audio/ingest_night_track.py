#!/usr/bin/env python3
"""Masters the night theme (OCHRE-03, "Night of the Basin") from the recording the owner supplies.

    ~/.venvs/ochrebound/bin/python -I tools/audio/ingest_night_track.py [--source FILE]

With no --source it looks in OCHRE_NIGHT_SOURCE, audio/incoming/, and beside the repository. What it does:

1. Loop. The piece is 4/4 at 90.00 BPM (a bar is 8/3 s). Its closing bars play the opening's own figure again, locked to
   the same grid (waveform correlation 0.91 to 0.95 at zero lag), so the loop is the first 56 bars (fourteen four-bar
   phrases, 149.333 s, 6,585,600 samples) and its first bar is cross-faded out of the recording's 57th. The file's end
   runs straight into its beginning in the source, so there is nothing to click. Encoder padding, the silent lead and the
   fading tail are left outside the loop.
2. Tone, half-way to the day theme's balance: the sub-bass a little down, the low mids and the upper mids a little up.
3. Level: slow riding (3 s loudness, 40 %) brings the whispered opening and the full middle closer, then one gain to
   -18.0 LUFS and a true-peak ceiling of -1.5 dBTP.

Every stage runs on the loop repeated three times and keeps the middle copy, so filters and level riding are as
continuous across the seam as anywhere else. Deterministic: the same recording gives the same file.
"""
import argparse
import json
import os
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import numpy as np
from scipy.signal import butter, resample_poly, sosfilt
from scipy.ndimage import gaussian_filter1d, minimum_filter1d

import ochre_dsp as dsp

ROOT = Path(__file__).resolve().parents[2]
UNITY = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Audio/night_theme.ogg"
OST = ROOT / "audio/ost/ochrebound_night_theme.ogg"
MASTER = ROOT / "audio/ost/masters/ochrebound_night_theme.flac"
REPORT = ROOT / "audio/ost/night_theme_report.json"
SR, BPM, BARS = dsp.SR, 90.0, 56
BAR = int(round(SR * 240 / BPM))          # 117,600 samples
TARGET_LUFS, CEILING_DBTP = -18.0, -1.5


def find_source(arg):
    tried = [p for p in (arg, os.environ.get("OCHRE_NIGHT_SOURCE"), ROOT / "audio/incoming/ochrebound_night.mp3",
                         ROOT.parent / "ochrebound_night.mp3", "/mnt/d/ochrebound_night.mp3", r"D:\ochrebound_night.mp3") if p]
    for p in tried:
        if Path(p).is_file(): return Path(p)
    sys.exit("The night recording was not found. Put it at audio/incoming/ochrebound_night.mp3, or run:\n"
             "  python -I tools/audio/ingest_night_track.py --source <path to ochrebound_night.mp3>")


def shelf(x, f0, gain_db, high):
    """A gentle first-order-slope shelf (RBJ cookbook, S = 0.7), as second-order sections."""
    A = 10 ** (gain_db / 40); w = 2 * np.pi * f0 / SR; c, s = np.cos(w), np.sin(w)
    al = s / 2 * np.sqrt((A + 1 / A) * (1 / 0.7 - 1) + 2); q = 2 * np.sqrt(A) * al; k = -1 if high else 1
    b = [A * ((A + 1) - k * (A - 1) * c + q), 2 * k * A * ((A - 1) - k * (A + 1) * c), A * ((A + 1) - k * (A - 1) * c - q)]
    a = [(A + 1) + k * (A - 1) * c + q, -2 * k * ((A - 1) + k * (A + 1) * c), (A + 1) + k * (A - 1) * c - q]
    return sosfilt(np.array([[*(np.array(b) / a[0]), 1, a[1] / a[0], a[2] / a[0]]]), x, axis=0)


def bell(x, f0, gain_db, Q):
    A = 10 ** (gain_db / 40); w = 2 * np.pi * f0 / SR; al = np.sin(w) / (2 * Q); c = np.cos(w); a0 = 1 + al / A
    return sosfilt(np.array([[(1 + al * A) / a0, -2 * c / a0, (1 - al * A) / a0, 1, -2 * c / a0, (1 - al / A) / a0]]), x, axis=0)


def ride(x, ratio=0.40, up=5.0, down=3.0):
    """Slow level riding toward the piece's own loud level."""
    hop = 0.1; st = dsp.short_term(x, SR, 3.0, hop); ref = np.percentile(st, 60)
    g = gaussian_filter1d(np.clip(-(st - ref) * ratio, -down, up), 12)       # about 1.2 s
    at = (np.arange(len(g)) * hop + 1.5) * SR
    return x * (10 ** (np.interp(np.arange(len(x)), at, g) / 20))[:, None]


def limit(x, ceiling_db):
    """True-peak look-ahead limiter (4x oversampled detection, 6 ms window). Idle below the ceiling."""
    ceil = 10 ** (ceiling_db / 20); up = np.abs(resample_poly(x, 4, 1, axis=0)).max(1)[: len(x) * 4].reshape(-1, 4).max(1)
    need = np.minimum(1.0, ceil / np.maximum(up, 1e-9))
    if need.min() >= 1.0: return x, 0.0
    g = gaussian_filter1d(minimum_filter1d(need, int(0.006 * SR)), int(0.0015 * SR))
    return x * g[:, None], float(-20 * np.log10(g.min()))


def seam(loop):
    """How the loop point compares with the rest of the piece: the sample step across it, and the brightness of its attack
    among all fifty-six downbeats (the loop point is one of them, so a click would stand out above the others)."""
    m = loop.mean(1); step = np.abs(np.diff(m)); join = abs(m[0] - m[-1])
    hp = sosfilt(butter(4, 6000, "high", fs=SR, output="sos"), np.tile(m, 2)); w = int(0.004 * SR)
    e = np.sqrt(np.convolve(hp ** 2, np.ones(w) / w, "same"))[len(m) // 2: len(m) // 2 + len(m)]
    at = lambda b: e.take((b * BAR - len(m) // 2) + np.arange(-w, 3 * w), mode="wrap")
    beats = np.array([at(b).max() for b in range(BARS)])
    return {"step_at_join": float(join), "median_step": float(np.median(step)), "p99_step": float(np.percentile(step, 99)),
            "attack_rank_of_join": int((beats > beats[0]).sum()) + 1, "downbeats": BARS}


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--source"); a = ap.parse_args()
    src = find_source(a.source); before = dsp.ebur128(src); x = dsp.decode(src).astype(np.float64)
    loud = np.abs(x).max(1) > 1e-3; lead, last = int(np.argmax(loud)), len(x) - 1 - int(np.argmax(loud[::-1]))
    start = max(0, lead - int(0.004 * SR)); L = BARS * BAR
    if start + L + BAR > len(x): sys.exit(f"the recording is too short for {BARS} bars and a one-bar cross-fade ({len(x) / SR:.2f} s)")
    body, after = x[start:start + L].copy(), x[start + L:start + L + BAR]
    head = body[:BAR]; r = float((head * after).sum() / np.sqrt((head ** 2).sum() * (after ** 2).sum()))
    # the two bars are the same music, so their cross-fade keeps amplitude (equal power would bulge by 3 dB)
    w = 0.5 - 0.5 * np.cos(np.pi * np.arange(BAR) / BAR); body[:BAR] = after * (1 - w[:, None]) + head * w[:, None]

    t = np.tile(body, (3, 1))
    t = sosfilt(butter(2, 24, "high", fs=SR, output="sos"), t, axis=0)
    t = shelf(t, 70, -1.5, False); t = bell(t, 320, 1.8, 0.7); t = shelf(t, 1400, 1.5, True)
    t = ride(t); t *= 10 ** ((TARGET_LUFS - dsp.lufs(t[L:2 * L])) / 20)
    t, gr = limit(t, CEILING_DBTP - 0.2); t *= 10 ** ((TARGET_LUFS - dsp.lufs(t[L:2 * L])) / 20)
    loop = t[L:2 * L]; s = seam(loop)

    MASTER.parent.mkdir(parents=True, exist_ok=True)
    rng = np.random.default_rng(20261210); dith = (rng.random(loop.shape) - rng.random(loop.shape)) / 32768
    pcm = np.clip(np.round((loop + dith) * 32767), -32768, 32767).astype("<i2").tobytes()
    raw = ["ffmpeg", "-v", "error", "-y", "-f", "s16le", "-ar", str(SR), "-ac", "2", "-i", "-", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact"]
    subprocess.run(raw + ["-c:a", "flac", "-compression_level", "12", str(MASTER)], input=pcm, check=True)
    subprocess.run(raw + ["-c:a", "libvorbis", "-q:a", "7", str(UNITY)], input=pcm, check=True)
    OST.write_bytes(UNITY.read_bytes())

    after_m = dsp.ebur128(UNITY); n = len(dsp.decode(UNITY))
    rep = {"source": src.name, "source_lead_silence_s": round(lead / SR, 4), "source_tail_silence_s": round((len(x) - 1 - last) / SR, 4),
           "before": before, "after": after_m, "bpm": BPM, "bars": BARS, "bar_samples": BAR, "loop_samples": L, "decoded_samples": n,
           "loop_seconds": L / SR, "crossfade_bars": 1, "splice_correlation": round(r, 3), "limiter_db": round(gr, 2), "seam": s,
           "ogg_bytes": UNITY.stat().st_size, "flac_bytes": MASTER.stat().st_size}
    REPORT.write_text(json.dumps(rep, indent=1) + "\n"); print(json.dumps(rep, indent=1))
    ok = n == L and abs(after_m["lufs"] - TARGET_LUFS) <= 0.3 and after_m["true_peak"] <= CEILING_DBTP and s["step_at_join"] <= s["p99_step"] and s["attack_rank_of_join"] > 3
    print("night theme:", "PASS" if ok else "FAIL"); sys.exit(0 if ok else 1)


if __name__ == "__main__":
    main()
