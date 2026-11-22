"""Assemble the Ochrebound opening from the generated films (masters in /mnt/d, never modified) and the locally authored
inserts, following cinematic/seedance/INSERTS/EDIT_PLAN.md and the review of 22 Nov.

    ~/.venvs/ochrebound/bin/python tools/cinematic/assemble.py [--only prologue|ishia|kai|archive]

Outputs (1280x720, 24 fps, H.264 yuv420p, +faststart; silent picture masters: sound is mixed separately):
    cinematic/edit/out/prologue_picture.mp4   01, A, 02 (+B), 06, 03, 07, 04 (+C), 08 (+D), 05 (+E)
    cinematic/edit/out/branch_ishia.mp4       09 (before the off-style town)
    cinematic/edit/out/branch_kai.mp4         10_newest (ends on the Copyhouse window)
    cinematic/edit/out/archive_*.mp4          the alternate takes, graded to match
Intermediates go to cinematic/edit/work and are removed at the end (the owner's disk is tight).
"""
import json
import shutil
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
SRC = Path("/mnt/d")
OUT = ROOT / "cinematic/edit/out"
WORK = ROOT / "cinematic/edit/work"
PLATES = ROOT / "cinematic/seedance/plates"
INS = ROOT / "cinematic/seedance/INSERTS"
REFS = ROOT / "cinematic/seedance/refs"
W, H, FPS = 1280, 720, 24
X264 = ["-c:v", "libx264", "-preset", "slow", "-crf", "18", "-pix_fmt", "yuv420p", "-r", str(FPS)]

# Gemini clips (1080p, hotter) are pulled toward the Seedance clips' gentler saturation and contrast
GRADE = {"seedance": "eq=saturation=1.04:contrast=1.0", "gemini": "eq=saturation=0.9:contrast=0.97:brightness=0.005"}


def run(cmd):
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode:
        sys.exit(f"FAILED: {' '.join(cmd[:12])} ...\n{r.stderr[-800:]}")


