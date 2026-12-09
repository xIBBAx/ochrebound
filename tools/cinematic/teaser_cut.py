"""The opening teaser (owner, 28 Nov): a fast photoreal montage cut on the beats of the approved score
"Beyond the Cloud Citadel", flowing into the existing Door film as the closing act. Owner, 28 Nov ~19:30: "the full music
should end completely, then only a sudden shut and then transitioning to the main gameplay ... stretch some videos": the
score plays whole, to its own last sound (measured: its final hit at 58.046 s, decayed to digital silence at 60.03 s);
the Door bursts open on that final hit, its light holds while the chord dies away, and the film shuts the moment the
music has ended; the game's street music takes over after it.

    ~/.venvs/ochrebound/bin/python -I tools/cinematic/teaser_cut.py            # cut + encode
    ~/.venvs/ochrebound/bin/python -I tools/cinematic/teaser_cut.py --check    # print the edit list only

Inputs (no network):
    cinematic/film2/clips/1080/<shot>.mp4   Flow 1080p upscales (preferred)
    cinematic/film2/clips/720/<shot>.mp4    Flow originals (only if a 1080p copy is missing; reported loudly)
    web_cinematic/opening_cinematic.mp4     the Door film (478 frames @ 24 fps)
    D:/ochrebound-ost/master/Beyond_the_Cloud_Citadel_master_-16.5LUFS_48k.wav   (-16.5 LUFS, -4.7 dBTP, measured)

Timing facts (measured from the master, numpy spectral flux and RMS; no listening): 124.0 BPM grid from 0.2844 s; the
climax downbeat at 54.26 s; the final hit at 58.046 s; the decay below -90 dBFS at 60.030 s. So the Door's burst (its
frame 443) is teaser frame 1393 (58.042 s) and the teaser is 1441 frames (60.042 s). To reach that, the Door film's
opening crane (its frames 0-335, one continuous camera move) is stretched 336 -> 351 frames and the burst's light (its
frames 443-477) 35 -> 48 frames, both by motion-compensated interpolation (ffmpeg minterpolate, mci), checked on sheets.

Output: web_cinematic/opening_cinematic.mp4 (H.264 High, yuv420p, +faststart, < 25 MiB), the previous Door-only film
kept as web_cinematic/door_film.mp4 (the closing act's source).
"""
from __future__ import annotations

import json
import math
import shutil
import subprocess
import sys
from pathlib import Path

ROOT = Path("/mnt/d/ochrebound")
CLIPS = ROOT / "cinematic/film2/clips"
WEB = ROOT / "web_cinematic"
DOOR = WEB / "door_film.mp4"
OUT = WEB / "opening_cinematic.mp4"
SCORE = Path("/mnt/d/ochrebound-ost/master/Beyond_the_Cloud_Citadel_master_-16.5LUFS_48k.wav")
FPS = 24
DOOR_FRAMES = 478
BURST_IN_DOOR = 443                     # first frame of the light bursting from the opened Door
FINAL_HIT_S = 58.046                    # the score's final hit (measured onset)
MUSIC_END_S = 60.030                    # its last sound above -90 dBFS (measured)
CUT_FRAME = round(FINAL_HIT_S * FPS)    # 1393: the burst lands on the final hit
TOTAL = math.ceil(MUSIC_END_S * FPS)    # 1441 frames (60.042 s): the film shuts once the music has ended
CRANE = (0, 336, 351)                   # the Door film's opening crane: its frames [0, 336) stretched to 351 frames
BURST_LEN = TOTAL - CUT_FRAME           # 48: the burst's light, its frames [443, 478) stretched to fill the decay
DOOR_START = CUT_FRAME - (BURST_IN_DOOR + CRANE[2] - CRANE[1])   # 935
MAX_BYTES = 25 * 1024 * 1024
TARGET_BYTES = 24 * 1024 * 1024         # headroom under the 25 MiB per-file limit (Cloudflare static assets)
AUDIO_KBPS = 160
WATERMARK_1080 = (1698, 859, 84, 84)    # Flow's sparkle: measured box x 1704-1774, y 865-935, plus margin

# The beat grid, measured objectively from the master (spectral-flux onsets, comb fit; 28 Nov 2026, no listening):
# 0.48390 s per beat (124.0 BPM) from 0.2844 s, downbeat on beat 0 of each 4; level steps (bars) at 8.03 s, 15.77 s
# (the drop), 23.51 s (the climax) and 33.19 s (the breakdown into the Door).
BEAT_P, BEAT_0 = 0.48390, 0.2844


