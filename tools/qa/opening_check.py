"""Painted-edge gate for the opening camera path (no captures: the path the PlayMode test recorded, and the tiles).

    tools/unity.sh test play                      # writes unity/Ochrebound/Logs/opening_path.json
    ~/.venvs/ochrebound/bin/python -I tools/qa/opening_check.py

"The Unchecked Page" starts 9 m above the street, far higher than play ever looks. A painted layer whose render region
cut through a cliff or a tower would show that cut as a hard straight edge. For every recorded frame and every
parallax layer (placement read from the built scene: world = Factor*camera + Offset + Scale*local), every tile whose
top rows are painted and that has no tile above it is a cut edge; the gate fails if any such edge enters the view at
any common aspect (4:3, 16:9, 21:9). It also fails if any rendered world tile was never painted (a hole in a layer).
"""
import json
import re
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
U = ROOT / "unity/Ochrebound"
ART = U / "Assets/Ochrebound/Art/World"


def layers_from_scene():
    scene = (U / "Assets/Ochrebound/Scenes/SunlitMargin.unity").read_text()
    guid = re.search(r"guid: (\w+)", (U / "Assets/Ochrebound/Runtime/Game/World/ParallaxLayer.cs.meta").read_text()).group(1)
    names = {m.group(1): m.group(2) for m in re.finditer(r"--- !u!1 &(\d+)\nGameObject:.*?m_Name: ([^\n]*)", scene, re.S)}
    out = {}
    for blk in scene.split("--- !u!")[1:]:
        if guid not in blk or "MonoBehaviour" not in blk[:40]:
            continue
        go = re.search(r"m_GameObject: \{fileID: (\d+)\}", blk).group(1)
        f = lambda k: float(re.search(rf"\n  {k}: ([-\d.e]+)", blk).group(1))
        off = re.search(r"\n  Offset: \{x: ([-\d.e]+), y: ([-\d.e]+)\}", blk)
        vf = f("VerticalFactor")
        out[names.get(go, go)] = {"factor": f("Factor"), "vfactor": f("Factor") if vf < 0 else vf, "scale": f("Scale"),
                                  "offset": (float(off.group(1)), float(off.group(2)))}
    return out


def main():
    path = json.loads((U / "Logs/opening_path.json").read_text())
    art = json.loads((ART / "world_art.json").read_text())
    placed = layers_from_scene()
    cuts, findings = [], []
    for name, L in art["layers"].items():
        P = placed.get(f"Layer {name}")
        if P is None:
            continue
        tiles = L["tiles"]
        have = {(round(t["x"], 3), round(t["y"], 3)) for t in tiles}
        for t in tiles:
            size = t["size_m"]
            if (round(t["x"], 3), round(t["y"] + size, 3)) in have:
                continue                                    # continues into the tile above: no edge
            a = np.asarray(Image.open(ART / t["file"]).convert("RGBA"))[..., 3]
            top = a[:3].max(axis=0) > 128                    # painted pixels on the top rows
            if top.mean() < 0.01:
                continue
            xs = np.nonzero(top)[0]
            cuts.append({"layer": name, "tile": t["file"], "P": P, "x0": t["x"] + size * xs.min() / a.shape[1],
                         "x1": t["x"] + size * (xs.max() + 1) / a.shape[1], "ytop": t["y"] + size, "painted": round(float(top.mean()), 3)})
    worst = {}
    for t, cx, cy, ortho in path["frames"]:
        for aspect in (4 / 3, 16 / 9, 21 / 9):
            hw = ortho * aspect
            for c in cuts:
                P = c["P"]
                lx, ly = cx * P["factor"] + P["offset"][0], cy * P["vfactor"] + P["offset"][1]
                y = ly + P["scale"] * c["ytop"]
                x0, x1 = lx + P["scale"] * c["x0"], lx + P["scale"] * c["x1"]
                if cy - ortho < y < cy + ortho and x1 > cx - hw and x0 < cx + hw:
                    key = (c["layer"], c["tile"])
                    worst.setdefault(key, {"from_t": t, "aspects": set(), "painted": c["painted"]})["aspects"].add(round(aspect, 2))
    for (layer, tile), w in sorted(worst.items()):
        findings.append({"check": "cut_edge_in_view", "layer": layer, "tile": tile, "first_seen_t": w["from_t"],
                         "aspects": sorted(w["aspects"]), "top_row_painted": w["painted"]})
    # every rendered world tile was painted (a dead paint worker once left 18 mid tiles as holes for days)
    build = ROOT / "art/build/world"
    for name in art["layers"]:
        tj = build / "passes" / name / "tiles.json"
        if not tj.exists():
            continue
        grid = json.loads(tj.read_text())["tiles"]
        unpainted = [t["i"] for t in grid if (build / "passes" / name / f"{t['i']:03d}.exr").exists()
                     and not (build / "frames" / name / f"{t['i']:03d}.png").exists()]
        if unpainted:
            findings.append({"check": "tile_rendered_not_painted", "layer": name, "tiles": unpainted})
    out = ROOT / "captures/qa/opening_report.json"
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps({"frames": len(path["frames"]), "cut_tiles": len(cuts), "findings": findings}, indent=1))
    print(f"{len(path['frames'])} frames, {len(cuts)} tiles with a painted top edge and nothing above")
    for f in findings:
        print("FAIL", f)
    print("PASS: no cut painted edge enters the view" if not findings else f"{len(findings)} cut edges visible")
    raise SystemExit(1 if findings else 0)


if __name__ == "__main__":
    main()
