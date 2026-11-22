"""Sound for the opening, from real recordings only (CC0, audio/MANIFEST.json + audio/incoming/manifests), placed on
the edit's own timeline (cinematic/edit/out/prologue_picture.timeline.json). No dialogue, no voices. Code selects,
trims, places, fades, levels and (for the piano motif only) resamples a real note to the next pitch; it generates
nothing. earshot ranks every candidate and gates it on realness.

    /mnt/d/earshot/.local/bin/earshot-python -I tools/cinematic/mix_opening.py [--archive]

Writes cinematic/edit/out/{prologue,branch_ishia,branch_kai}.mp4 (picture + mixed AAC) and *.mix.json (the cue
sheet with every source's provenance). Loudness: -20 LUFS integrated, true peak <= -2 dBTP (ffmpeg loudnorm, 2 pass).
"""
import json
import subprocess
import sys
from pathlib import Path

import numpy as np
import soundfile as sf
from earshot import api

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "cinematic/edit/out"
AUD = ROOT / "unity/Ochrebound/Assets/Ochrebound/Audio"
INC = ROOT / "audio/incoming"
SR = 48000
SHEET = []


def load(path):
    x, sr = sf.read(str(path), always_2d=True)
    x = x.mean(axis=1)
    if sr != SR:
        t = np.arange(int(len(x) * SR / sr)) / SR
        x = np.interp(t, np.arange(len(x)) / sr, x)
    return x.astype(np.float32)


def provenance(path):
    name = Path(path).name
    for m in list((INC / "manifests").glob("*.json")):
        for e in json.loads(m.read_text()):
            if Path(e["file"]).name == name or name.startswith(Path(e["file"]).stem[:40]):
                return {k: e.get(k) for k in ("id", "user", "title", "page", "licence_seen")}
    for e in json.loads((ROOT / "audio/MANIFEST.json").read_text()):
        if Path(e["file"]).name == name:
            return {k: e.get(k) for k in ("id", "user", "title", "page", "licence_seen")}
    return {}


def best(folder, query, need_real=True):
    files = sorted(str(p) for p in Path(folder).glob("*.ogg"))
    ranked = api.rank(files, query)["results"]
    for r in ranked:
        if r.get("near_silent"):
            continue
        if need_real and api.realness(r["path"])["verdict"] != "real or pro-produced":
            continue
        return r["path"], r["z"]
    return ranked[0]["path"], ranked[0]["z"]


def segment(path, query, seconds):
    s = [x for x in api.find(path, query, top=4)["segments"] if not x.get("cut")]
    x = load(path)
    a = int((s[0]["start"] if s else 0.0) * SR)
    return x[a:a + int(seconds * SR)]


def fade(y, fi, fo):
    y = y.copy(); n = len(y)
    a, b = min(n, int(fi * SR)), min(n, int(fo * SR))
    if a: y[:a] *= np.linspace(0, 1, a) ** 2
    if b: y[-b:] *= np.linspace(1, 0, b) ** 2
    return y


