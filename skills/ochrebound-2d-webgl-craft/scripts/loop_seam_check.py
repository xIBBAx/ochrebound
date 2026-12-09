#!/usr/bin/env python3
"""Does a looped audio bed have an audible seam?

    loop_seam_check.py BED.wav [--window-ms 50]

Reads a 16-bit PCM WAV (mono or stereo, any rate), plays it twice in memory and measures the wrap: the largest sample jump at
the join, and the level step between the 50 ms before and after it. Both are compared with the same measures taken across the
whole loop, so a naturally gusty or crackling bed is judged against itself. Standard library only.

Exit code 1 when the wrap stands out (a jump above the loop's 99.9th percentile, or a level step above its 90th percentile).
"""
import array
import math
import sys
import wave


def read(path):
    with wave.open(path, "rb") as w:
        if w.getsampwidth() != 2:
            raise SystemExit("16-bit PCM WAV only")
        ch, rate = w.getnchannels(), w.getframerate()
        data = array.array("h", w.readframes(w.getnframes()))
    if sys.byteorder == "big":
        data.byteswap()
    mono = [sum(data[i:i + ch]) / (ch * 32768.0) for i in range(0, len(data), ch)]
    return mono, rate


def rms_db(xs):
    if not xs:
        return -120.0
    return 20 * math.log10(math.sqrt(sum(x * x for x in xs) / len(xs)) + 1e-9)


def percentile(values, q):
    s = sorted(values)
    return s[min(len(s) - 1, int(q / 100.0 * len(s)))]


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    win_ms = 50.0
    if "--window-ms" in sys.argv:
        win_ms = float(sys.argv[sys.argv.index("--window-ms") + 1])
    x, rate = read(sys.argv[1])
    n = len(x)
    k = max(1, int(rate * win_ms / 1000))
    jumps = [abs(x[i + 1] - x[i]) for i in range(n - 1)]
    wrap_jump = abs(x[0] - x[-1])
    levels = [rms_db(x[i:i + k]) for i in range(0, n - k, k)]
    steps = [abs(levels[i + 1] - levels[i]) for i in range(len(levels) - 1)]
    wrap_step = abs(rms_db(x[-k:]) - rms_db(x[:k]))
    j999, s90 = percentile(jumps, 99.9), percentile(steps, 90)
    print(f"wrap jump {wrap_jump:.4f} (loop p99.9 {j999:.4f}); wrap level step {wrap_step:.2f} dB (loop p90 {s90:.2f} dB)")
    bad = wrap_jump > j999 or wrap_step > s90
    print("SEAM AUDIBLE" if bad else "seamless")
    raise SystemExit(1 if bad else 0)


if __name__ == "__main__":
    main()
