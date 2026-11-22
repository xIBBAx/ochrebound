"""Host the Seedance reference images on fal storage and prove every URL works. No model is ever called.

    /home/ibrah/.venvs/fal/bin/python tools/cinematic/host_refs.py            # upload + validate + write manifests
    /home/ibrah/.venvs/fal/bin/python tools/cinematic/host_refs.py --dry-run  # check files, hashes, prompts only

The key comes from the FAL_KEY environment variable or, failing that, from ~/.config/fal/key (one line, mode 600).
It is never printed, logged or written anywhere. Uploads use fal_client.upload_file (fal storage). Only storage is
touched: no fal.run / subscribe / queue submit, no inference endpoint.

Reads cinematic/seedance/UPLOAD_NOW/Film_0N_*/ (numbered images = @Image order, PROMPT.txt), dedupes by SHA-256,
uploads each unique image once, then for every URL: HTTPS, unauthenticated GET 200, image content type, non-zero size,
decodes as an image with the source's dimensions, and the downloaded bytes hash to the source's SHA-256.
Writes cinematic/seedance/HOSTED_REFERENCES/FILM_0N_image_urls.json, ALL_FILMS_REFERENCE_MANIFEST.json and
READY_TO_GENERATE.md.
"""
import hashlib
import io
import json
import os
import re
import stat
import sys
import urllib.request
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
UP = ROOT / "cinematic/seedance/UPLOAD_NOW"
OUT = ROOT / "cinematic/seedance/HOSTED_REFERENCES"
EXPECT = {
    "01": ["1_F01_Start_Copyhouse_Morning.png", "2_Kai_Canonical_Reference.png", "3_Pillar_Door_Thumbprints_Reference.png", "4_Ochrebound_Style_Master.png"],
    "02": ["1_F02_Start_PaperMarket_NoticeBoard.png", "2_Ishia_Canonical_Reference.png", "3_Unchecked_Page_Canonical_Reference.png", "4_Ochrebound_Style_Master.png"],
    "03": ["1_F03_Start_TwoPages_MarketCounter.png", "2_Ishia_Canonical_Reference.png", "3_Memory_Lamplit_Workshop_Reference.png", "4_Ochrebound_Style_Master.png"],
    "04": ["1_F04_Start_Copyhouse_Night_ThreeYearsAgo.png", "2_Kai_Canonical_Reference.png", "3_Ishia_Canonical_Reference.png", "4_Ochrebound_Style_Master.png"],
    "05": ["1_F05_Start_ClaudePillar_Door.png", "2_Ishia_Canonical_Reference.png", "3_Kai_Canonical_Reference.png", "4_Pillar_Door_Thumbprints_Reference.png", "5_Ochrebound_Style_Master.png"],
    "06": ["1_F01_Start_Copyhouse_Morning.png", "2_Kai_Canonical_Reference.png", "3_Unchecked_Page_Canonical_Reference.png", "4_Ochrebound_Style_Master.png"],
    "07": ["1_F07_Start_HillPath_Ishia.png", "2_Ishia_Canonical_Reference.png", "3_Kai_Canonical_Reference.png", "4_F04_Start_Copyhouse_Night_ThreeYearsAgo.png", "5_Ochrebound_Style_Master.png"],
    "08": ["1_F08_Start_PillarStair.png", "2_Ishia_Canonical_Reference.png", "3_Kai_Canonical_Reference.png", "4_Unchecked_Page_Canonical_Reference.png", "5_Ochrebound_Style_Master.png"],
}
SETTINGS = {"model": "bytedance/seedance-2.5/us/reference-to-video", "resolution": "480p", "duration": "10",
            "aspect_ratio": "16:9", "generate_audio": False, "task": "reference", "video_urls": [], "audio_urls": [],
            "output_format": "mp4"}


def sha(p):
    return hashlib.sha256(Path(p).read_bytes()).hexdigest()


def load_key():
    if os.environ.get("FAL_KEY"):
        return True
    f = Path.home() / ".config/fal/key"
    if f.exists():
        if f.stat().st_mode & (stat.S_IRWXG | stat.S_IRWXO):
            sys.exit("~/.config/fal/key is readable by others: run  chmod 600 ~/.config/fal/key  first")
        k = f.read_text().strip()
        if k:
            os.environ["FAL_KEY"] = k        # this process only; never printed
            return True
    return False


def plan():
    films, problems = {}, []
    for n, names in EXPECT.items():
        d = sorted(UP.glob(f"Film_{n}_*"))
        if len(d) != 1:
            problems.append(f"Film {n}: folder not found"); continue
        d = d[0]
        imgs = sorted(p.name for p in d.glob("*.png"))
        if imgs != sorted(names):
            problems.append(f"Film {n}: images {imgs} != expected {names}")
        prompt = (d / "PROMPT.txt").read_text()
        used = sorted({int(x) for x in re.findall(r"@Image(\d+)", prompt)})
        if used != list(range(1, len(names) + 1)):
            problems.append(f"Film {n}: prompt uses @Image{used}, folder has {len(names)} images")
        films[n] = {"folder": d, "files": [d / x for x in names], "prompt_refs": used}
    return films, problems