class Mix:
    def __init__(self, seconds):
        self.buf = np.zeros((int(seconds * SR) + SR, 2), np.float32)

    def put(self, y, t, gain, pan=0.0, label="", src=""):
        a = int(t * SR); y = y[: max(0, len(self.buf) - a)] * gain
        l, r = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
        self.buf[a:a + len(y), 0] += y * l * 1.414; self.buf[a:a + len(y), 1] += y * r * 1.414
        SHEET.append({"t": round(t, 3), "dur": round(len(y) / SR, 3), "gain": gain, "label": label, "source": str(src), **provenance(src)})

    def bed(self, src, t0, t1, gain, fi=1.0, fo=1.0, pan=0.0, label=""):
        x = load(src); n = int((t1 - t0) * SR)
        y = np.tile(x, n // len(x) + 2)[int(0.37 * len(x)) % len(x):][:n]
        self.put(fade(y, fi, fo), t0, gain, pan, label or "bed", src)


def pick(cat):
    fs = sorted((AUD / cat).glob("*.ogg"))
    return fs[0] if fs else None


def master(mix, picture, out, seconds):
    wav = OUT / (out.stem + "_mix.wav")
    y = mix.buf[: int(seconds * SR)]
    y = np.tanh(y * 0.9) / 0.9                                            # gentle safety, never a squash
    sf.write(str(wav), y, SR, subtype="PCM_24")
    meas = subprocess.run(["ffmpeg", "-hide_banner", "-i", str(wav), "-af", "loudnorm=I=-20:TP=-2:LRA=11:print_format=json",
                           "-f", "null", "-"], capture_output=True, text=True).stderr
    j = json.loads(meas[meas.rfind("{"): meas.rfind("}") + 1])
    ln = (f"loudnorm=I=-20:TP=-2:LRA=11:measured_I={j['input_i']}:measured_TP={j['input_tp']}:measured_LRA={j['input_lra']}"
          f":measured_thresh={j['input_thresh']}:offset={j['target_offset']}:linear=true")
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(picture), "-i", str(wav), "-map", "0:v", "-map", "1:a",
                    "-c:v", "copy", "-af", ln + ",aresample=48000", "-c:a", "aac", "-b:a", "160k", "-shortest",
                    "-movflags", "+faststart", str(out)], check=True)
    wav.unlink()


def duration(path):
    return float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0",
                                 str(path)], capture_output=True, text=True).stdout)


