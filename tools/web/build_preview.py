"""Pack Ochrebound's real assets and numbers for the web preview (tools/web/preview.html).

    ~/.venvs/ochrebound/bin/python -I tools/web/build_preview.py [--out D:/ochrebound-web/site]

Everything comes from the game's own files, so the preview cannot drift from the build:
  layers   each painted depth layer composed from its tiles (plus the play plane's props where the builder places
           them), at 80 px per metre, cut into <= 2048 px pieces (WebP), with the parallax placement read from the built
           scene (world = Factor * camera + Offset + Scale * local)
  sky      the painted sky
  chars    each character's atlas (WebP) and class page (PNG: R = paint class, G = ink coverage), clips with holds
  wardrobe the dye table and DyeApplier.PaintKeep (parsed from the C#), catalog names and prices
  places   art/spec/world/places.json and the HarfBuzz/Amiri plates
  status   the workstream table from docs/MILESTONE_1_EXECUTION_STATUS.md, and the gate summaries in captures/qa
"""
import argparse
import json
import re
import shutil
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
U = ROOT / "unity/Ochrebound/Assets/Ochrebound"
ART = U / "Art/World"
PPM = 80
CHUNK = 2048
Image.MAX_IMAGE_PIXELS = None


def parallax_from_scene():
    scene = (U / "Scenes/SunlitMargin.unity").read_text()
    guid = re.search(r"guid: (\w+)", (U / "Runtime/Game/World/ParallaxLayer.cs.meta").read_text()).group(1)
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
                                  "offset": [float(off.group(1)), float(off.group(2))]}
    return out