def stamp_overlay():
    """The town's real stamp over the generated mark in Film 02 (its letters came out as gibberish): the paper inside the
    red frame is repainted, and UNCHECKED · NO PRINT is set in the game's display face and stamp red (WorldBuilder:
    0.72/0.20/0.14), warped onto the paper's perspective. Measured on the 1280x720 frame at 9.2 s."""
    from PIL import ImageFont
    quad = [(388, 609), (852, 609), (870, 664), (370, 664)]                # outer edge of the generated red frame, covered
    ow, oh = 940, 112
    # the paper's own tone, sampled around the mark: it darkens toward the camera (227 above, 212 level, 190 below)
    gy = np.linspace(222, 200, oh, dtype=np.float32)[:, None, None]
    base = np.concatenate([np.broadcast_to(gy, (oh, ow, 3)), np.full((oh, ow, 1), 255, np.float32)], -1)
    flat = Image.fromarray(base.astype(np.uint8), "RGBA")
    d = ImageDraw.Draw(flat)
    red = (176, 46, 34, 238)
    d.rounded_rectangle((6, 6, ow - 6, oh - 6), radius=10, outline=red, width=7)
    d.rounded_rectangle((20, 20, ow - 20, oh - 20), radius=6, outline=red, width=3)
    font = ImageFont.truetype(str(ROOT / "unity/Ochrebound/Assets/Ochrebound/Fonts/IBMPlexSans-SemiBold.ttf"), 56)
    text = "UNCHECKED · NO PRINT"
    tw = d.textlength(text, font=font)
    d.text(((ow - tw) / 2, 22), text, font=font, fill=red, stroke_width=1, stroke_fill=red)
    # ink texture: a rubber stamp leaves broken edges and uneven ink
    a = np.asarray(flat).astype(np.float32)
    rng = np.random.default_rng(3)
    noise = np.asarray(Image.fromarray((rng.uniform(0, 255, (oh // 2, ow // 2))).astype(np.uint8)).resize((ow, oh), Image.BILINEAR)).astype(np.float32) / 255
    inked = (a[..., 0] - a[..., 1]) > 60
    a[inked, :3] = a[inked, :3] * (0.85 + 0.25 * noise[inked, None]) + (1 - (0.85 + 0.25 * noise[inked, None])) * np.array([212, 212, 210])
    flat = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    # perspective-map the flat card onto the quad
    def coeffs(src, dst):
        A, B = [], []
        for (x, y), (u, v) in zip(dst, src):
            A += [[x, y, 1, 0, 0, 0, -u * x, -u * y], [0, 0, 0, x, y, 1, -v * x, -v * y]]; B += [u, v]
        return np.linalg.solve(np.array(A, float), np.array(B, float)).tolist()
    c = coeffs([(0, 0), (ow, 0), (ow, oh), (0, oh)], quad)
    warped = flat.transform((W, H), Image.PERSPECTIVE, c, Image.BICUBIC)
    m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).polygon(quad, fill=255)
    warped.putalpha(ImageChops_multiply(warped.getchannel("A"), m.filter(ImageFilter.GaussianBlur(0.8))))
    p = WORK / "stamp_overlay.png"; warped.save(p)
    return p


def ImageChops_multiply(a, b):
    from PIL import ImageChops
    return ImageChops.multiply(a, b)


def seg(name, src, t0, t1, kind, out, speed=1.0, crop=None, lift=None, overlay=None):
    """One segment of a master: trimmed, optionally slowed and reframed, scaled to 720p, graded."""
    vf = [f"trim=start={t0}:end={t1}", "setpts=PTS-STARTPTS"]
    if speed != 1.0:
        vf.append(f"setpts={1 / speed:.4f}*PTS")
    if crop:   # (zoom, cx, cy): a gentle reframe toward a point, in source fractions
        z, cx, cy = crop
        vf.append(f"crop=iw/{z}:ih/{z}:(iw-iw/{z})*{cx}:(ih-ih/{z})*{cy}")
    vf += [f"scale={W}:{H}:flags=lanczos", "setsar=1", GRADE[kind]]
    if lift:
        vf.append(lift)
    vf.append(f"fps={FPS}")
    if overlay:
        png, t_on = overlay
        fc = f"[0:v]{','.join(vf)}[b];[1:v]format=rgba,fade=in:st={t_on}:d=0.08:alpha=1[o];[b][o]overlay=0:0:enable='gte(t,{t_on})'"
        run(["ffmpeg", "-y", "-v", "error", "-i", str(SRC / src), "-loop", "1", "-t", str(t1 - t0), "-i", str(png),
             "-filter_complex", fc, "-an", *X264, str(out)])
        return out
    run(["ffmpeg", "-y", "-v", "error", "-i", str(SRC / src), "-an", "-vf", ",".join(vf), *X264, str(out)])
    return out


def frames_to_mp4(frames, out):
    d = WORK / (out.stem + "_frames"); d.mkdir(parents=True, exist_ok=True)
    for i, im in enumerate(frames):
        im.convert("RGB").save(d / f"{i:05d}.png")
    run(["ffmpeg", "-y", "-v", "error", "-framerate", str(FPS), "-i", str(d / "%05d.png"), *X264, str(out)])
    shutil.rmtree(d)
    return out


def ease(u):
    u = max(0.0, min(1.0, u)); return u * u * (3 - 2 * u)


def kenburns(img, keys, seconds):
    """Pan/zoom a still: keys = [(t0..1, zoom, cx, cy)], cx/cy = the frame centre in image fractions."""
    src = img.convert("RGB"); iw, ih = src.size
    n = int(seconds * FPS); out = []
    for i in range(n):
        u = i / max(1, n - 1)
        for (ta, za, xa, ya), (tb, zb, xb, yb) in zip(keys, keys[1:]):
            if ta <= u <= tb:
                k = ease((u - ta) / max(1e-6, tb - ta))
                z, cx, cy = za + (zb - za) * k, xa + (xb - xa) * k, ya + (yb - ya) * k
                break
        cw, ch = iw / z, ih / z
        x0 = min(max(0, cx * iw - cw / 2), iw - cw); y0 = min(max(0, cy * ih - ch / 2), ih - ch)
        out.append(src.crop((int(x0), int(y0), int(x0 + cw), int(y0 + ch))).resize((W, H), Image.LANCZOS))
    return out


def insert_b():
    """The missing print, made legible: the checked plan's ochre print, then the copy's same corner, empty."""
    img = Image.open(PLATES / "F03_Start_TwoPages_MarketCounter.png")
    # the print sits at the lower right of the left sheet; the copy's matching corner at the lower right of the right one
    keys = [(0.0, 1.6, 0.36, 0.62), (0.35, 3.0, 0.452, 0.86), (0.55, 3.0, 0.452, 0.86), (0.85, 3.0, 0.93, 0.86), (1.0, 3.0, 0.93, 0.86)]
    return frames_to_mp4(kenburns(img, keys, 4.0), WORK / "B.mp4")


def insert_d():
    """Up the last steps: the Pillar Stair, rising right toward the terrace, warm light gathering at the top."""
    img = Image.open(PLATES / "F08_Start_PillarStair.png").convert("RGB")
    frames = kenburns(img, [(0.0, 1.15, 0.30, 0.70), (1.0, 1.55, 0.72, 0.30)], 2.6)
    out = []
    for i, f in enumerate(frames):
        u = ease(i / max(1, len(frames) - 1))
        a = np.asarray(f).astype(np.float32) / 255
        yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
        d = np.clip(1 - np.sqrt(((xx - W * 0.9) / W) ** 2 + ((yy - H * 0.05) / H) ** 2) / 0.7, 0, 1) ** 2
        warm = np.array([1.0, 0.82, 0.55], np.float32)
        a = 1 - (1 - a) * (1 - warm * d[..., None] * 0.45 * u)
        out.append(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)))
    return frames_to_mp4(out, WORK / "D.mp4")


def insert_e():
    """Small hands, without hands: on the bare door frame in warm late light, the larger print is pressed, then the
    smaller one beside it, the way two children would; then the light settles. (Sound adds the children's breath.)"""
    base = Image.open(INS / "Insert_E_Small_Hands/1_FirstFrame_DoorFrame_BeforeThePrints.png").convert("RGB")
    base = base.resize((W, H), Image.LANCZOS)
    a = np.asarray(base).astype(np.float32) / 255
    a = a * np.array([1.05, 0.95, 0.80], np.float32)                     # memory light: warmer, a little golden
    base = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    tl = Image.open(ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Clues/thumb_large.png").convert("RGBA")
    ts = Image.open(ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/Clues/thumb_small.png").convert("RGBA")
    s = W / 1920
    L = tl.resize((int(430 * s), int(430 * s)), Image.LANCZOS).rotate(-8, expand=True, resample=Image.BICUBIC)
    S = ts.resize((int(300 * s), int(300 * s)), Image.LANCZOS).rotate(6, expand=True, resample=Image.BICUBIC)
    posL, posS = (int(520 * s), int(140 * s)), (int(760 * s), int(560 * s))
    n = int(4.2 * FPS); frames = []
    for i in range(n):
        t = i / FPS
        im = base.copy().convert("RGBA")
        for img, pos, t_press in ((L, posL, 0.9), (S, posS, 2.3)):
            k = ease((t - t_press) / 0.35)
            if k <= 0:
                continue
            press = 1.06 - 0.06 * k                                         # the thumb's give, then the mark settles
            g = img.resize((int(img.width * press), int(img.height * press)), Image.LANCZOS)
            g.putalpha(g.getchannel("A").point(lambda v, kk=k: int(v * kk)))
            for _ in range(2):
                im.alpha_composite(g, (pos[0] - (g.width - img.width) // 2, pos[1] - (g.height - img.height) // 2))
        z = 1.0 + 0.04 * (i / n)
        cw, ch = W / z, H / z
        im = im.crop((int((W - cw) * 0.45), int((H - ch) * 0.4), int((W - cw) * 0.45 + cw), int((H - ch) * 0.4 + ch))).resize((W, H), Image.LANCZOS)
        frames.append(im)
    return frames_to_mp4(frames, WORK / "E.mp4")


def xfade_chain(parts, out, fades):
    """Concatenate segments; fades[i] = dissolve seconds between parts[i] and parts[i+1] (0 = cut)."""
    durs = [float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(p)],
                                 capture_output=True, text=True).stdout) for p in parts]
    inputs = sum((["-i", str(p)] for p in parts), [])
    fc = [f"[{i}:v]fps={FPS},settb=AVTB,setpts=PTS-STARTPTS,format=yuv420p[in{i}]" for i in range(len(parts))]
    starts = [0.0]
    last, acc = "[in0]", durs[0]
    for i in range(1, len(parts)):
        f = fades[i - 1]
        lab = f"[v{i}]"
        if f > 0:
            fc.append(f"{last}[in{i}]xfade=transition=fade:duration={f}:offset={acc - f:.4f},settb=AVTB{lab}")
            starts.append(acc - f)
            acc += durs[i] - f
        else:
            fc.append(f"{last}[in{i}]concat=n=2:v=1:a=0,settb=AVTB{lab}")
            starts.append(acc)
            acc += durs[i]
        last = lab
    run(["ffmpeg", "-y", "-v", "error", *inputs, "-filter_complex", ";".join(fc), "-map", last, *X264,
         "-movflags", "+faststart", str(out)])
    tl = [{"part": Path(p).stem, "start": round(s0, 3), "end": round(s0 + d, 3)} for p, s0, d in zip(parts, starts, durs)]
    (out.with_suffix(".timeline.json")).write_text(json.dumps(tl, indent=1))
    return out, acc


def build_prologue():
    p = []
    p.append(seg("01", "Ochrebound_Cinematic_01.mp4", 0, 10.04, "seedance", WORK / "p01.mp4"))
    p.append(seg("A", "Ochrebound_Insert_A.mp4", 0.5, 9.2, "gemini", WORK / "pA.mp4"))
    p.append(seg("02a", "Ochrebound_Cinematic_02.mp4", 0, 7.0, "seedance", WORK / "p02a.mp4"))
    p.append(insert_b())
    p.append(seg("02b", "Ochrebound_Cinematic_02.mp4", 7.0, 10.04, "seedance", WORK / "p02b.mp4", overlay=(stamp_overlay(), 1.42)))
    p.append(seg("06a", "Ochrebound_Cinematic_06.mp4", 0, 3.3, "seedance", WORK / "p06a.mp4"))
    p.append(seg("06b", "Ochrebound_Cinematic_06.mp4", 6.2, 10.04, "seedance", WORK / "p06b.mp4"))
    p.append(seg("03", "Ochrebound_Cinematic_03.mp4", 0, 10.04, "seedance", WORK / "p03.mp4"))
    p.append(seg("07", "Ochrebound_Cinematic_07.mp4", 0, 10.04, "seedance", WORK / "p07.mp4"))
    p.append(seg("04a", "Ochrebound_Cinematic_04.mp4", 0, 5.4, "seedance", WORK / "p04a.mp4"))
    # C: the doors closing from inside, held and reframed on the doorway so the light can be seen narrowing
    p.append(seg("04C", "Ochrebound_Cinematic_04.mp4", 5.4, 7.3, "seedance", WORK / "p04c.mp4", speed=0.7,
                 crop=(1.25, 0.5, 0.35), lift="curves=master='0/0 0.5/0.56 1/1'"))
    p.append(seg("04b", "Ochrebound_Cinematic_04.mp4", 8.8, 10.04, "seedance", WORK / "p04b.mp4"))
    p.append(seg("08", "Ochrebound_Cinematic_08.mp4", 0, 8.4, "seedance", WORK / "p08.mp4"))
    p.append(insert_d())
    p.append(seg("05a", "Ochrebound_Cinematic_05.mp4", 0, 4.3, "seedance", WORK / "p05a.mp4"))
    p.append(insert_e())
    p.append(seg("05b", "Ochrebound_Cinematic_05.mp4", 7.0, 10.04, "seedance", WORK / "p05b.mp4"))
    # dissolves only where time or memory turns: into and out of the doors memory, and the small-hands memory
    fades = [0, 0, 0, 0, 0, 0.0, 0, 0, 0, 0.25, 0.25, 0, 0.2, 0, 0.5, 0.5]
    return xfade_chain(p, OUT / "prologue_picture.mp4", fades)


def main():
    only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else None
    OUT.mkdir(parents=True, exist_ok=True); WORK.mkdir(parents=True, exist_ok=True)
    made = {}
    if only in (None, "prologue"):
        made["prologue_picture.mp4"] = build_prologue()[1]
    if only in (None, "ishia"):
        seg("09", "Ochrebound_Cinematic_09.mp4", 0, 6.4, "gemini", OUT / "branch_ishia.mp4"); made["branch_ishia.mp4"] = 6.4
    if only in (None, "kai"):
        seg("10n", "Ochrebound_Cinematic_10_newest.mp4", 0, 15.04, "gemini", OUT / "branch_kai.mp4"); made["branch_kai.mp4"] = 15.04
    if only in (None, "archive"):
        seg("09n", "Ochrebound_Cinematic_09_newest.mp4", 0, 15.04, "gemini", OUT / "archive_09_alternate.mp4")
        seg("10", "Ochrebound_Cinematic_10.mp4", 0, 10.03, "gemini", OUT / "archive_10_alternate.mp4")
        made["archive_09_alternate.mp4"] = 15.04; made["archive_10_alternate.mp4"] = 10.03
    shutil.rmtree(WORK, ignore_errors=True)
    print(json.dumps(made, indent=1))


if __name__ == "__main__":
    main()
