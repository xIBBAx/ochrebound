#!/usr/bin/env python3
"""Cut and master the spotted SFX library. Inputs and source provenance live in the private studio manifest.

    python scripts/audio_master.py --sources STUDIO/sources.json --proof qa/audio_qc_sheets

The source manifest maps the session's take names to {"path", "sha256", "license"} records.
48 kHz, 24-bit WAV masters and decoded delivery QC are saved under --proof; Vorbis clips and the
bank are replaced only after the whole selected delivery passes. Requires FFmpeg, SciPy, NumPy,
SoundFile, pyloudnorm and Matplotlib. Keep the NumPy/FFmpeg versions with the session.
"""
import argparse
import hashlib
import json
import math
import shutil
import subprocess
import tempfile
from fractions import Fraction
from pathlib import Path

import matplotlib
import numpy as np
import pyloudnorm as pyln
import soundfile as sf
from scipy import ndimage, signal

matplotlib.use("Agg")
from matplotlib import pyplot as plt
from matplotlib.colors import ListedColormap

ROOT = Path(__file__).resolve().parents[1]
STREAMING = ROOT / "unity/Ochrebound/Assets/StreamingAssets/foley"
BANK = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Audio/WorldCues.json"
RATE = 48000
METER = pyln.Meter(RATE)
KINDS = {
    "foot": (-22.0, -24.0, -20.0, 68, 8800),
    "presence": (-22.5, -24.0, -19.0, 65, 8800),
    "royal": (-23.5, -26.0, -21.0, 52, 7600),
    "titan": (-14.5, -16.0, -13.0, 23, 6800),
    "power": (-16.1, -17.0, -14.0, 52, 8900),
    "bed": (-26.0, -28.0, -24.0, 44, 8900),
}


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def amp(db):
    return 10 ** (db / 20)


def level(x):
    return 20 * np.log10(np.maximum(1e-10, x))


def samples(seconds):
    return round(seconds * RATE)


