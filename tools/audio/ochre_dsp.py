"""Shared audio maths for the soundtrack tools (numpy and scipy only): decoding through ffmpeg, BS.1770 loudness,
true peak, pitch and beat measurement. Imported by analyze_music.py, ingest_night_track.py and bake_envelopes.py."""
import re
import subprocess

import numpy as np
from scipy.ndimage import uniform_filter1d
from scipy.signal import find_peaks, lfilter, resample_poly, stft

SR = 44100
NOTE = ["C", "D\u266d", "D", "E\u266d", "E", "F", "G\u266d", "G", "A\u266d", "A", "B\u266d", "B"]
MODES = {
    "major": [0, 2, 4, 5, 7, 9, 11], "minor": [0, 2, 3, 5, 7, 8, 10], "harmonic minor": [0, 2, 3, 5, 7, 8, 11],
    "Dorian": [0, 2, 3, 5, 7, 9, 10], "Phrygian": [0, 1, 3, 5, 7, 8, 10], "Hijaz": [0, 1, 4, 5, 7, 8, 10],
    "Lydian": [0, 2, 4, 6, 7, 9, 11], "Mixolydian": [0, 2, 4, 5, 7, 9, 10],
}


def decode(path, sr=SR, channels=2):
    """The file's audio as float32 (samples, channels). Float, so an MP3's overs above full scale survive to be turned down."""
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(path), "-map", "0:a:0", "-ac", str(channels), "-ar", str(sr), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, np.float32).reshape(-1, channels).copy()


def probe(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a:0", "-show_entries",
                          "stream=codec_name,sample_rate,channels:format=duration", "-of", "default=nw=1", str(path)],
                         capture_output=True, text=True, check=True).stdout
    d = dict(line.split("=", 1) for line in out.split() if "=" in line)
    return {"codec": d["codec_name"], "sample_rate": int(d["sample_rate"]), "channels": int(d["channels"]), "duration": float(d["duration"])}


def ebur128(path):
    """Integrated loudness, range and true peak, measured by ffmpeg's EBU R128 meter."""
    out = subprocess.run(["ffmpeg", "-nostats", "-i", str(path), "-map", "0:a:0", "-af", "ebur128=peak=true", "-f", "null", "-"],
                         capture_output=True, text=True).stderr
    s = out[out.rindex("Summary:"):]
    g = lambda k: float(re.search(k + r":\s+(-?[\d.]+)", s).group(1))
    return {"lufs": g("I"), "lra": g("LRA"), "true_peak": g("Peak")}


# ---- BS.1770-4, so a gain can be worked out without a round trip through a file ----
def _k_weight(x, sr=SR):
    f0, G, Q = 1681.974450955533, 3.999843853973347, 0.7071752369554196
    K = np.tan(np.pi * f0 / sr); Vh = 10 ** (G / 20); Vb = Vh ** 0.4996667741545416
    a0 = 1 + K / Q + K * K
    b1 = [(Vh + Vb * K / Q + K * K) / a0, 2 * (K * K - Vh) / a0, (Vh - Vb * K / Q + K * K) / a0]
    a1 = [1, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0]
    f0, Q = 38.13547087602444, 0.5003270373238773
    K = np.tan(np.pi * f0 / sr); a0 = 1 + K / Q + K * K
    b2, a2 = [1, -2, 1], [1, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0]
    return lfilter(b2, a2, lfilter(b1, a1, x, axis=0), axis=0)


def short_term(x, sr=SR, win=3.0, hop=0.1):
    """K-weighted loudness over a sliding window (LUFS), one value per hop."""
    p = (_k_weight(x, sr) ** 2).sum(1)
    c = np.concatenate([[0], np.cumsum(p)])
    n, w, h = len(p), int(win * sr), int(hop * sr)
    at = np.arange(0, max(1, n - w + 1), h)
    return -0.691 + 10 * np.log10(np.maximum((c[at + w] - c[at]) / w, 1e-12)) if n >= w else np.array([-70.0])


def lufs(x, sr=SR):
    st = short_term(x, sr, 0.4, 0.1); p = 10 ** ((st + 0.691) / 10)
    p = p[st > -70]
    if not len(p): return -70.0
    rel = -0.691 + 10 * np.log10(p.mean()) - 10
    return float(-0.691 + 10 * np.log10(p[-0.691 + 10 * np.log10(p) > rel].mean()))


def true_peak_db(x):
    up = resample_poly(x, 4, 1, axis=0)
    return float(20 * np.log10(np.abs(up).max() + 1e-12))