def main():
    archive_only = "--archive" in sys.argv
    meadow, wind = pick("meadow"), pick("wind")
    lamp, paper_air, paper, paper_lay = pick("lamp_hiss"), pick("paper_air"), pick("paper"), pick("paper_lay")
    press, steps = sorted((AUD / "press").glob("*.ogg")), sorted((AUD / "stone_step").glob("*.ogg"))
    crickets, zc = best(INC / "night_crickets", "crickets chirping on a quiet summer night")
    heart, zh = best(INC / "heartbeat", "a slow calm heartbeat")
    cello, zv = best(INC / "cello_note", "a single long sustained cello note")
    piano, zp = best(INC / "piano_felt", "a single soft felt piano note")
    print("chosen:", Path(crickets).name, zc, Path(heart).name, zh, Path(cello).name, zv, Path(piano).name, zp)
    hb = fade(segment(heart, "a heartbeat", 6.0), 0.3, 0.6)
    cel = fade(segment(cello, "a sustained cello note", 5.0), 0.8, 1.5)
    note = segment(piano, "a single piano note", 2.6); note = fade(note, 0.005, 1.2)
    def shift(y, semis):                                                  # resample a real note to the next pitch
        r = 2 ** (semis / 12); idx = np.arange(0, len(y) - 1, r)
        return np.interp(idx, np.arange(len(y)), y).astype(np.float32)
    motif = [note, shift(note, 2), shift(note, 4), shift(note, 7)]       # a gentle rising figure: 1, 2, 3, 5
    cr = fade(load(crickets)[: int(30 * SR)], 0.8, 0.8)

    if archive_only:
        return archive(meadow, wind, lamp, paper, paper_air, steps, motif, cel, piano, cello)
    tl = {r["part"]: r for r in json.loads((OUT / "prologue_picture.timeline.json").read_text())}
    T = lambda part, dt=0.0: tl[part]["start"] + dt
    dur = duration(OUT / "prologue_picture.mp4")
    m = Mix(dur)
    # outdoors, the morning: meadow and breeze under every day scene; quieter in the market and the close shots
    for a, b, g in ((0, T("p02a"), 0.55), (T("p02a"), T("p03", 3.4), 0.30), (T("p03", 6.8), T("p07", 2.4), 0.45),
                    (T("p07", 8.0), T("p04a"), 0.45), (T("p04b"), T("E"), 0.40), (T("p05b"), dur, 0.35)):
        m.bed(meadow, a, b, g, 1.2, 1.2, label="meadow")
    m.bed(wind, 0, dur, 0.22, 2.0, 2.5, label="breeze")
    # Film 01: the page leaves the sill; the Copyhouse's tone is the cello, low, under Kai's look
    m.put(load(paper_lay), T("p01", 2.3), 0.35, -0.2, "page over the sill", paper_lay)
    m.put(load(paper_air), T("p01", 4.4), 0.40, 0.3, "page lifts", paper_air)
    m.put(cel, T("p01", 6.0), 0.22, 0.0, "the Copyhouse tone", cello)
    m.put(load(paper_air), T("pA", 1.2), 0.30, 0.5, "page passes Kai", paper_air)
    # Film 02: footsteps in, palm on paper; Insert B: two fingertip taps; the stamp
    for k in range(5):
        m.put(load(steps[k % len(steps)]), T("p02a", 1.6 + k * 0.22), 0.22, -0.4 + k * 0.1, "Ishia runs in", steps[k % len(steps)])
    m.put(load(paper_lay), T("p02a", 2.7), 0.45, 0.0, "palm on the page", paper_lay)
    m.put(load(paper_lay), T("B", 1.0), 0.22, -0.3, "fingertip on the print", paper_lay)
    m.put(load(paper_lay), T("B", 3.1), 0.22, 0.3, "fingertip on the empty corner", paper_lay)
    m.put(load(press[0]), T("p02b", 1.38), 0.70, 0.0, "the stamp", press[0])
    # Film 06: the page rolled into the tube
    m.put(load(paper), T("p06b", 0.2), 0.35, 0.2, "paper rolled", paper)
    m.put(cel, T("p06b", 1.8), 0.16, 0.0, "the Copyhouse tone", cello)
    # Film 03: fingertip, then the lamplit memory: three notes, and the fourth never comes
    m.put(load(paper_lay), T("p03", 0.9), 0.20, 0.0, "fingertip traces", paper_lay)
    m.bed(lamp, T("p03", 3.4), T("p03", 6.9), 0.30, 0.4, 0.6, label="lamp")
    for k in range(3):
        m.put(motif[k], T("p03", 3.9 + k * 0.85), 0.24, -0.1 + 0.1 * k, f"the print motif {k + 1}/4", piano)
    m.put(cel, T("p03", 7.3), 0.15, 0.0, "the Copyhouse tone, faint", cello)
    # Film 07: the carried memory: crickets and the heartbeat through wool (the clue)
    m.put(cr[: int(6.0 * SR)], T("p07", 2.3), 0.30, 0.0, "night", crickets)
    m.put(hb, T("p07", 2.5), 0.20, 0.0, "THE HEARTBEAT", heart)
    # Film 04: night; the doors close softly; a held silence; the present
    m.put(fade(cr[int(8 * SR):int(16.3 * SR)], 0.8, 1.6), T("p04a"), 0.32, 0.0, "night", crickets)
    m.put(load(press[-1]) * 0.6, T("p04c", 2.1), 0.40, 0.0, "the doors meet, softly", press[-1])
    m.put(cel, T("p04b", 0.1), 0.18, 0.0, "a held cello note", cello)
    # Film 08: the same heartbeat in the hug; it stops under the spill of paper
    m.put(hb[: int(3.3 * SR)], T("p08", 0.6), 0.18, 0.0, "THE HEARTBEAT, again", heart)
    m.put(load(paper), T("p08", 3.9), 0.55, 0.0, "the pages spill", paper)
    m.put(cel, T("p08", 6.2), 0.16, 0.0, "one low note", cello)
    # D: up the steps; the door's warm hum comes in
    for k in range(6):
        m.put(load(steps[(k + 1) % len(steps)]), T("D", 0.2 + k * 0.38), 0.25, 0.1, "steps up", steps[(k + 1) % len(steps)])
    m.bed(lamp, T("D", 1.5), T("p05b", 2.5), 0.22, 1.2, 1.0, label="the door's warm hum")
    # E: the memory of two small thumbs pressing
    m.put(load(paper_lay), T("E", 0.95), 0.35, -0.2, "the larger print", paper_lay)
    m.put(load(paper_lay), T("E", 2.35), 0.30, 0.2, "the smaller print", paper_lay)
    # Film 05: the motif completes, all four notes, under a held cello; the last note rings into the choice
    for k in range(4):
        m.put(motif[k], T("p05b", 0.4 + k * 0.6), 0.28, -0.15 + 0.1 * k, f"the print motif {k + 1}/4 (complete)", piano)
    m.put(cel, T("p05b", 0.1), 0.20, 0.0, "cello under the motif", cello)
    master(m, OUT / "prologue_picture.mp4", OUT / "prologue.mp4", dur)
    (OUT / "prologue.mix.json").write_text(json.dumps(SHEET, indent=1)); SHEET.clear()

    # the branches: Ishia (the warm door) and Kai (the empty corner)
    for name, d, cues in (("branch_ishia", 6.4, "ishia"), ("branch_kai", 15.04, "kai")):
        b = Mix(d)
        b.bed(meadow, 0, d, 0.35, 0.8, 1.2, label="meadow"); b.bed(wind, 0, d, 0.22, 0.8, 1.2, label="breeze")
        if cues == "ishia":
            b.bed(lamp, 0.0, d, 0.30, 0.6, 1.0, label="the door's warm hum")
            b.put(motif[3], 4.6, 0.26, 0.0, "the motif's last note", piano)
        else:
            b.put(load(paper), 3.0, 0.45, 0.2, "the copy unrolled", paper)
            b.put(cel, 9.5, 0.22, 0.0, "the Copyhouse tone", cello)
        master(b, OUT / f"{name}.mp4", OUT / f"{name}_mixed.mp4", d)
        (OUT / f"{name}.mix.json").write_text(json.dumps(SHEET, indent=1)); SHEET.clear()
        (OUT / f"{name}_mixed.mp4").replace(OUT / f"{name}.mp4")
    print("mixed: prologue.mp4, branch_ishia.mp4, branch_kai.mp4")