def beat_frame(k: int) -> int:
    return round((BEAT_0 + BEAT_P * k) * FPS)


# Owner, 28 Nov 2026: every one of the 23 generated clips is in the film, in a strict escalating order, each showing only
# its clean, coherent moment (every clip frame-checked on a sheet of every 4th/6th frame; the ranges avoided are noted),
# 1.0-2.4 s a cut, every cut on a measured beat. (shot, source in-point s, cut on beat k[, lead frames])
# A lead of 1 frame cuts on the frame just before the beat's frame (32 ms early, inside the +/-40 ms window an eye reads as
# "on the beat"); used once, so that t19 (clean for only ~1.2 s, see below) still gets a full 1.0 s.
SHOTS = [
    # I. mystery and dread before dawn (intro, then the lift at 8.03 s)
    ("t01_ink",               0.125, 4),  # the pen draws the city in ochre ink (cut before the sketch turns real; from
                                          # 0.125 s, 29 Nov: the clip's first frames are a still hold before the stroke)
    ("n01_colossus_fog",      0.50,  8),  # a colossus over the sleeping city, fog rolling in (lantern morph after 2.5 s cut)
    ("n02_kiln_arch_shadow",  1.45, 12),  # a clawed shadow creeps over the kiln arch (the 3.67 s fire jump cut)
    ("n03_indigo_vat",        0.55, 15),  # a drip, and the indigo vat rings out in tremors (the boot in the vat cut)
    ("k01_rain_alley",        0.40, 18),  # Kai and Ishia sprint up a rain-lit alley, a wing-shadow overhead
    ("n04_rod_street",        1.20, 21),  # the Giants' listening-rod lowers its bell into the fog street (lens fill cut)
    ("t07_hide_bell",         88 / 24, 24),  # hidden in a doorway as the listening-bell swings past behind them: Kai's finger
                                          # at his lips, Ishia looking up, her scarf lifting in the bell's draught (9 Dec 2026,
                                          # owner: the old t07_alley_v2 clinch was off-model; recreated from the project's
                                          # saved characters, frames 88-122 of the take, faces and hands checked at 1:1)
    # II. scale (the drop at 15.77 s lands on the King and the Queen)
    ("n06_canyon_hand",       1.30, 27),  # a stone hand grips the canyon cliff under the bell tower and cracks it
    ("t06_chimney",           0.80, 29),  # dawn: swifts round a smoking chimney (cut long before it turns to wire)
    ("n05_skyship_dawn",      0.50, 32),  # a sky-ship's hull glides past the sunlit citadel (hull smear cut)
    ("t03_giants",            2.60, 36),  # the King and the Queen lean over the aqueduct and laugh
    ("t02_orom_eye",          3.90, 39, 1),  # Orom-Bael's stone face in the cloud opens its eyes (ship dissolve, specks cut)
    ("t19_orom_shoulder",     2.30, 41),  # his shoulder heaves out of the ridge, the aqueduct breaking on it (2.30-3.29 s;
                                          # the white shard burst from ~3.5 s is cut)
    ("t14_ashkar_canyon",     2.90, 45),  # Ashkar-Dun hauls himself out of the Eastern Scar, laughing
    # III. action (the climax from 23.51 s)
    ("k02_moon_rooftops",     0.20, 48),  # a moonlit run over the tiles (her sprawl at 1.8 s cut)
    ("k03_portcullis",        2.42, 51),  # the portcullis bites the stone in a shower of sparks; they rise and run
    ("t05_rooftops",          4.10, 55),  # the sunlit rooftop chase: Kai runs the ridge and leaps for the balcony (his landing
                                          # sprawl from 6.35 s cut)
    ("k04_hand_slam",         1.60, 59),  # they run; a giant fist bursts the street; Kai pulls Ishia behind the trough
    ("t11_bridge_v2",         3.55, 63),  # the Clarion bridge snaps; he catches her hand and they run on (tumble cut)
    ("t13_sluice",            3.25, 67),  # thrown by the burst sluice, Ishia falls past the torrent; Sera-Veth rises out of
                                          # the water and catches her: cut as she lands in the palm (the splash streaks
                                          # from 5.4 s cut). 4 beats: the catch is the owner's named beat (28 Nov)
    ("t16_korvath",           1.85, 71),  # Korvath hauls the lever; sparks, the gear-crown rises (lightning from 3.925 s cut)
    ("t18_fight_v2",          3.85, 75),  # the foundry fight: Kai's wind-up, the hook-block strikes, the automaton falls
                                          # (the floor roll from ~6.0 s cut)
    # IV. into the Door film (the breakdown from 33.19 s)
    ("t09_arch_v2",           4.80, None),  # Kai's hand on the Palimpsest Arch; it reads itself open, golden (2.375 s)
]