# ---- pitch ----
def pitch_classes(mono, sr):
    """(all, bass): twelve pitch classes from the spectrum's own peaks, after taking out the recording's tuning."""
    f, _, Z = stft(mono, sr, nperseg=16384, noverlap=12288)
    M = np.abs(Z); band = np.where((f > 55) & (f < 2200))[0]
    hist, low = np.zeros(240), np.zeros(240)
    for j in range(M.shape[1]):
        m = M[:, j]; p, _ = find_peaks(m[band[0]:band[-1]], height=max(m[band].max() * 0.02, 1e-6)); p = p + band[0]
        if not len(p): continue
        a, b, c = (np.log(m[p + k] + 1e-12) for k in (-1, 0, 1))
        hz = (p + 0.5 * (a - c) / np.where(np.abs(a - 2 * b + c) < 1e-9, 1e-9, a - 2 * b + c)) * sr / 16384
        pc = (69 + 12 * np.log2(np.maximum(hz, 20) / 440)) % 12; w = m[p] ** 0.7; i = (pc * 20).astype(int) % 240
        np.add.at(hist, i, w); lo = hz < 180; np.add.at(low, i[lo], w[lo])
    cents = np.angle((hist * np.exp(2j * np.pi * (np.arange(240) + 0.5) / 20)).sum()) / (2 * np.pi) * 100
    def fold(h):
        g = np.roll(np.roll(h, -int(round(cents / 5))), 10).reshape(12, 20).sum(1); return g / max(g.sum(), 1e-9)
    return fold(hist), fold(low), float(cents)


def key_of(mono, sr):
    """Tonic and scale that best explain the pitch classes (the bass leans on the tonic). Ranked."""
    c, b, cents = pitch_classes(mono, sr); ranked = []
    for r in range(12):
        for name, steps in MODES.items():
            prof = np.full(12, 0.05); prof[[(r + s) % 12 for s in steps]] = 0.5
            third = 3 if 3 in steps else 4
            prof[(r + third) % 12] = 0.62; prof[(r + 7) % 12] = 0.8; prof[r] = 1.0
            ranked.append((float(np.corrcoef(prof, c)[0, 1] + 0.45 * np.corrcoef(np.eye(12)[r] + 0.4 * np.eye(12)[(r + 7) % 12], b)[0, 1]), NOTE[r], name))
    ranked.sort(reverse=True)
    return ranked, c, b, cents


# ---- beat ----
def onset(mono, sr, hop=128):
    _, _, Z = stft(mono, sr, nperseg=1024, noverlap=1024 - hop)
    o = np.maximum(np.diff(np.log1p(100 * np.abs(Z)), axis=1), 0).sum(0)
    return np.maximum(o - uniform_filter1d(o, int(0.4 * sr / hop)), 0), sr / hop


def tempo_of(mono, sr, lo=56, hi=126):
    """Beats a minute to 0.01, from how strongly the onsets repeat at a bar of four beats and at its sixteenths (so the
    answer is the felt beat, not a triplet or a half of it). Returns (bpm, bar strength, candidates)."""
    o, fr = onset(mono, sr); n = len(o)
    F = np.fft.rfft(o, 2 * n); ac = np.fft.irfft(np.abs(F) ** 2)[:n]; ac = ac / ac[0] / (1 - np.arange(n) / n)
    grid = np.arange(lo, hi, 0.01); score = np.empty(len(grid)); t = np.arange(len(o)) / fr
    lag = lambda beats, bpm: np.interp(np.asarray(beats) * 60 / bpm * fr, np.arange(n), ac)
    for i, bpm in enumerate(grid):
        bars = lag([4, 8, 12, 16, 20, 24, 28, 32], bpm).mean()
        score[i] = bars + 0.35 * lag([1, 2, 3, 5, 6, 7], bpm).mean() - 0.5 * lag([4.125, 8.125, 12.125, 0.625, 1.125], bpm).mean()
    pk, _ = find_peaks(score, distance=60); pk = pk[np.argsort(-score[pk])][:6]
    best = grid[pk[0]]
    # refine on the sixteenths' own phase over the whole piece
    fine = np.arange(best - 0.3, best + 0.3, 0.002)
    s = [abs((o * np.exp(2j * np.pi * t * bpm * 4 / 60)).sum()) for bpm in fine]
    k = int(np.argmax(s)); bpm = float(fine[k])
    return bpm, float(s[k] / o.sum()), [(round(float(grid[i]), 2), round(float(score[i]), 3)) for i in pk]
