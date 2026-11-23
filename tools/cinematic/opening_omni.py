"""The opening story cinematic (owner, 23 Nov): the same Kai, Ishia, Door and city, raised to a theatrical CGI cutscene
look (the way a fighting game's story films elevate its in-game art), three shots of ~5-6 s stitched with ffmpeg.

    set -a; . ~/.config/ochrebound/gemini.env; set +a
    ~/.venvs/ochrebound/bin/python -I tools/cinematic/opening_omni.py keys      # 3 keyframes (Nano Banana Pro)
    ~/.venvs/ochrebound/bin/python -I tools/cinematic/opening_omni.py shots     # animate each (Gemini Omni Flash)
    ~/.venvs/ochrebound/bin/python -I tools/cinematic/opening_omni.py cut       # ffmpeg: web_cinematic/opening_cinematic.mp4

References: the canonical character sheets (cinematic/seedance/refs), the owner's world plate
(ArtDirection/reference_target.png) and the Door from the stitched plate. The key is read from the environment only.
Every request and its id is logged to cinematic/opening/ledger.jsonl (no duplicate submissions on a rerun: a shot with
a saved video is skipped).
"""
from __future__ import annotations

import base64
import json
import subprocess
import sys
import time
import urllib.request
from pathlib import Path

ROOT = Path("/mnt/d/ochrebound")
OUT = ROOT / "cinematic/opening"
REFS = ROOT / "cinematic/seedance/refs"
WEB = ROOT / "web_cinematic"

LOOK = ("Theatrical high-budget stylized-realism CGI film frame, like the story cutscene of a AAA fighting game or a "
        "Final Fantasy CG film: physically based materials (woven wool and linen, worn leather, brass, weathered "
        "limestone with moss and lichen, aged timber), 35mm anamorphic lens, shallow depth of field, volumetric golden "
        "late-afternoon sunbeams from the upper left, drifting dust motes, warm amber key light and cool indigo-violet "
        "shadows, subtle film grain. NOT flat 2D, NOT cel shading, NOT a sprite. No text, no logos, no watermark.")
KAI = ("KAI: a lean young man of about eighteen, dark tousled hair, round wire spectacles, a deep navy-blue layered "
       "long coat with brass buttons and cream cuffs, a rust-red scarf, cream shirt and trousers, brown leather belt and "
       "pouches, tall brown boots, a rolled parchment scroll carried across his back, grounded and thoughtful.")
ISHIA = ("ISHIA: a girl of about sixteen, dark curly hair tied up in a ponytail with red ribbons, brass aviator goggles "
         "pushed up on her forehead, a long flowing crimson scarf, a teal tunic with gold embroidery over a cream shirt, "
         "loose cream trousers, leather satchel and belt pouches, brown lace-up boots, bright and fearless.")
WORLD = ("THE CITY: a sun-drenched Mediterranean-Levantine hill city. The prosperous Upper City gleams high above in pale "
         "limestone: domed citadel, multi-tier grand aqueducts, terraced gardens, cypresses, wooden sky-ships with cream "
         "sails gliding in blue-gold haze. Below it the forgotten Old Quarter: cracked weathered stone, moss-creeping "
         "bridge arches, patched terracotta awnings, soot-stained timber, laundry lines, jasmine vines, dusty amber air.")