# Hollywood punctuation (owner, 29 Nov 2026: "flashy cinematic Hollywood cuts"): a white flash cut, the language of the
# Door film's own dip to white, on the score's three turns: the drop into the King and the Queen, the climax into the
# portcullis, and the arch's golden opening into the Door. A flash only lightens frames that are already there (no new or
# repeated frames, no movement): the outgoing shot's last frame 85 %, the cut frame white, then 60 / 30 / 10 % on the
# incoming shot. Into the Door the flash ends on its peak: the Door film rises out of black, and a white decay laid over
# black frames would only be grey, so it is a flash to black.
FLASH_INTO = {"t03_giants": {-1: 0.85, 0: 1.0, 1: 0.6, 2: 0.3, 3: 0.1},
              "k03_portcullis": {-1: 0.85, 0: 1.0, 1: 0.6, 2: 0.3, 3: 0.1},
              "door": {-1: 0.85, 0: 1.0}}


def edit() -> list[tuple[str, float, int]]:
    rows, at = [], 0
    for shot, tin, k, *lead in SHOTS:
        end = DOOR_START if k is None else beat_frame(k) - (lead[0] if lead else 0)
        rows.append((shot, tin, end - at)); at = end
    return rows


EDIT = edit()


def run(cmd: list[str]) -> None:
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(f"FAILED: {' '.join(cmd[:6])} ...\n{r.stderr[-3000:]}")


def source(shot: str) -> tuple[Path, bool]:
    hi = CLIPS / "1080" / f"{shot}.mp4"
    if hi.exists():
        return hi, True
    lo = CLIPS / "720" / f"{shot}.mp4"
    if lo.exists():
        return lo, False
    sys.exit(f"missing clip for {shot}: neither {hi} nor {lo}")


def cached(dst: Path, key: str, frames: int) -> bool:
    """A part is reused only when it was made from exactly this source, in-point, length and filter (its .key file) and
    still has its frames; anything else is encoded again."""
    k = dst.with_suffix(".key")
    return dst.exists() and k.exists() and k.read_text() == key and probe_frames(dst) == frames


def probe_frames(p: Path) -> int:
    r = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-count_frames", "-show_entries",
                        "stream=nb_read_frames", "-of", "csv=p=0", str(p)], capture_output=True, text=True)
    return int(r.stdout.strip())