def compose_layer(name, tiles, props, out):
    size = tiles[0]["size_m"]
    x0 = min(t["x"] for t in tiles); y0 = min(t["y"] for t in tiles)
    x1 = max(t["x"] + size for t in tiles); y1 = max(t["y"] + size for t in tiles)
    for p in props:
        x0, y0 = min(x0, p["bx"]), min(y0, p["by"]); x1, y1 = max(x1, p["bx"] + p["size_m"]), max(y1, p["by"] + p["size_m"])
    W, H = int(np.ceil((x1 - x0) * PPM)), int(np.ceil((y1 - y0) * PPM))
    canvas = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    tile_px = int(round(size * PPM))

    def paste(path, bx, by, sm):
        im = Image.open(path).convert("RGBA")
        px = int(round(sm * PPM))
        im = im.resize((px, px), Image.LANCZOS)
        canvas.alpha_composite(im, (int(round((bx - x0) * PPM)), int(round((y1 - (by + sm)) * PPM))))

    for p in [p for p in props if p.get("behind")]:
        paste(ART / p["file"], p["bx"], p["by"], p["size_m"])
    for t in tiles:
        paste(ART / t["file"], t["x"], t["y"], size)
    for p in [p for p in props if not p.get("behind")]:
        paste(ART / p["file"], p["bx"], p["by"], p["size_m"])
    pieces = []
    for i, cx in enumerate(range(0, W, CHUNK)):
        piece = canvas.crop((cx, 0, min(W, cx + CHUNK), H))
        if piece.getchannel("A").getextrema()[1] < 8:
            continue
        fn = f"layers/{name}_{i}.webp"
        piece.save(out / fn, "WEBP", quality=86, method=6)
        pieces.append({"file": fn, "x": x0 + cx / PPM, "y": y0, "w": piece.width / PPM, "h": H / PPM})
    return pieces


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default="/mnt/d/ochrebound-web/site")
    a = ap.parse_args()
    out = Path(a.out)
    for d in ("layers", "chars", "places"):
        (out / d).mkdir(parents=True, exist_ok=True)
    art = json.loads((ART / "world_art.json").read_text())
    par = parallax_from_scene()
    # props on the play plane, where WorldBuilder puts them (a prop's sprite pivot is its render's world origin)
    placed = {"prop_orrin": (13.95, 1.12), "prop_press_lever": (14.35, 2.15), "prop_hesper": (44.6, 0.2),
              "prop_hesper_arm": (44.8, 1.2), "prop_comma_tail": (62.45, 5.28), "prop_wheel": (38.0, -5.2)}
    skip = {"prop_codex_shutter", "prop_opencode_grille"}            # mounted on the doors; drawn by the door rig
    props = []
    for p in art.get("props", []):
        if p["name"] in skip:
            continue
        dx, dy = placed.get(p["name"], (0.0, 0.0))
        props.append({"file": p["file"], "bx": p["x"] + dx, "by": p["y"] + dy, "size_m": p["size_m"], "behind": p["name"] == "prop_wheel"})
    layers = []
    for name, L in art["layers"].items():
        pieces = compose_layer(name, L["tiles"], props if name == "play" else [], out)
        P = par.get(f"Layer {name}", {"factor": L["parallax"], "vfactor": L["parallax"], "scale": 1.0, "offset": [0, 0]})
        layers.append({"name": name, **P, "pieces": pieces})
        print(name, len(pieces), "pieces")
    sky = par.get("Layer sky", {"factor": 0.96, "vfactor": 0.96, "scale": 1.0, "offset": [0, 0]})
    Image.open(ART / "sky.png").convert("RGB").save(out / "layers/sky.webp", "WEBP", quality=86)
    shutil.copy(ART / "smooth_page.png", out / "layers/smooth_page.png")

    chars = {}
    for cid in ("ishia", "kai"):
        d = U / "Art/Characters" / cid.capitalize()
        at = json.loads((d / f"{cid}_atlas.json").read_text())
        Image.open(d / at["pages"][0]["color"]).convert("RGBA").save(out / f"chars/{cid}.webp", "WEBP", quality=92, method=6)
        shutil.copy(d / at["pages"][0]["color"].replace(".png", "_m.png"), out / f"chars/{cid}_m.png")
        clips = {c["name"]: {"loop": c["loop"], "drawings": [{"rect": dr["rect"], "pivot": dr["pivot"], "hold": dr["hold"]} for dr in c["drawings"]]}
                 for c in at["clips"]}
        chars[cid] = {"page": [at["pages"][0]["width"], at["pages"][0]["height"]], "ppm": at["ppm"], "ink": at.get("ink", "#2a1c17"),
                      "classes": at["classes"], "clips": clips}

    wsrc = (U / "Runtime/Game/Wardrobe.cs").read_text()
    dyes = [dict(zip(("item", "character", "slot", "cls", "hex"), m.groups())) for m in
            re.finditer(r'D\("([a-z_]+)",\s*"([a-z]+)",\s*"([a-z]+)",\s*"([a-z_]+)",\s*(?:null|"(#[0-9a-fA-F]{6})")\)', wsrc)]
    keep = float(re.search(r"PaintKeep\s*=\s*([0-9.]+)f", (U / "Runtime/Game/DyeApplier.cs").read_text()).group(1))
    econ = (U / "Runtime/Core/Progress/Economy.cs").read_text()
    items = {m.group(1): {"name": m.group(4), "price": int(m.group(5)), "seal": bool(m.group(6))} for m in
             re.finditer(r'Add\("([a-z_]+)", "([a-z]+)", "([a-z]+)", "([^"]+)", (\d+)(, "seal_[a-z_0-9]+")?\)', econ)}
    for d in dyes:
        d.update(items.get(d["item"], {}))

    places = json.loads((ROOT / "art/spec/world/places.json").read_text())
    plates = json.loads((U / "Art/Places/places_art.json").read_text())["plates"]
    for p in plates:
        shutil.copy(U / "Art/Places" / p["png"], out / "places" / p["png"])

    status = []
    for line in (ROOT / "docs/MILESTONE_1_EXECUTION_STATUS.md").read_text().splitlines():
        m = re.match(r"\| (\d) \| ([^|]+) \| ([^|]+) \| (.*) \|$", line)
        if m:
            ev = re.sub(r"\*\*|`", "", m.group(4)).strip()
            status.append({"ws": int(m.group(1)), "name": m.group(2).strip(), "status": re.sub(r"\*", "", m.group(3)).strip(), "evidence": ev})
    gates = {}
    for nm in ("type_report", "dye_report", "opening_report"):
        p = ROOT / "captures/qa" / f"{nm}.json"
        if p.exists():
            j = json.loads(p.read_text())
            f = j.get("findings", [])
            gates[nm] = {"checks": len(f), "pass": sum(1 for x in f if x.get("pass", True) and x.get("check") != "cut_edge_in_view"),
                         "frames": j.get("frames")}
    path = ROOT / "unity/Ochrebound/Logs/opening_path.json"
    data = {"ppm": PPM, "layers": layers, "sky": sky, "chars": chars, "dyes": dyes, "paintKeep": keep,
            "places": places, "plates": plates, "status": status, "gates": gates,
            "openingPath": json.loads(path.read_text()) if path.exists() else None,
            "walk": [[-6, 1.5], [3, 1.5], [27.4, 3.1], [47.5, 3.1], [69.5, 4.7], [106, 4.7]]}
    (out / "data.json").write_text(json.dumps(data, ensure_ascii=False, separators=(",", ":")))
    total = sum(f.stat().st_size for f in out.rglob("*") if f.is_file())
    big = max(f.stat().st_size for f in out.rglob("*") if f.is_file())
    print(f"site assets: {sum(1 for f in out.rglob('*') if f.is_file())} files, {total / 1e6:.1f} MB, largest {big / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