SHOTS = [
    dict(name="s1_establishing", refs=["world"], seconds=6,
         key=("Wide establishing frame from high in the air: two wooden sky-ships with billowing cream sails glide past "
              "the gleaming pale-stone Upper City, its domed citadel and multi-tier aqueducts blazing in golden light; far "
              "below, through layers of golden mist, the shadowy crumbling rooftops and narrow lanes of the Old Quarter. "
              "No people visible. " + WORLD),
         move=("A sweeping aerial crane shot: the camera glides forward past the nearest sky-ship, its sails rippling and "
               "ropes swaying, then tilts and dives smoothly down through the golden mist toward the shadowy rooftops of "
               "the Old Quarter. Sunbeams shift, dust and mist drift. Smooth, majestic, no cuts.")),
    dict(name="s2_discovery", refs=["kai", "ishia", "door"], seconds=6,
         key=("Dramatic low-angle shot in a dusty Old Quarter alley: Kai and Ishia stand side by side, seen from behind at "
              "three-quarter, looking up at an ancient arched timber Door set deep in cracked mossy stone, overgrown with "
              "ivy, a forged iron ring at its centre; golden light rakes across the stone, her crimson scarf whips in the "
              "wind. " + KAI + " " + ISHIA),
         move=("A slow, dramatic low-angle dolly-in toward the two of them and the Door; Ishia's crimson scarf and their "
               "hair whip in a gust, dust swirls through the sunbeams, ivy leaves tremble. Both stay standing, breathing, "
               "looking up at the Door. Their faces and costumes stay exactly the same throughout.")),
    dict(name="s3_awakening", refs=["kai", "ishia", "door"], seconds=6,
         key=("Intense over-the-shoulder close-up: past Ishia's shoulder and crimson scarf and Kai's navy coat, a young hand "
              "reaches toward the forged iron ring of the ancient Door; fine golden light already leaks through the seams "
              "between the old planks, dust motes glowing in it. " + KAI + " " + ISHIA),
         move=("The hand closes on the iron ring; warm golden light blooms violently through every seam of the ancient "
               "wood, flooding the frame, dust motes swirling and glowing as something forgotten wakes inside. The camera "
               "pushes in slowly and the shot ends in an even, clean field of warm golden light.")),
]


def client():
    from google import genai
    return genai.Client()


def log(rec):
    OUT.mkdir(parents=True, exist_ok=True)
    rec["at"] = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
    with open(OUT / "ledger.jsonl", "a") as f:
        f.write(json.dumps(rec) + "\n")


def ref_images():
    from PIL import Image
    r = {"kai": Image.open(REFS / "Kai_Canonical_Reference.png"), "ishia": Image.open(REFS / "Ishia_Canonical_Reference.png"),
         "world": Image.open(ROOT / "ArtDirection/reference_target.png")}
    plate = Image.open(ROOT / "ArtDirection/plate_x2_av3.png")
    r["door"] = plate.crop((2900, 450, 3548, 1400))              # the Door in the ivy, from the owner's plate
    return r


def keys():
    from google.genai import types
    c, R = client(), ref_images()
    for s in SHOTS:
        dst = OUT / f"{s['name']}_key.png"
        if dst.exists():
            print("have", dst.name); continue
        parts = [f"Reference: {k}" for k in s["refs"]]
        contents = []
        for k in s["refs"]:
            contents += [f"Reference image ({k}): keep this identity exactly; ignore its drawing style.", R[k]]
        contents.append("Create ONE 16:9 cinematic film frame. " + s["key"] + " " + LOOK)
        resp = c.models.generate_content(
            model="gemini-3-pro-image", contents=contents,
            config=types.GenerateContentConfig(response_modalities=["IMAGE"],
                                               image_config=types.ImageConfig(aspect_ratio="16:9", image_size="2K")))
        img = None
        for part in resp.candidates[0].content.parts:
            if getattr(part, "inline_data", None) is not None and part.inline_data.data:
                img = part.inline_data.data
        if img is None:
            print("no image for", s["name"], resp.text if hasattr(resp, "text") else ""); continue
        dst.write_bytes(img)
        log({"step": "key", "shot": s["name"], "model": "gemini-3-pro-image", "refs": parts})
        print("key", dst.name, flush=True)


def b64png(im, max_side=1600):
    import io
    im = im.convert("RGB"); im.thumbnail((max_side, max_side))
    buf = io.BytesIO(); im.save(buf, "PNG"); return base64.b64encode(buf.getvalue()).decode()