def envelope(length, start, end):
    y = np.ones(length)
    a, b = min(samples(start), length // 3), min(samples(end), length // 2)
    if a:
        y[:a] = np.sin(np.linspace(0, np.pi / 2, a)) ** 2
    if b:
        y[-b:] = np.cos(np.linspace(0, np.pi / 2, b)) ** 2
    return y[:, None]


def filt(x, cutoff, kind, order=2):
    return signal.sosfiltfilt(signal.butter(order, cutoff, fs=RATE, btype=kind, output="sos"), x, axis=0)


def shorten(x, seconds):
    count = samples(seconds)
    return np.pad(x[:count], ((0, max(0, count - len(x))), (0, 0)))


def ratio_pitch(x, rate):
    if rate == 1:
        return x
    ratio = Fraction(1 / rate).limit_denominator(256)
    return signal.resample_poly(x, ratio.numerator, ratio.denominator, axis=0)


def equal_power_loop(x, seconds):
    n = samples(seconds)
    if len(x) <= 2 * n:
        raise ValueError("a loop needs two overlap lengths of sound")
    result = x[n:].copy()
    theta = np.linspace(0, np.pi / 2, n, endpoint=False)[:, None]
    result[-n:] = x[-n:] * np.cos(theta) + x[:n] * np.sin(theta)
    # Put the codec boundary at a naturally quiet stretch after laying the long crossfade.
    delta = np.max(np.abs(np.diff(result, axis=0)), axis=1)
    energy = ndimage.uniform_filter1d(np.abs(result).mean(axis=1), samples(.045))
    cut = 1 + int(np.argmin(1.5 * (np.roll(delta, 1) + delta) + .2 * energy[:-1]))
    result = np.roll(result, -cut, axis=0)
    fade = np.sin(np.linspace(0, np.pi / 2, samples(.016)))[:, None] ** 2
    boundary = .5 * (result[0] + result[-1])
    result[:len(fade)] = boundary * (1 - fade) + result[:len(fade)] * fade
    result[-len(fade):] = boundary * (1 - fade[::-1]) + result[-len(fade):] * fade[::-1]
    return result


def loudness(x):
    # BS.1770 integrates 400 ms frames. Only the meter pads shorter events.
    meter_input = np.pad(x, ((0, max(0, samples(.4) - len(x))), (0, 0)))
    return float(METER.integrated_loudness(meter_input))


def true_peak(x):
    return float(level(np.abs(signal.resample_poly(x, 4, 1, axis=0)).max()))


class Session:
    def __init__(self, source_file, ffmpeg):
        self.sources = json.loads(source_file.read_text(encoding="utf-8"))
        self.ffmpeg = ffmpeg
        self.cache = {}
        self.selects = {}
        self.used = set()

    def recording(self, name, channels):
        self.used.add(name)
        key = name, channels
        if key not in self.cache:
            record = self.sources[name]
            path = Path(record["path"])
            if record["license"] not in {"CC0-1.0", "Gemini original output"} or digest(path) != record["sha256"]:
                raise ValueError(f"unverified input {name}")
            raw = subprocess.run(
                [self.ffmpeg, "-v", "error", "-i", str(path), "-vn", "-ac", str(channels),
                 "-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True,
            ).stdout
            self.cache[key] = np.frombuffer(raw, dtype="<f4").reshape(-1, channels)
        return self.cache[key]

    def attacks(self, name, low, high, separation):
        key = name, low, high, separation
        if key not in self.selects:
            x = self.recording(name, 1)
            steady = filt(x, [low, high], "bandpass").ravel()
            # Mean absolute amplitude and rise across consecutive 4 ms frames.
            stride = samples(.004)
            frames = np.abs(steady[:len(steady) // stride * stride].reshape(-1, stride)).mean(axis=1)
            frames = ndimage.uniform_filter1d(frames, 3)
            onset = np.maximum(0, frames - ndimage.minimum_filter1d(frames, 14, origin=6))
            peaks, _ = signal.find_peaks(
                onset, distance=math.ceil(separation / .004), prominence=max(5e-5, onset.max() * .11)
            )
            valid = peaks[(peaks > 4) & (peaks * stride < len(x) - samples(.14))]
            if not len(valid):
                # Some close one-shot recordings start on their transient.
                edge = int(np.argmax(onset))
                if onset[edge] < 1e-5:
                    raise ValueError(f"no audible attack in {name}")
                valid = [edge]
            starts = []
            for peak in valid:
                begin = peak
                while begin > max(0, peak - 14) and onset[begin] > onset[peak] * .13:
                    begin -= 1
                starts.append(max(0, (begin - 2) * stride))
            self.selects[key] = starts
        return self.selects[key]

    def cut(self, spec, channels, index):
        source = spec["take"]
        x = self.recording(source, channels)
        at = samples(spec.get("start", 0))
        if "hit" in spec:
            attack = self.attacks(source, spec.get("detect_low", 90), spec.get("detect_high", 4100),
                                  spec.get("separation", .24))
            n = (index + spec["hit"]) % len(attack)
            at = attack[n]
        span = samples(spec["length"])
        if at < 0 or at >= len(x) - samples(.08):
            raise ValueError(f"bad select in {source} at {at/RATE:.3f}s")
        y = x[at:at + span].astype(np.float64)
        if spec.get("low"):
            y = filt(y, spec["low"], "highpass")
        if spec.get("high"):
            y = filt(y, spec["high"], "lowpass")
        y = ratio_pitch(y, spec.get("rate", 1))
        if spec.get("shape"):
            y *= envelope(len(y), *spec["shape"])
        ref = np.percentile(np.abs(y), 96)
        if ref < .0002:
            raise ValueError(f"silent select in {source} at {at/RATE:.3f}s")
        return y * (amp(spec.get("db", 0)) / ref)

    def assemble(self, recipe, index):
        ch = recipe.get("channels", 1)
        if "takes" in recipe:
            layers = recipe["takes"][index]
        else:
            layers = recipe["layers"]
        mix = np.zeros((samples(recipe["seconds"]), ch))
        for layer in layers:
            x = self.cut(layer, ch, index)
            start = samples(layer.get("offset", 0))
            n = min(len(x), len(mix) - start)
            if n >= len(mix) or layer.get("fill"):
                x = shorten(x, len(mix) / RATE)
                n = len(mix) - start
            mix[start:start + n] += x[:n]
        return mix


def master(x, recipe):
    kind, overlap = recipe['kind'], recipe.get('loop', 0)
    target, _, _, highpass, lowpass = KINDS[kind]
    x -= np.mean(x, axis=0)
    x = filt(filt(x, highpass, "highpass"), lowpass, "lowpass")
    if "chest" in recipe:
        resonance = filt(x, recipe["chest"], "bandpass")
        x = x * .40 + resonance * 1.30
    # Gentle subtractive de-harshing, one wide band that follows the material.
    harsh = filt(x, [2400, 5700], "bandpass")
    crest = np.sqrt(np.mean(harsh**2) / max(1e-10, np.mean(x**2)))
    x -= harsh * (1 - amp(-float(np.clip(2.0 + crest * 6, 2.0, 5.0))))
    # Short common stone reflections. The distant tail and air absorption happen in the mixer.
    dry = x.copy()
    for time, gain in ((.013, .049), (.028, -.025), (.043, .018)):
        t = samples(time)
        x[t:] += dry[:-t] * gain
    if overlap:
        x = equal_power_loop(x, overlap)
        x -= np.mean(x, axis=0)
    else:
        env = np.max(np.abs(x), axis=1)
        audible = np.flatnonzero(env > max(1e-7, env.max() * .019))
        if len(audible):
            first = max(0, audible[0] - samples(.065))
            last = min(len(x), audible[-1] + samples(.115))
            x = x[first:max(first + samples(.18), last)].copy()
        fade = envelope(len(x), .012 if kind == "foot" else .022, .036 if kind == "foot" else .075)
        # Remove offset in the windowed signal while keeping both edges exactly zero.
        x -= (x * fade).sum(axis=0) / fade.sum()
        x *= fade

    x *= amp(target - loudness(x))
    # A soft knee only for exceptional transient peaks. Keep 0.4 dB for the encoder.
    ceiling = amp(-2.9 if kind == "titan" else -2.65)
    knee = ceiling * .75
    for _ in range(3):
        if kind == "titan":
            # Scale the whole waveform around each pressure crest, rather than rounding
            # individual sub-bass cycles into a saturated flat top.
            local = ndimage.maximum_filter1d(np.max(np.abs(x), axis=1), samples(.012))
            need_gain = np.minimum(1, ceiling / np.maximum(1e-7, local))
            reduction = ndimage.minimum_filter1d(need_gain, samples(.032))
            x *= ndimage.uniform_filter1d(reduction, samples(.017))[:, None]
        else:
            over = np.maximum(0, np.abs(x) - knee)
            x = np.sign(x) * (np.minimum(abs(x), knee) + (ceiling - knee) * np.tanh(over / (ceiling - knee)))
        need = target - loudness(x)
        if need < .3:
            break
        if need > .5 and not overlap:
            # A broad parallel compression stage lifts texture without letting long
            # silences decide how loud a short contact can be.
            x *= amp(min(need, 2.5))
    # Nonlinear peak control can add a small mean on asymmetric heel impacts.
    end_mask = np.ones((len(x), 1)) if overlap else envelope(len(x), .008, .013)
    x -= end_mask * x.sum(axis=0) / end_mask.sum()
    if (peak := true_peak(x)) > level(ceiling):
        x *= amp(level(ceiling) - peak)
    return x


def inspect(x, recipe, path):
    kind = recipe["kind"]
    loop = recipe.get("loop", 0)
    _, minimum, maximum, _, _ = KINDS[kind]
    loud, peak = loudness(x), true_peak(x)
    dc = float(np.max(np.abs(x.mean(axis=0))))
    mono = x.mean(axis=1)
    freqs, spectrum = signal.welch(mono, RATE, nperseg=min(4096, len(mono)))
    whole = spectrum.sum()
    harsh = float(spectrum[(freqs >= 3000) & (freqs <= 6000)].sum() / whole)
    alias = float(spectrum[freqs > 15500].sum() / whole)
    shape = spectrum[(freqs > 120) & (freqs < 9000)]
    flat = float(np.exp(np.log(shape + 1e-20).mean()) / (shape.mean() + 1e-20))
    jump = float(np.max(np.abs(x[0] - x[-1])))
    normal = np.quantile(np.abs(np.diff(x, axis=0)), .995)
    window = samples(.02)
    def color(y):
        spectrum = np.abs(np.fft.rfft(y * np.hanning(len(y)))) ** .5
        return spectrum / max(spectrum.sum(), 1e-10)

    flux = float(np.abs(color(mono[:window]) - color(mono[-window:])).sum() * .5)
    start = np.flatnonzero(np.max(np.abs(x), axis=1) > np.abs(x).max() * .018)
    head = float(start[0] / RATE) if len(start) else math.inf
    tail = float((len(x) - 1 - start[-1]) / RATE) if len(start) else math.inf
    fundamental = None
    if kind == "titan":
        hz, power = signal.welch(mono, RATE, nperseg=min(32768, len(mono)))
        low = np.flatnonzero((hz >= 29) & (hz < 130))
        fundamental = float(round(hz[low[np.argmax(power[low])]], 2))
    fails = []
    if not minimum <= loud <= maximum:
        fails.append("loudness")
    if peak > (-1.5 if kind == "titan" else -1.0):
        fails.append("true peak")
    if dc > .0013:
        fails.append("DC offset")
    if harsh > recipe.get("harsh_max", .36) or alias > .008 or flat > .72:
        fails.append("spectral balance")
    if loop and (jump > max(.0015, normal * 1.4) or flux > .54):
        fails.append("loop continuity")
    if not loop and (head > .42 or tail > .34 or max(np.max(abs(x[0])), np.max(abs(x[-1]))) > .0025):
        fails.append("one-shot edges")
    return {
        "cue": recipe["cue"], "file": path.name, "kind": kind, "seconds": round(len(x) / RATE, 4),
        "channels": x.shape[1], "bytes": path.stat().st_size, "lufs": round(loud, 2),
        "dbtp": round(peak, 2), "dc": round(dc, 6), "harsh_ratio": round(harsh, 4),
        "flatness": round(flat, 4), "hf_ratio": round(alias, 6), "loop": bool(loop),
        "seam_step": round(jump, 6), "seam_flux": round(flux, 3) if loop else None,
        "head": round(head, 3), "tail": round(tail, 3), "sub_peak_hz": fundamental, "fails": fails,
    }


def sheets(assets, path):
    path.mkdir(parents=True, exist_ok=True)
    plt.rcParams.update({"figure.facecolor": "#f3e9dc", "axes.facecolor": "#f3e9dc",
                         "text.color": "#493227", "axes.labelcolor": "#493227",
                         "axes.edgecolor": "#493227", "xtick.color": "#493227", "ytick.color": "#493227"})
    palette = ListedColormap(["#f3e9dc", "#bd8b53", "#493227"])
    for page in range(0, len(assets), 8):
        group = assets[page:page + 8]
        fig, grid = plt.subplots(len(group), 2, figsize=(13, 1.75 * len(group)), squeeze=False)
        fig.subplots_adjust(hspace=.63, wspace=.15, bottom=.04, top=.97)
        for (wav, stat), (a, b) in zip(group, grid, strict=True):
            y, _ = sf.read(wav, always_2d=True)
            x = y.mean(axis=1)
            t = np.arange(len(x)) / RATE
            step = max(1, len(t) // 15000)
            a.plot(t[::step], x[::step], color="#493227", linewidth=.6)
            a.set_ylim(-.9, .9)
            a.set_title(f"{stat['file']} | {stat['lufs']:.1f} LUFS | {stat['dbtp']:.1f} dBTP",
                        loc="left", fontsize=9)
            n = min(len(x), 1024)
            f, ts, power = signal.spectrogram(x, RATE, nperseg=n, noverlap=n * 3 // 4)
            b.pcolormesh(ts, f[1:], level(np.sqrt(power[1:])), shading="auto", cmap=palette, vmin=-103, vmax=-32)
            b.set_yscale("log")
            b.set_ylim(48, 13000)
            for ax in (a, b):
                ax.tick_params(labelsize=8)
                ax.set_xlim(0, t[-1])
        fig.savefig(path / f"sheet-{page // 8 + 1:02d}.png", dpi=130)
        plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sources", required=True, type=Path)
    parser.add_argument("--proof", required=True, type=Path)
    parser.add_argument("--plan", type=Path, default=Path(__file__).with_name("audio_spotting.json"))
    parser.add_argument("--ffmpeg", default="ffmpeg")
    parser.add_argument("--check-cue", action="append", default=[], help="analyze only, with no delivery update")
    parser.add_argument("--no-sheets", action="store_true")
    args = parser.parse_args()
    spec = json.loads(args.plan.read_text(encoding="utf-8"))
    session = Session(args.sources, args.ffmpeg)
    proof = args.proof
    proof.mkdir(parents=True, exist_ok=True)
    masters = proof / "masters"
    masters.mkdir(exist_ok=True)
    used = set()
    rows, qc, plots = [], [], []
    with tempfile.TemporaryDirectory(dir=proof) as tmp:
        stage = Path(tmp)
        for recipe in spec:
            cue = recipe["cue"]
            if args.check_cue and cue not in args.check_cue:
                continue
            count = len(recipe["takes"]) if "takes" in recipe else recipe.get("count", 1)
            clips = []
            for i in range(count):
                x = session.assemble(recipe, i)
                x = master(x, recipe)
                wav = masters / f"{cue}_{i + 1:02d}.wav"
                sf.write(wav, x, RATE, subtype="PCM_24")
                output = stage / f"{cue}_{i + 1:02d}.ogg"
                codec = [args.ffmpeg, "-v", "error", "-y", "-i", str(wav), "-map_metadata", "-1",
                         "-c:a", "libvorbis", "-q:a", "4", "-metadata", "artist=Ibrahim Sultan"]
                subprocess.run(codec + [str(output)], check=True)
                encoded, sr = sf.read(output, always_2d=True)
                assert sr == RATE
                stat = inspect(encoded, recipe, output)
                for _ in range(2):
                    if not {"true peak", "DC offset"}.intersection(stat["fails"]):
                        break
                    limit = -1.5 if recipe["kind"] == "titan" else -1.0
                    trim = min(0, limit - .20 - stat["dbtp"])
                    x *= amp(trim)
                    edge = np.ones((len(x), 1)) if recipe.get("loop") else envelope(len(x), .008, .013)
                    x -= edge * encoded.mean(axis=0)
                    sf.write(wav, x, RATE, subtype="PCM_24")
                    subprocess.run(codec + [str(output)], check=True)
                    encoded, _ = sf.read(output, always_2d=True)
                    stat = inspect(encoded, recipe, output)
                stat["sha256"] = digest(output)
                hashed = output.with_name(f"{output.stem}_{stat['sha256'][:10]}.ogg")
                output.rename(hashed)
                output = hashed
                stat["file"] = hashed.name
                stat["master_sha256"] = digest(wav)
                clips.append({"file": output.name, "seconds": stat["seconds"]})
                qc.append(stat)
                plots.append((wav, stat))
            rows.append({"cue": cue, "loop": bool(recipe.get("loop")), "clips": clips})
            used.add(cue)
            print(cue, count, "; ".join(sorted({f for q in qc if q["cue"] == cue for f in q["fails"]}))
                  or "passed", flush=True)
        if args.check_cue and set(args.check_cue) != used:
            raise ValueError("unknown cue in --check-cue")
        (proof / ("selection-qc.json" if args.check_cue else "audio-qc.json")).write_text(
            json.dumps(qc, indent=2, allow_nan=False) + "\n", encoding="utf-8"
        )
        if not args.no_sheets:
            sheets(plots, proof)
        bad = [row for row in qc if row["fails"]]
        (proof / "provenance.json").write_text(json.dumps({
            name: session.sources[name] for name in sorted(session.used)
        }, indent=2) + "\n", encoding="utf-8")
        if bad:
            raise SystemExit(f"Rejected {len(bad)}/{len(qc)} clips. See the quality report.")
        if args.check_cue:
            return
        STREAMING.mkdir(parents=True, exist_ok=True)
        BANK.parent.mkdir(parents=True, exist_ok=True)
        previous = {clip["file"] for cue in json.loads(BANK.read_text())["cues"] for clip in cue["clips"]} if BANK.exists() else set()
        current = {clip["file"] for cue in rows for clip in cue["clips"]}
        for name in current:
            if not (STREAMING / name).exists():
                shutil.copyfile(stage / name, STREAMING / name)
        temporary_bank = BANK.with_suffix(".tmp")
        temporary_bank.write_text(json.dumps({"cues": rows}, separators=(",", ":")) + "\n", encoding="utf-8")
        temporary_bank.replace(BANK)
        for old in previous - current:
            if Path(old).name == old and old.endswith(".ogg"):
                (STREAMING / old).unlink(missing_ok=True)
                (STREAMING / (old + ".meta")).unlink(missing_ok=True)
        print(f"Delivered {len(qc)} cues ({sum(x['bytes'] for x in qc):,} bytes).")


if __name__ == "__main__":
    main()
