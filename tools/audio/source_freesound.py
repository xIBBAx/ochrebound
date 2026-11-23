"""Source CC0 recordings from Freesound for the game's foley and ambience (real-sound skill, step 2).

    python3 tools/audio/source_freesound.py [--per 6]
Raw downloads go to audio/incoming/<category>/fs-<id>_<slug>.ogg (git-ignored); one manifest per category in
audio/incoming/manifests/<category>.json with id, user, title, page URL, preview URL and the licence read on the
sound's own page. CC0 only (search filter + page check): nothing in the game needs an attribution line.
Sequential and polite (one request at a time, short pauses).
"""
import argparse
import json
import re
import time
import urllib.parse
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "audio/incoming"
UA = {"User-Agent": "Mozilla/5.0 (game foley sourcing; polite)"}
CATS = {
    "giant_step": ["distant boom thud", "deep impact distant", "low thud rumble", "heavy footstep boom"],   # Painterly revamp: the colossus
    "foot_stone": ["footsteps stone", "footstep stone single", "footsteps cobblestone"],
    "foot_wood": ["footsteps wooden planks", "footsteps wood bridge", "walking wooden floor boots"],
    "land": ["jump land ground", "landing feet thud", "body land dirt"],
    "wind": ["wind gentle", "breeze ambience", "wind loop soft"],
    "paper": ["paper flutter", "paper sheet wind", "paper rustle"],
    "lantern": ["lantern creak metal", "hanging sign creak", "chain creak swing"],
    "bridge": ["wooden bridge creak", "rope bridge creak", "wood creak"],
    "press": ["heavy wooden thud", "wood clunk", "rubber stamp paper", "wooden lever thump"],   # a hand screw-press, not a machine
    "plank_tap": ["knock wood plank", "tapping wood", "hammer tap wood"],
    "water": ["water wheel", "stream gentle", "creek water flowing"],
    "town": ["distant village ambience", "town ambience distant", "market distant murmur"],
    # repair pass (22 Nov): the sounds of the town's work, each caused by a contact on screen
    "dye_dip": ["dipping cloth in water bucket", "water slosh bucket", "cloth into water splash"],
    "dye_wring": ["wringing wet cloth", "wring towel water drip", "wet cloth squeeze water"],
    "cloth_hang": ["cloth flap shake", "shaking fabric", "laundry flap"],
    "paper_lay": ["paper sheet put down", "paper slide table", "sheet of paper handling"],
    "mallet": ["wooden mallet hit wood", "mallet strike wood", "wood on wood knock hit"],
    "plane": ["hand plane wood shaving", "planing wood", "wood plane"],
    "paper_air": ["paper airborne rustling", "paper sheets wind", "paper flutter air"],
    # the three Pillars, each by its material: a warm lamp in the copper rotunda, an iron shutter, a timber lattice
    "lamp_hiss": ["oil lamp flame", "lantern flame burning", "gas lamp hiss quiet"],
    "shutter_iron": ["metal shutter rattle", "iron gate rattle small", "metal shutter shake"],
    "lattice_wind": ["wind through wooden slats", "wind whistle wood", "wind through fence"],
    # Meadow Light (owner's reference, 22 Nov): a calm open meadow under the town, low cortisol, nothing sudden
    "meadow": ["skylark meadow", "meadow birds summer ambience", "countryside birds field morning", "grassland birds breeze"],
    # the opening's sound (22 Nov): night, the heartbeat clue, and real instruments for the score (no voices anywhere)
    "night_crickets": ["crickets night ambience", "summer night crickets field", "night insects meadow"],
    "heartbeat": ["heartbeat slow", "heart beat calm", "heartbeat close"],
    "cello_note": ["cello long note", "cello sustained note", "cello drone note"],
    "piano_felt": ["felt piano note", "soft piano single note", "muted piano note"],
}


def get(url):
    req = urllib.request.Request(url, headers=UA)
    with urllib.request.urlopen(req, timeout=60) as r:
        return r.read()


def search(q):
    url = ("https://freesound.org/search/?q=" + urllib.parse.quote_plus(q)
           + "&f=license%3A%22Creative+Commons+0%22&s=Downloads+%28most+first%29")
    html = get(url).decode("utf-8", "replace")
    hits = []
    for m in re.finditer(r'data-mp3="(https://cdn\.freesound\.org/previews/\d+/(\d+)_(\d+)-lq\.mp3)"', html):
        hits.append((int(m.group(2)), m.group(1)))
    users = dict((int(i), u) for u, i in re.findall(r'href="/people/([^/]+)/sounds/(\d+)/"', html))
    seen, out = set(), []
    for sid, mp3 in hits:
        if sid in seen or sid not in users:
            continue
        seen.add(sid)
        out.append({"id": sid, "user": users[sid], "preview": mp3.replace("-lq.mp3", "-hq.ogg")})
    return out


def page_info(sid, user):
    html = get(f"https://freesound.org/people/{user}/sounds/{sid}/").decode("utf-8", "replace")
    title = re.search(r"<title>([^<]+)</title>", html)
    lic = "CC0" if re.search(r"creativecommons\.org/publicdomain/zero/1\.0|Creative Commons 0", html) else "UNVERIFIED"
    dur = re.search(r'"duration"\s*:\s*"?([\d.]+)', html) or re.search(r"(\d+:\d\d\.\d+)", html)
    return (title.group(1).split("|")[0].strip() if title else str(sid)), lic


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--per", type=int, default=6)
    ap.add_argument("cats", nargs="*")
    a = ap.parse_args()
    (OUT / "manifests").mkdir(parents=True, exist_ok=True)
    import sys as _sys
    only = a.cats
    for cat, queries in CATS.items():
        if only and cat not in only:
            continue
        d = OUT / cat
        d.mkdir(parents=True, exist_ok=True)
        man, got = [], set()
        for q in queries:
            try:
                hits = search(q)
            except Exception as e:
                print("search failed", cat, q, e); continue
            time.sleep(1.0)
            for h in hits[: a.per]:
                if h["id"] in got:
                    continue
                try:
                    title, lic = page_info(h["id"], h["user"])
                    time.sleep(0.8)
                    if lic != "CC0":
                        print("skip (licence)", h["id"], lic); continue
                    slug = re.sub(r"[^a-z0-9]+", "-", title.lower()).strip("-")[:40]
                    f = d / f"fs-{h['id']}_{slug}.ogg"
                    if not f.exists():
                        f.write_bytes(get(h["preview"]))
                        time.sleep(0.8)
                    got.add(h["id"])
                    man.append({"file": str(f.relative_to(ROOT)), "source": "freesound", "id": h["id"], "user": h["user"],
                                "title": title, "page": f"https://freesound.org/people/{h['user']}/sounds/{h['id']}/",
                                "download": h["preview"], "licence_seen": lic, "query": q})
                except Exception as e:
                    print("item failed", h["id"], e)
        (OUT / "manifests" / f"{cat}.json").write_text(json.dumps(man, indent=1))
        print(cat, len(man), flush=True)


if __name__ == "__main__":
    main()
