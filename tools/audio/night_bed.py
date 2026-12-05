"""Night of the Basin (5 Dec 2026): the night's air, one seamless 60 s loop made from three CC0 field recordings
(audio/incoming, provenance in audio/incoming/manifests): a lone cricket close by (freesound 198545, kvgarlic), a gentle
stream far off down the aqueduct's channel (446019, BurghRecords: low-passed and quiet, so it reads as distance), and a
soft night breeze underneath (697217, dhallcomposer). Real recordings only, nothing synthesized. The loop point is a 3 s
equal-power crossfade of the take's tail onto its head. Loudness is set to -30 LUFS integrated: a bed under the hushed
score, never a foreground. Writes unity/Ochrebound/Assets/Ochrebound/Resources/Audio/night_bed.ogg.

    ~/.venvs/ochrebound/bin/python -I tools/audio/night_bed.py
"""
import subprocess
from pathlib import Path

import numpy as np

ROOT = Path("/mnt/d/ochrebound")
IN = ROOT / "audio/incoming"
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Audio/night_bed.ogg"
SR, LEN, XF = 48000, 60.0, 3.0
LAYERS = [  # file, start s, gain dB, ffmpeg filter (distance)
    (IN / "night_crickets/fs-198545_freesound-lonecricketseptember2013-wav-b.ogg", 4.0, 0.0, "highpass=f=1800"),
    (IN / "water/fs-446019_freesound-gentle-stream-natural-stream-s.ogg", 0.0, -11.0, "lowpass=f=900,highpass=f=140"),
    (IN / "wind/fs-697217_freesound-looping-gentle-wind-ambience-o.ogg", 0.0, -6.0, "lowpass=f=700,highpass=f=60"),
]


def read(path, start, filt, n):
    cmd = ["ffmpeg", "-v", "error", "-stream_loop", "-1", "-ss", str(start), "-i", str(path), "-af", f"{filt},aformat=channel_layouts=stereo",
           "-ar", str(SR), "-t", str(n / SR), "-f", "f32le", "-"]
    x = np.frombuffer(subprocess.run(cmd, check=True, capture_output=True).stdout, np.float32).reshape(-1, 2)
    if len(x) < n - SR // 10:
        raise SystemExit(f"{path.name}: only {len(x) / SR:.1f} s")
    x = np.pad(x, ((0, max(0, n - len(x))), (0, 0)), mode="edge")       # a decoder's last few samples short
    return x[:n].astype(np.float64)


def main():
    n, x = int((LEN + XF) * SR), int(XF * SR)
    mix = np.zeros((n, 2))
    for path, st, g, filt in LAYERS:
        mix += read(path, st, filt, n) * 10 ** (g / 20)
    t = np.linspace(0, np.pi / 2, x)[:, None]
    body = mix[:int(LEN * SR)].copy()
    body[:x] = mix[:x] * np.sin(t) + mix[int(LEN * SR):int(LEN * SR) + x] * np.cos(t)     # the tail rolls into the head
    tmp = OUT.with_suffix(".wav")
    OUT.parent.mkdir(parents=True, exist_ok=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-", str(tmp)],
                   input=body.astype(np.float32).tobytes(), check=True)
    # two-pass loudness to -30 LUFS, true peak under -6 dBTP
    m = subprocess.run(["ffmpeg", "-v", "info", "-i", str(tmp), "-af", "loudnorm=I=-30:TP=-6:LRA=5:print_format=json", "-f", "null", "-"],
                       capture_output=True, text=True).stderr
    import json
    j = json.loads(m[m.rindex("{"):m.rindex("}") + 1])
    af = (f"loudnorm=I=-30:TP=-6:LRA=5:measured_I={j['input_i']}:measured_TP={j['input_tp']}:measured_LRA={j['input_lra']}:"
          f"measured_thresh={j['input_thresh']}:offset={j['target_offset']}:linear=true")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(tmp), "-af", af, "-ar", str(SR), "-c:a", "libvorbis", "-q:a", "4", str(OUT)], check=True)
    tmp.unlink()
    print("written", OUT, OUT.stat().st_size // 1024, "KB")


if __name__ == "__main__":
    main()
