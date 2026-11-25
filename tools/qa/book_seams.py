"""Shipped loop seams and chained cuts of every background actor's book and every giant video (25 Nov 2026).
Measured on what the game draws: each frame placed at its offset on the book's canvas, over mid-grey, luma 0..255,
mean |dY| over the pixels the actor covers in either frame. A seam or cut is CLEAN when it is no bigger than the
loop's own 95th-percentile frame step (it reads as one more frame of the motion).
    python tools/qa/book_seams.py [--json OUT]
"""
import json, subprocess, sys
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
B = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art/HeroFrame/flipbooks"
SA = ROOT / "unity/Ochrebound/Assets/StreamingAssets"


def luma_a(rgba):
    a = rgba[..., 3:4] / 255.0
    y = (rgba[..., :3] @ np.array([0.2126, 0.7152, 0.0722])) / 255.0
    return (y * a[..., 0] + 0.5 * (1 - a[..., 0])) * 255, a[..., 0]


def placed(d, files, canvas, place):
    out = []
    for i, f in enumerate(files):
        im = np.asarray(Image.open(d / f).convert("RGBA"), np.float32)
        c = np.zeros((canvas[1], canvas[0], 4), np.float32)
        x, y = place(i, im)
        h, w = im.shape[:2]
        x0, y0 = max(0, x), max(0, y); x1, y1 = min(canvas[0], x + w), min(canvas[1], y + h)
        c[y0:y1, x0:x1] = im[y0 - y:y1 - y, x0 - x:x1 - x]
        out.append(luma_a(c[::2, ::2]))
    return out


def diff(p, q):
    m = (p[1] > 0.05) | (q[1] > 0.05)
    return float(np.abs(p[0] - q[0])[m].mean()) if m.any() else 0.0


def loop_stats(fr, loop=True):
    steps = [diff(fr[i], fr[i + 1]) for i in range(len(fr) - 1)]
    r = {"frames": len(fr), "step_mean": round(float(np.mean(steps)), 2), "step_p95": round(float(np.percentile(steps, 95)), 2),
         "step_max": round(float(np.max(steps)), 2)}
    if loop:
        r["seam"] = round(diff(fr[-1], fr[0]), 2); r["seam_over_p95"] = round(r["seam"] / max(r["step_p95"], 1e-3), 2)
    return r, steps


rows = []
def add(name, r):
    r = {"name": name, **r}; rows.append(r)
    k = r.get("seam_over_p95", r.get("cut_over_p95"))
    print(f"{'OK  ' if k is None or k <= 1.0 else 'POP '}{name:34s} {json.dumps({x: y for x, y in r.items() if x != 'name'})}", flush=True)

GIANTS_ONLY = "--giants-only" in sys.argv or "--porter-only" in sys.argv
PORTER_ONLY = "--porter-only" in sys.argv
# in-place worker books (offsets per frame)
for n in [] if GIANTS_ONLY else ["baker", "carpenter", "potter", "press", "scribe", "smith"]:
    d = B / n; j = json.loads((d / f"{n}.json").read_text()) if (d / f"{n}.json").exists() else json.loads(next(d.glob("[!i]*.json")).read_text())
    for L in j["loops"]:
        off = L["offsets"] if "offsets" in L else L["offsets_px"]
        fr = placed(d, L["files"], j["size_px"], lambda i, im: (int(off[2 * i]), int(off[2 * i + 1])))
        add(f"{n}/{L['key']}", loop_stats(fr)[0])
# pigeons (idle loops; take-off is one-shot back into idle)
for n in [] if GIANTS_ONLY else ["pigeons_ab", "pigeons_c", "pigeons_d"]:
    d = B / n; j = json.loads((d / f"{n}.json").read_text())
    loops = {L["key"]: L for L in j["loops"]}
    frs = {}
    for k, L in loops.items():
        off = L["offsets"]
        frs[k] = placed(d, L["files"], j["size_px"], lambda i, im: (int(off[2 * i]), int(off[2 * i + 1])))
    r, st = loop_stats(frs["idle"]); add(f"{n}/idle", r)
    if "takeoff" in frs:
        r2, st2 = loop_stats(frs["takeoff"], loop=False)
        c = diff(frs["idle"][-1], frs["takeoff"][0])
        add(f"{n}/idle->takeoff", {**r2, "cut": round(c, 2), "cut_over_p95": round(c / max(r["step_p95"], 1e-3), 2)})