def shots():
    """Submit every shot that has no video yet (background interactions; ids go to the ledger), then wait for all.
    The free key has no image generation, so each shot is made from the references directly: the canonical character
    sheets, the owner's world plate and the Door, with the elevated look and the camera move in words."""
    from google.genai import types
    from google import genai
    c = genai.Client(http_options=types.HttpOptions(retry_options=types.HttpRetryOptions(attempts=1)))
    R = ref_images()
    pending = {}
    led = [json.loads(l) for l in open(OUT / "ledger.jsonl")] if (OUT / "ledger.jsonl").exists() else []
    for s in SHOTS:
        dst = OUT / f"{s['name']}.mp4"
        if dst.exists():
            print("have", dst.name); continue
        prev = [r for r in led if r.get("step") == "shot" and r.get("shot") == s["name"] and r.get("interaction")]
        if prev and "--resubmit" not in sys.argv:
            pending[s["name"]] = prev[-1]["interaction"]; continue          # never submit the same shot twice
        inp = []
        for k in s["refs"]:
            inp.append({"type": "text", "text": f"Reference image ({k}): keep this identity and design exactly; ignore its flat drawing style."})
            inp.append({"type": "image", "data": b64png(R[k]), "mime_type": "image/png"})
        prompt = ("Create a 16:9 cinematic shot. " + s["key"] + " Camera and action: " + s["move"] + " " + LOOK +
                  " The characters' faces, hair, costumes and colours match the reference sheets exactly in every frame. "
                  "Natural physics and grounded motion. Silent: no speech, no music, no text, no subtitles.")
        inp.append({"type": "text", "text": prompt})
        inter = c.interactions.create(model="gemini-omni-flash-preview", input=inp, background=True,
                                      response_format={"type": "video", "duration": f"{s['seconds']}s", "resolution": "1080p",
                                                       "aspect_ratio": "16:9", "delivery": "uri"})
        log({"step": "shot", "shot": s["name"], "model": "gemini-omni-flash-preview", "interaction": inter.id, "refs": s["refs"]})
        print("submitted", s["name"], inter.id, flush=True)
        pending[s["name"]] = inter.id
    for name, iid in pending.items():
        inter = wait(c, c.interactions.get(iid))
        uri = video_uri(inter)
        if not uri:
            print("no video for", name, getattr(inter, "status", None), str(inter)[:600]); continue
        fetch(uri, OUT / f"{name}.mp4")
        log({"step": "video", "shot": name, "interaction": iid})
        print("video", name, flush=True)


def wait(c, inter, limit=1800):
    t0 = time.time()
    while getattr(inter, "status", "completed") not in ("completed", "failed", "cancelled") and time.time() - t0 < limit:
        time.sleep(10)
        inter = c.interactions.get(inter.id)
    return inter


def video_uri(inter):
    for o in (getattr(inter, "outputs", None) or []):
        d = o if isinstance(o, dict) else o.model_dump()
        if d.get("type") == "video":
            return d.get("uri") or d.get("data")
    return None


def fetch(uri, dst):
    import os
    if uri.startswith("http"):
        req = urllib.request.Request(uri, headers={"x-goog-api-key": os.environ["GEMINI_API_KEY"]})
        with urllib.request.urlopen(req, timeout=600) as r:
            dst.write_bytes(r.read())
    else:
        dst.write_bytes(base64.b64decode(uri))


def cut():
    WEB.mkdir(parents=True, exist_ok=True)
    clips = [OUT / f"{s['name']}.mp4" for s in SHOTS if (OUT / f"{s['name']}.mp4").exists()]
    assert clips, "no shots"
    # golden dissolves between the shots (0.6 s), the last shot ends in its own golden swell; 1080p H.264 for the web
    durs = [float(subprocess.check_output(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", str(p)]).decode().strip()) for p in clips]
    inputs, filt, last, off = [], [], "0:v", 0.0
    for i, p in enumerate(clips):
        inputs += ["-i", str(p)]
        filt.append(f"[{i}:v]scale=1920:1080:flags=lanczos,fps=30,format=yuv420p,setsar=1[v{i}]")
    cur = "v0"; acc = durs[0]
    for i in range(1, len(clips)):
        off = acc - 0.6
        filt.append(f"[{cur}][v{i}]xfade=transition=fadewhite:duration=0.6:offset={off:.3f}[x{i}]")
        cur = f"x{i}"; acc += durs[i] - 0.6
    filt.append(f"[{cur}]colorbalance=rh=0.03:bh=-0.03,fade=t=in:st=0:d=0.5[out]")
    dst = WEB / "opening_cinematic.mp4"
    cmd = ["ffmpeg", "-y", *inputs, "-filter_complex", ";".join(filt), "-map", "[out]", "-c:v", "libx264", "-preset", "slow",
           "-crf", "20", "-profile:v", "high", "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-an", str(dst)]
    subprocess.run(cmd, check=True)
    print("cut", dst, f"{acc:.1f}s")


if __name__ == "__main__":
    {"keys": keys, "shots": shots, "cut": cut}[sys.argv[1]]()
