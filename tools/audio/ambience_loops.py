#!/usr/bin/env python3
"""The street's place beds (9 Dec 2026): three real CC0 field recordings cut into seamless loops for the web soundscape.

    ambience_loops.py OUTDIR

Each bed is a stretch chosen by listening analysis (the steadiest part, no strikes or voices), looped by fading its own tail out over its
head (equal power, in numpy) (so the wrap is inaudible), brought to -23 LUFS by one fixed gain (the game mixes them far under the -16.5 LUFS score)
and written as mono AAC. Sources, authors and licences are in audio/incoming/manifests and docs/ASSET_LICENSES.md.
"""
import subprocess
import sys
import wave
from pathlib import Path

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
INC = ROOT / "audio/incoming"
BEDS = {
    # name: (file, start s, end s): where it plays is decided by the game (WorldSoundscape)
    "water": ("water/fs-382322_freesound-stream-wav-by-sterferny.ogg", 2.0, 26.0),        # the well, by sterferny (CC0)
    "fire": ("lamp_hiss/fs-734665_freesound-candle-amp-oil-lamps-lighting-.ogg", 10.0, 25.0),   # forge and ovens, by Vrymaa (CC0)
    "breeze": ("wind/fs-181252_freesound-a-gentle-breeze-wind-3-by-mari.ogg", 10.0, 70.0),     # the High Parapet, by mario1298 (CC0)
}
XFADE = 1.5
LUFS = -23.0


def wavread(p):
    r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(p), "-f", "f32le", "-ac", "1", "-ar", "48000", "-"], capture_output=True, check=True)
    return 48000, np.frombuffer(r.stdout, np.float32).astype(np.float64)


def wavwrite(p, sr, y):
    with wave.open(str(p), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(sr)
        w.writeframes((np.clip(y, -1, 1) * 32767).astype("<i2").tobytes())


def run(args):
    r = subprocess.run(args, capture_output=True, text=True)
    if r.returncode:
        raise SystemExit(f"ffmpeg failed: {' '.join(args[:6])}...\n{r.stderr[-800:]}")
    return r


def main():
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "unity/Ochrebound/Assets/StreamingAssets/ambience"
    out.mkdir(parents=True, exist_ok=True)
    for name, (rel, t0, t1) in BEDS.items():
        src = INC / rel
        if not src.is_file():
            raise SystemExit(f"missing source {src}")
        length = t1 - t0
        raw = out / f"{name}.raw.wav"
        run(["ffmpeg", "-v", "error", "-y", "-ss", str(t0), "-t", str(length), "-i", str(src), "-ac", "1", "-ar", "48000",
             "-c:a", "pcm_f32le", str(raw)])
        # the loop: S[X:L], with its last X seconds faded out over the fade-in of S[0:X] (equal power). Its end then runs
        # straight into its start, S[X], with no step in level and no click
        sr, x = wavread(raw)
        n = int(XFADE * sr)
        y = x[n:].copy()
        t = np.linspace(0.0, 1.0, n, endpoint=False)
        y[-n:] = x[-n:] * np.cos(t * np.pi / 2) + x[:n] * np.sin(t * np.pi / 2)
        tmp = out / f"{name}.loop.wav"
        wavwrite(tmp, sr, y)
        raw.unlink()
        dst = out / f"{name}.m4a"
        # one fixed gain to the target loudness (measured): a single-pass loudnorm rides the gain, so the loop's end and its
        # start would not meet at the same level (measured 9 Dec: 5-6 dB steps at the wrap)
        r = run(["ffmpeg", "-hide_banner", "-i", str(tmp), "-af", "ebur128=framelog=quiet", "-f", "null", "-"])
        meas = float(r.stderr.rsplit("I:", 1)[1].split("LUFS")[0])
        run(["ffmpeg", "-v", "error", "-y", "-i", str(tmp), "-af", f"volume={LUFS - meas:.2f}dB,alimiter=limit=0.7:level=false",
             "-c:a", "aac", "-b:a", "80k", "-movflags", "+faststart", str(dst)])
        tmp.unlink()
        print(f"{name}: {dst.stat().st_size // 1024} KB, {length - XFADE:.1f} s loop from {rel} {t0}-{t1} s")


if __name__ == "__main__":
    main()