# the porter's job: walk / empty loops, the four cuts, the rest hand-over, each frame drawn where PorterRoutine draws it
# (x metres along the street, the empty walk mirrored about the shared pivot; crops' y is from the frame's bottom)
def porter():
    d = B / "porter_job"; j = json.loads((d / "porter_job.json").read_text()); P = j["plan"]
    W0, H0 = j["size_px"]; px0 = j["pivot_px"][0]
    mpp = j["scale"] / json.loads((B.parent / "hero_frame.json").read_text())["ppm"]      # metres per clip px
    M = int(8.5 / mpp) + W0                                                                 # canvas wide enough for the trip
    imgs = {k: [np.asarray(Image.open(d / k / f).convert("RGBA"), np.float32) for f in c["files"]] for k, c in j["clips"].items()}

    def at(k, i, x_m=0.0, mirror=False):
        c = j["clips"][k]["crops"]; im = imgs[k][i]; cx, cy, w, h = (int(v) for v in c[4 * i:4 * i + 4])
        if mirror: im = im[:, ::-1]; cx = int(round(2 * px0 - (cx + w)))
        x = cx + int(round(x_m / mpp)) + 600; y = H0 - cy - h
        cv = np.zeros((H0, M, 4), np.float32); x0, x1 = max(0, x), min(M, x + w)
        cv[max(0, y):y + h, x0:x1] = im[max(0, -y):, x0 - x:x1 - x]
        return luma_a(cv[::2, ::2])

    st = {}
    for k in ("walk", "empty", "rest"):
        fr = [at(k, i) for i in range(len(imgs[k]))]
        r, s_ = loop_stats(fr, loop=j["clips"][k].get("loop", k != "rest") or k == "rest"); st[k] = r; add(f"porter/{k}", r)
    for k in ("drop", "lift"):
        fr = [at(k, i) for i in range(len(imgs[k]))]
        r, s_ = loop_stats(fr, loop=False); st[k] = r; add(f"porter/{k}", r)
    nW, nE = len(imgs["walk"]), len(imgs["empty"])
    lastW = (P["walk_in"] + P["walk_frames"] - 1) % nW; lastE = (P["empty_in"] + P["empty_frames"] - 1) % nE
    cuts = {
        "walk_to_drop": (at("walk", lastW, P["walk_to"]), at("drop", P["drop_in"], P["drop_at"]), "walk"),
        "drop_to_empty": (at("drop", P["drop_out"], P["drop_at"]), at("empty", P["empty_in"] % nE, P["empty_from"], True), "empty"),
        "empty_to_lift": (at("empty", lastE, P["empty_to"], True), at("lift", P["lift_in"], P["lift_at"]), "empty"),
        "lift_to_walk": (at("lift", P["lift_out"], P["lift_at"]), at("walk", P["walk_in"] % nW, P["walk_from"]), "walk"),
        "drop@3.5s_to_rest": (at("drop", P["rest_at"], P["drop_at"]), at("rest", 0, P["drop_at"]), "drop"),
        "rest_to_drop@3.5s": (at("rest", len(imgs["rest"]) - 1, P["drop_at"]), at("drop", P["rest_at"] + 1, P["drop_at"]), "drop")}
    for k, (a_, b_, ref) in cuts.items():
        c = diff(a_, b_); p95 = st[ref]["step_p95"]
        add(f"porter/cut {k}", {"cut": round(c, 2), "cut_over_p95": round(c / p95, 2), "ref": f"{ref} p95 {p95}"})


if not GIANTS_ONLY or PORTER_ONLY:
    porter()

# giants: packed video (colour over coverage), whole clip then back to the rest drawing
def vframes(p, w, h2):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", str(p), "-vf", "scale=in_range=tv:out_range=pc,format=rgb24", "-f", "rawvideo", "-"],
                         capture_output=True, check=True).stdout
    v = np.frombuffer(raw, np.uint8).reshape(-1, h2, w, 3).astype(np.float32)
    h = h2 // 2
    col, cov = v[:, :h], v[:, h:, :, 1:2]
    rgba = np.concatenate([col, cov], -1)
    return [luma_a(f[::2, ::2]) for f in rgba]

for g in [] if PORTER_ONLY else ["G1", "G2", "T"]:
    vj = json.loads((B / f"giant_{g}" / f"giant_{g}_video.json").read_text())
    for L in vj["loops"]:
        w, h2 = map(int, subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries", "stream=width,height",
                                         "-of", "csv=p=0", str(SA / L["file"])], capture_output=True, text=True).stdout.strip().split(","))
        fr = vframes(SA / L["file"], w, h2)
        r, s = loop_stats(fr)
        add(f"{g}/{L['key']}", r)
if "--json" in sys.argv:
    Path(sys.argv[sys.argv.index("--json") + 1]).write_text(json.dumps(rows, indent=1))
bad = [r["name"] for r in rows if r.get("seam_over_p95", r.get("cut_over_p95", 0)) > 1.0]
print(f"{len(rows) - len(bad)}/{len(rows)} clean; pops: {bad}")
