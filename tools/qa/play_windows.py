"""Play a Windows build of Ochrebound with real hardware scan-code keystrokes (windows-computer-use-mcp's play engine,
MIT) and record the window and what Windows actually plays (WASAPI loopback, PyAudioWPatch, MIT). Generalised from
tools/qa/playtest.py for the M1 repair's before/after evidence (any build, any beat sheet, launch switches).

    D:\\ochrebound-tools\\wcu-venv\\Scripts\\python.exe D:\\ochrebound\\tools\\qa\\play_windows.py --exe EXE --out DIR
        --beats FILE [--pick "tap space;wait 1;tap enter;wait 4"] [--args "-ochre-overlay -ochre-character kai"] [--fps 30]

Writes DIR/frames/NNNNN.jpg (every recorded frame), DIR/frames.txt (index -> seconds), DIR/audio.wav + audio_offset.txt,
DIR/log.txt (what was pressed and when). Encode with tools/qa/frames_to_mp4.sh from WSL.
"""
import argparse
import subprocess
import sys
import threading
import time
import wave
from pathlib import Path

from windows_computer_use import playscript, video, winfind


class Loopback:
    def __init__(self, path):
        import pyaudiowpatch as pa
        self.pa, self.path, self.chunks, self.stop = pa.PyAudio(), path, [], threading.Event()
        self.dev = self.pa.get_default_wasapi_loopback()
        self.rate, self.ch = int(self.dev["defaultSampleRate"]), self.dev["maxInputChannels"]
        self.t0 = None

    def _run(self):
        import pyaudiowpatch as pa
        st = self.pa.open(format=pa.paInt16, channels=self.ch, rate=self.rate, input=True, frames_per_buffer=1024,
                          input_device_index=self.dev["index"])
        self.t0 = time.perf_counter()
        while not self.stop.is_set():
            self.chunks.append(st.read(1024, exception_on_overflow=False))
        st.stop_stream(); st.close()

    def start(self):
        self.th = threading.Thread(target=self._run, daemon=True); self.th.start()
        while self.t0 is None:
            time.sleep(0.01)

    def finish(self):
        self.stop.set(); self.th.join(timeout=5)
        with wave.open(str(self.path), "wb") as w:
            w.setnchannels(self.ch); w.setsampwidth(2); w.setframerate(self.rate); w.writeframes(b"".join(self.chunks))
        self.pa.terminate()


def find_window(title="Ochrebound", timeout=40.0):
    t0 = time.time()
    while time.time() - t0 < timeout:
        for w in winfind.list_windows():
            if w.get("title", "").strip() == title:
                return w
        time.sleep(0.5)
    raise SystemExit("game window did not appear")


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--exe", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--beats", required=True)
    ap.add_argument("--pick", default="")
    ap.add_argument("--args", default="")
    ap.add_argument("--fps", type=int, default=30)
    ap.add_argument("--width", type=int, default=1600)
    ap.add_argument("--height", type=int, default=900)
    ap.add_argument("--settle", type=float, default=3.0)
    a = ap.parse_args()
    out = Path(a.out); (out / "frames").mkdir(parents=True, exist_ok=True)
    for p in (out / "frames").glob("*.jpg"):
        p.unlink()
    cmd = [a.exe, "-screen-width", str(a.width), "-screen-height", str(a.height), "-screen-fullscreen", "0"] + a.args.split()
    proc = subprocess.Popen(cmd)
    w = find_window()
    winfind.foreground(w["hwnd"])
    time.sleep(a.settle)
    spec = {"kind": "window", "hwnd": w["hwnd"], "label": w.get("title", "Ochrebound")}
    grab = video.grab_fn_for_spec(spec, foreground=True)
    if a.pick:
        playscript.run(a.pick.replace(";", "\n") + "\n", grab, 5)
    rec = None
    try:
        rec = Loopback(out / "audio.wav"); rec.start()
    except Exception as e:
        print("audio loopback unavailable:", e)
    t_play = time.perf_counter()
    res = playscript.run(Path(a.beats).read_text(), grab, a.fps)
    if rec is not None:
        rec.finish()
        (out / "audio_offset.txt").write_text(f"{t_play - rec.t0:.4f}\n")
    frames = res["frames"]
    lines = []
    for i, (t, img) in enumerate(frames):
        img.convert("RGB").save(out / "frames" / f"{i:05d}.jpg", quality=90)
        lines.append(f"{i:05d} {t - frames[0][0]:.4f}")
    (out / "frames.txt").write_text("\n".join(lines) + "\n")
    (out / "log.txt").write_text("\n".join(res["log"]) + f"\nstopped_by={res['stopped_by']} frames={len(frames)}\ncmd={' '.join(cmd)}\n")
    subprocess.run(["taskkill", "/PID", str(proc.pid)], capture_output=True)
    for _ in range(20):
        if proc.poll() is not None:
            break
        time.sleep(0.5)
    if proc.poll() is None:
        subprocess.run(["taskkill", "/F", "/PID", str(proc.pid)], capture_output=True)
    span = frames[-1][0] - frames[0][0] if len(frames) > 1 else 0
    print(f"played {len(frames)} frames over {span:.1f}s -> {out}")


if __name__ == "__main__":
    sys.exit(main())