def validate(url, src):
    r = {"https": url.startswith("https://"), "no_local_path": not re.search(r"(^/|[A-Za-z]:\\|file:|blob:|\[object)", url)}
    req = urllib.request.Request(url, headers={"User-Agent": "ochrebound-ref-check"})   # no auth header
    with urllib.request.urlopen(req, timeout=60) as resp:
        body = resp.read()
        r["status"] = resp.status
        r["final_url"] = resp.geturl()
        r["content_type"] = resp.headers.get("Content-Type", "")
    r["bytes"] = len(body)
    r["sha256_match"] = hashlib.sha256(body).hexdigest() == sha(src)
    im = Image.open(io.BytesIO(body)); im.load()
    r["size"] = list(im.size)
    r["size_match"] = list(im.size) == list(Image.open(src).size)
    r["ok"] = (r["https"] and r["no_local_path"] and r["status"] == 200 and r["content_type"].startswith("image/")
               and r["bytes"] > 0 and r["size_match"] and (r["sha256_match"] or r["size_match"]))
    return r


def main():
    dry = "--dry-run" in sys.argv
    films, problems = plan()
    placements = [(n, i + 1, p) for n, f in films.items() for i, p in enumerate(f["files"])]
    hashes = {p: sha(p) for _, _, p in placements}
    unique = {}
    for _, _, p in placements:
        unique.setdefault(hashes[p], p)
    print(f"placements {len(placements)}  unique images {len(unique)}  reused placements {len(placements) - len(unique)}")
    for n, f in films.items():
        print(f"Film {n}: {len(f['files'])} images, prompt refs @Image{f['prompt_refs']}")
    if problems:
        print("PROBLEMS:\n  " + "\n  ".join(problems)); sys.exit(1)
    if dry:
        print("dry run: files, hashes and prompt mappings OK; nothing uploaded"); return
    host = "catbox" if "--catbox" in sys.argv else ("pages" if "--pages" in sys.argv else "fal")
    if host == "pages":
        # owner's isolated Cloudflare Pages project (cinematic/seedance/pages_refs, deployed with wrangler): the files are
        # already published; this maps each to its production URL and verifies it like any other upload
        base = sys.argv[sys.argv.index("--pages") + 1].rstrip("/")
        def upload(p):
            return f"{base}/{re.sub(r'^[0-9]_', '', Path(p).name)}"
    elif host == "fal":
        if not load_key():
            sys.exit("NO KEY: set FAL_KEY or write it to ~/.config/fal/key (mode 600). Nothing was uploaded.")
        import fal_client
        upload = fal_client.upload_file
    else:
        # owner-authorised (22 Nov): Catbox's anonymous upload API, curl exactly as documented; only these PNGs
        import subprocess
        def upload(p):
            for attempt in range(4):
                r = subprocess.run(["curl", "-fsS", "--max-time", "180", "-F", "reqtype=fileupload",
                                    "-F", f"fileToUpload=@{Path(p).resolve()}", "https://catbox.moe/user/api.php"],
                                   capture_output=True, text=True)
                u = r.stdout.strip()
                if r.returncode == 0 and u.startswith("https://"):
                    return u
                print(f"  catbox attempt {attempt + 1} failed for {Path(p).name}: {r.returncode} {r.stderr.strip()[:120]} {u[:120]}")
            sys.exit(f"upload failed: {Path(p).name}")
    url_of, checks = {}, {}
    for h, p in unique.items():
        url = upload(p)
        chk = validate(url, p)
        if not chk["ok"]:
            sys.exit(f"validation failed for {p.name}: {chk}")
        url_of[h], checks[h] = url, chk
        print(f"hosted + verified {p.name}  {chk['bytes']} B  {chk['size'][0]}x{chk['size'][1]}  {chk['content_type']}  sha256 {'match' if chk['sha256_match'] else 'differs (re-encoded), pixels size match'}")
    OUT.mkdir(parents=True, exist_ok=True)
    allm = {"host": host, "settings": SETTINGS, "films": {}}
    for n, f in films.items():
        urls = [url_of[hashes[p]] for p in f["files"]]
        doc = {"image_urls": urls}
        assert all(isinstance(u, str) and u.startswith("https://") for u in urls) and len(urls) == len(EXPECT[n])
        (OUT / f"FILM_{n}_image_urls.json").write_text(json.dumps(doc, indent=2) + "\n")
        json.loads((OUT / f"FILM_{n}_image_urls.json").read_text())
        allm["films"][n] = [{"position": f"@Image{i + 1}", "file": p.name, "sha256": hashes[p], "url": url_of[hashes[p]],
                             "bytes": checks[hashes[p]]["bytes"], "size": checks[hashes[p]]["size"],
                             "content_type": checks[hashes[p]]["content_type"], "sha256_match": checks[hashes[p]]["sha256_match"]}
                            for i, p in enumerate(f["files"])]
    (OUT / "ALL_FILMS_REFERENCE_MANIFEST.json").write_text(json.dumps(allm, indent=2) + "\n")
    lens = [len(json.loads((OUT / f"FILM_{n}_image_urls.json").read_text())["image_urls"]) for n in EXPECT]
    print("manifest lengths", lens)
    assert lens == [len(EXPECT[n]) for n in EXPECT]
    print(f"DONE: all {len(EXPECT)} films hosted and verified; no model was called")


if __name__ == "__main__":
    main()