def main() -> None:
    check = "--check" in sys.argv
    assert sum(n for _, _, n in EDIT) == DOOR_START, (sum(n for _, _, n in EDIT), DOOR_START)
    assert len({s for s, _, _ in EDIT}) == len(EDIT) == 23, "all 23 generated clips, each once"
    for shot, tin, n in EDIT:
        assert 1.0 * FPS <= n <= 2.4 * FPS, (shot, n)   # owner: every shot 1.0-2.4 s
        src, _ = source(shot)
        have = probe_frames(src)
        assert round(tin * FPS) + n <= have, f"{shot}: in {tin}s + {n} f runs past its {have} frames"
    if not DOOR.exists():
        # first run: the shipped Door-only film becomes the closing act's source, byte for byte
        if probe_frames(OUT) != DOOR_FRAMES:
            sys.exit(f"{OUT} is not the 478-frame Door film and {DOOR} is missing")
        shutil.copy2(OUT, DOOR)
    if probe_frames(DOOR) != DOOR_FRAMES:
        sys.exit(f"{DOOR} must have {DOOR_FRAMES} frames")

    t = 0
    rows, low = [], []
    for shot, tin, n in EDIT:
        src, hi = source(shot)
        if not hi:
            low.append(shot)
        rows.append((shot, src, hi, tin, n, t))
        print(f"{t / FPS:7.3f}s  f{t:5d}  {shot:<20} in {tin:5.2f}s  {n:3d} f  {'1080' if hi else '720 (UPSCALED LOCALLY)'}")
        t += n
    print(f"{t / FPS:7.3f}s  f{t:5d}  door_film            crane {CRANE[1]}->{CRANE[2]} f, burst at f{CUT_FRAME} = "
          f"{CUT_FRAME / FPS:.3f}s on the final hit, its light {DOOR_FRAMES - BURST_IN_DOOR}->{BURST_LEN} f; the score plays "
          f"whole to {MUSIC_END_S:.3f}s, the film shuts at {TOTAL / FPS:.3f}s")
    print(f"total {TOTAL} frames = {TOTAL / FPS:.3f}s")
    if low:
        print(f"WARNING: no 1080p copy yet for {', '.join(low)}")
    if check:
        return

    work = ROOT / "cinematic/film2/work"
    work.mkdir(parents=True, exist_ok=True)
    parts = []
    for shot, src, hi, tin, n, _ in rows:
        x, y, w, h = WATERMARK_1080
        scale = "" if hi else "scale=1920:1080:flags=lanczos,"
        vf = (f"{scale}delogo=x={x}:y={y}:w={w}:h={h},fps={FPS},"
              f"trim=start_frame=0:end_frame={n},setpts=PTS-STARTPTS,format=yuv420p")
        dst = work / f"{shot}.mkv"
        key = f"{src}|{tin:.3f}|{n}|{vf}"
        if cached(dst, key, n):
            print(f"  {shot}: unchanged, reused")
        else:
            run(["ffmpeg", "-v", "error", "-y", "-ss", f"{tin:.3f}", "-i", str(src), "-an", "-vf", vf,
                 "-c:v", "libx264", "-preset", "slow", "-crf", "12", str(dst)])
            got = probe_frames(dst)
            if got != n:
                sys.exit(f"{shot}: expected {n} frames, got {got}")
            dst.with_suffix(".key").write_text(key)
        parts.append(dst)
    # the Door film: its crane stretched, then as it is up to the burst, then the burst's light stretched to the end
    def stretch(a: int, b: int, n_out: int, dst: Path) -> None:
        key = f"{DOOR}|stretch|{a}|{b}|{n_out}"
        if cached(dst, key, n_out):
            print(f"  {dst.stem}: unchanged, reused"); return
        for extra in range(0, 6):                       # minterpolate can drop a frame or two at the end: aim a hair long
            run(["ffmpeg", "-v", "error", "-y", "-i", str(DOOR), "-an", "-vf",
                 f"trim=start_frame={a}:end_frame={b},setpts=PTS-STARTPTS,setpts=PTS*{n_out + extra}/{b - a},"
                 f"minterpolate=fps={FPS}:mi_mode=mci:mc_mode=aobmc:me_mode=bidir:vsbmc=1,trim=end_frame={n_out},"
                 f"setpts=PTS-STARTPTS,format=yuv420p", "-c:v", "libx264", "-preset", "slow", "-crf", "12", str(dst)])
            if probe_frames(dst) == n_out:
                dst.with_suffix(".key").write_text(key); return
        sys.exit(f"could not stretch the Door film's frames {a}-{b} to exactly {n_out}")
    crane, mid, burst = work / "door_crane.mkv", work / "door_mid.mkv", work / "door_burst.mkv"
    stretch(CRANE[0], CRANE[1], CRANE[2], crane)
    mid_key = f"{DOOR}|mid|{CRANE[1]}|{BURST_IN_DOOR}"
    if cached(mid, mid_key, BURST_IN_DOOR - CRANE[1]):
        print("  door_mid: unchanged, reused")
    else:
        run(["ffmpeg", "-v", "error", "-y", "-i", str(DOOR), "-an", "-vf",
             f"trim=start_frame={CRANE[1]}:end_frame={BURST_IN_DOOR},setpts=PTS-STARTPTS,format=yuv420p",
             "-c:v", "libx264", "-preset", "slow", "-crf", "12", str(mid)])
        if probe_frames(mid) != BURST_IN_DOOR - CRANE[1]:
            sys.exit("the Door film's middle came out the wrong length")
        mid.with_suffix(".key").write_text(mid_key)
    stretch(BURST_IN_DOOR, DOOR_FRAMES, BURST_LEN, burst)
    parts += [crane, mid, burst]
    lst = work / "list.txt"
    lst.write_text("".join(f"file '{p}'\n" for p in parts))
    picture = work / "picture.mkv"
    run(["ffmpeg", "-v", "error", "-y", "-f", "concat", "-safe", "0", "-i", str(lst), "-c", "copy", str(picture)])
    if probe_frames(picture) != TOTAL:
        sys.exit(f"picture has {probe_frames(picture)} frames, expected {TOTAL}")
    # the flash cuts: one blend with white, only on their frames (every other frame passes through untouched)
    at = {s: a for s, _, _, _, _, a in rows}
    at["door"] = DOOR_START
    flash = {at[s] + d: w for s, ramp in FLASH_INTO.items() for d, w in ramp.items()}
    # blend's expression counts its frames from 1 (measured 29 Nov 2026: eq(N,3) lit the third frame, index 2) while the
    # timeline's n counts from 0: the weight names frame f as N = f + 1, and each enable window is 2 frames wider on both
    # sides (the weight is exactly 0 there, so those frames pass through untouched whichever way either counter runs)
    weight = "0"
    for f, w in sorted(flash.items(), reverse=True):
        weight = f"if(eq(N,{f + 1}),{w},{weight})"
    lit = " + ".join(f"between(n,{at[s] + min(r) - 2},{at[s] + max(r) + 2})" for s, r in FLASH_INTO.items())
    fx = work / "picture_fx.mkv"
    run(["ffmpeg", "-v", "error", "-y", "-i", str(picture), "-f", "lavfi", "-i", f"color=c=white:s=1920x1080:r={FPS}:d={TOTAL / FPS + 1:.3f}",
         "-filter_complex", f"[1:v]format=yuv420p[w];[0:v][w]blend=all_expr='A*(1-({weight}))+B*({weight})':shortest=1:enable='{lit}',format=yuv420p[v]",
         "-map", "[v]", "-c:v", "libx264", "-preset", "slow", "-crf", "12", str(fx)])
    if probe_frames(fx) != TOTAL:
        sys.exit(f"the flashed picture has {probe_frames(fx)} frames, expected {TOTAL}")
    picture = fx

    # the score whole, to its own last sound: the film ends just after it (a 5 ms ramp on the digital silence at the end,
    # so even a rounding sample can never click)
    end = TOTAL / FPS
    assert end >= MUSIC_END_S, (end, MUSIC_END_S)
    sound = work / "sound.wav"
    run(["ffmpeg", "-v", "error", "-y", "-i", str(SCORE), "-af",
         f"atrim=0:{end:.6f},afade=t=out:st={end - 0.005:.6f}:d=0.005",
         "-c:a", "pcm_s24le", str(sound)])

    dur = TOTAL / FPS
    v_kbps = int((TARGET_BYTES * 8 / dur - AUDIO_KBPS * 1000) / 1000)
    tmp = work / "teaser.mp4"
    common = ["-c:v", "libx264", "-preset", "slower", "-profile:v", "high", "-level", "4.1", "-pix_fmt", "yuv420p",
              "-b:v", f"{v_kbps}k", "-maxrate", f"{int(v_kbps * 1.6)}k", "-bufsize", f"{v_kbps * 2}k",
              "-g", "48", "-tune", "film"]
    passlog = str(work / "x264pass")
    run(["ffmpeg", "-v", "error", "-y", "-i", str(picture), *common, "-pass", "1", "-passlogfile", passlog,
         "-an", "-f", "mp4", "/dev/null"])
    run(["ffmpeg", "-v", "error", "-y", "-i", str(picture), "-i", str(sound), "-map", "0:v", "-map", "1:a",
         *common, "-pass", "2", "-passlogfile", passlog, "-c:a", "aac", "-b:a", f"{AUDIO_KBPS}k", "-ar", "48000",
         "-movflags", "+faststart", "-shortest", str(tmp)])
    size = tmp.stat().st_size
    if size >= MAX_BYTES:
        sys.exit(f"teaser is {size} bytes, over the 25 MiB limit")
    shutil.copy2(tmp, OUT)
    meta = {"frames": TOTAL, "seconds": round(dur, 3), "door_start_frame": DOOR_START, "burst_frame": CUT_FRAME,
            "music_end_s": MUSIC_END_S, "door_crane_frames": list(CRANE), "burst_light_frames": BURST_LEN,
            "flash_frames": sorted(flash),
            "bytes": size, "video_kbps": v_kbps, "low_res_shots": low,
            "edit": [{"shot": s, "in": tin, "frames": n, "at_frame": at, "src": str(src.relative_to(ROOT))}
                     for s, src, _, tin, n, at in rows]}
    (ROOT / "cinematic/film2/teaser_edit.json").write_text(json.dumps(meta, indent=1))
    print(f"wrote {OUT} ({size / 1048576:.2f} MiB, {dur:.3f}s, video {v_kbps} kbps)")


if __name__ == "__main__":
    main()
