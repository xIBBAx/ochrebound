"""Live playtest of the real Windows build with real keystrokes (windows-computer-use-mcp's play engine).

Run with the Windows venv that has sshh12/windows-computer-use-mcp installed (MIT):
    D:\\ochrebound-tools\\wcu-venv\\Scripts\\python.exe D:\\ochrebound\\tools\\qa\\playtest.py --character kai

It launches Ochrebound.exe in a window with telemetry on, goes through the character select screen like a
player (A/D + Enter), then drives a timed script of hardware scan-code inputs while recording the window:
idle, sprint, running jump, rapid left/right turnarounds, run stop, standing jump, crouch and crouch-walk,
plus the low beam (tuck under it) and the far bank. Writes into captures/playtest_<char>/:
  frames/NNNNN.png   every recorded frame      montage.png   the engine's timestamped contact sheet
  telemetry.csv      the game's own per-frame log (same columns as scripted captures: tools/qa/*.py read it)
  log.txt            what the engine pressed and when
The mp4 is encoded afterwards from WSL (ffmpeg is not on the Windows PATH).
"""
import argparse
import subprocess
import sys
import time
from pathlib import Path

from windows_computer_use import playscript, video, winfind

ROOT = Path(__file__).resolve().parents[2]
EXE = ROOT / "unity/Ochrebound/Builds/Windows/Ochrebound.exe"

# one line per beat; "hold a+b s" holds a chord, "down"/"up" press and release
SCRIPT = """
wait 1.6
# sprint right, then a running jump while still holding right
down d
wait 1.4
hold space 0.30
wait 0.9
up d
# rapid back-and-forth turnarounds (skids)
hold a 0.55
hold d 0.55
hold a 0.55
hold d 0.45
# let go: run stop, then a standing full jump and a short hop
wait 1.0
hold space 0.32
wait 1.1
tap space
wait 0.9
# tuck down in place, then crouch-walk left, then stand
hold s 1.2
hold s+a 1.6
wait 1.0
# run right to the low beam course: jump up the ledges, tuck under the beam
down d
wait 2.2
up d
wait 0.6
"""


def find_window(title="Ochrebound", timeout=30.0):
    t0 = time.time()
    while time.time() - t0 < timeout:
        for w in winfind.list_windows():
            if w.get("title", "").strip() == title:
                return w
        time.sleep(0.5)
    raise SystemExit("game window did not appear")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--character", default="ishia", choices=["ishia", "kai"])
    ap.add_argument("--fps", type=int, default=30)
    a = ap.parse_args()
    out = ROOT / "captures" / f"playtest_{a.character}"
    (out / "frames").mkdir(parents=True, exist_ok=True)
    for p in (out / "frames").glob("*.png"):
        p.unlink()
    tele = out / "telemetry.csv"
    if tele.exists():
        tele.unlink()
    proc = subprocess.Popen([str(EXE), "-screen-width", "1600", "-screen-height", "900", "-screen-fullscreen", "0",
                             "-ochre-telemetry", str(tele)])
    w = find_window()
    winfind.foreground(w["hwnd"])
    time.sleep(3.0)                                      # select screen fades in
    spec = {"kind": "window", "hwnd": w["hwnd"], "label": w.get("title", "Ochrebound")}
    grab = video.grab_fn_for_spec(spec, foreground=True)
    # character select like a player: A = Ishia (left), D = Kai (right), Enter confirms
    pick = "tap a\nwait 0.6\n" if a.character == "ishia" else "tap d\nwait 0.6\n"
    playscript.run(pick + "tap enter\nwait 4.0\n", grab, 5)
    res = playscript.run(SCRIPT, grab, a.fps)
    frames = res["frames"]
    for i, (t, img) in enumerate(frames):
        img.convert("RGB").save(out / "frames" / f"{i:05d}.png")
    sheet, warn = video.make_montage(frames, 12)
    if sheet is not None:
        sheet.save(out / "montage.png")
    (out / "log.txt").write_text("\n".join(res["log"]) + f"\nstopped_by={res['stopped_by']} frames={len(frames)} warn={warn}\n")
    # close like a player would (WM_CLOSE) so the game flushes its telemetry
    subprocess.run(["taskkill", "/PID", str(proc.pid)], capture_output=True)
    for _ in range(20):
        if proc.poll() is not None:
            break
        time.sleep(0.5)
    if proc.poll() is None:
        subprocess.run(["taskkill", "/F", "/PID", str(proc.pid)], capture_output=True)
    span = frames[-1][0] - frames[0][0] if len(frames) > 1 else 0
    print(f"playtest {a.character}: {len(frames)} frames over {span:.1f}s -> {out} (warn: {warn})")


if __name__ == "__main__":
    sys.exit(main())