def archive(meadow, wind, lamp, paper, paper_air, steps, motif, cel, piano, cello):
    """The alternate takes in Recollections: the same quiet world under them (they came silent). Cues are placed on
    what each picture shows (contact sheets at one frame a second): 09, the walk up, the palm on the door, the town;
    10, the tube drawn, the copy unrolled and held, lowered, the look away."""
    sa = ROOT / "unity/Ochrebound/Assets/StreamingAssets/Cinematics"
    for name in ("archive_09_alternate", "archive_10_alternate"):
        pic = sa / f"{name}.mp4"; d = duration(pic)
        b = Mix(d)
        b.bed(meadow, 0, d, 0.35, 0.8, 1.4, label="meadow"); b.bed(wind, 0, d, 0.22, 0.8, 1.4, label="breeze")
        if name.startswith("archive_09"):
            for k in range(5):
                b.put(fade(load(steps[k % len(steps)]), 0.01, 0.05), 0.75 + k * 0.30, 0.14, -0.2 + k * 0.08, "steps to the door", steps[k % len(steps)])
            b.bed(lamp, 2.0, 11.2, 0.28, 1.0, 1.4, label="the door's warm hum")
            b.put(motif[3], 5.4, 0.24, 0.0, "the motif's last note", piano)
            b.put(cel, 11.0, 0.16, 0.0, "the Copyhouse tone, far", cello)
        else:
            b.put(load(paper), 1.2, 0.40, 0.2, "the tube drawn", paper)
            b.put(load(paper), 2.6, 0.42, 0.1, "the copy unrolled", paper)
            b.put(load(paper_air), 7.1, 0.34, 0.3, "the page lowered", paper_air)
            b.put(cel, 7.6, 0.20, 0.0, "the Copyhouse tone", cello)
        tmp = OUT / f"{name}.mp4"
        master(b, pic, tmp, d)
        (OUT / f"{name}.mix.json").write_text(json.dumps(SHEET, indent=1)); SHEET.clear()
        tmp.replace(pic)
    print("mixed: archive_09_alternate.mp4, archive_10_alternate.mp4 (in StreamingAssets)")


if __name__ == "__main__":
    main()
