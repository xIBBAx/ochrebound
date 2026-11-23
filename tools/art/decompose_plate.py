"""Split an illustrated plate into transparent RGBA layers with Qwen-Image-Layered (Apache-2.0) on its free Hugging
Face Space, occluded areas inpainted by the model. Writes ArtDirection/layers_raw/<run>/layer_N.png and the zip.

    ~/.venvs/ochrebound/bin/python -I tools/art/decompose_plate.py PLATE.png RUN [LAYERS] [SEED]
"""
import json
import shutil
import sys
from pathlib import Path

from gradio_client import Client, handle_file

plate, run = sys.argv[1], sys.argv[2]
n = int(sys.argv[3]) if len(sys.argv) > 3 else 6
seed = int(sys.argv[4]) if len(sys.argv) > 4 else 7
out = Path("/mnt/d/ochrebound/ArtDirection/layers_raw") / run
out.mkdir(parents=True, exist_ok=True)
prompt = ("A painterly 2D side-scrolling game scene, warm late-afternoon light. Layers from far to near: a pale blue sky "
          "with soft clouds; distant blue mountains with a gleaming white domed citadel and flying sail ships; the grand "
          "prosperous upper city with pristine multi-tier stone aqueducts, cypress trees and terraced gardens in cool "
          "haze; the middle town terraces with people talking on balconies and a market awning; the old worn quarter in "
          "front: a stone arched bridge walkway, an old printing workshop with a bearded pressman and a woman reading, a "
          "weathered wooden arched door with an iron ring in an ivy-covered stone wall with stairs; two children walking "
          "on the bridge; dark green leaves framing the bottom corners.")
c = Client("Qwen/Qwen-Image-Layered")
steps = int(sys.argv[5]) if len(sys.argv) > 5 else 20
res = c.predict(handle_file(plate), seed, False, prompt, " ", 4.0, steps, n, True, True, api_name="/infer_1")
layers, pptx, zipf = res
meta = []
for i, item in enumerate(layers):
    src = item["image"]["path"] if isinstance(item.get("image"), dict) else item.get("image")
    dst = out / f"layer_{i}.png"
    shutil.copy(src, dst)
    meta.append({"i": i, "file": dst.name, "caption": item.get("caption")})
if zipf:
    shutil.copy(zipf, out / "layers.zip")
(out / "meta.json").write_text(json.dumps({"plate": plate, "layers": n, "seed": seed, "items": meta}, indent=1))
print("OK", len(meta), out)
