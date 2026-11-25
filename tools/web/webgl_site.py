"""Turn the Unity WebGL build into a static site any host can serve (Cloudflare Pages: 25 MiB per file).

    ~/.venvs/ochrebound/bin/python -I tools/web/webgl_site.py [--build D:/ochrebound-web/Ochrebound/Builds/WebGL] [--out D:/ochrebound-web/dist]
    npx wrangler@4 pages deploy D:/ochrebound-web/dist --project-name ochrebound --branch main

Unity's four files (loader, data, framework, code) are taken from the build folder by kind; StreamingAssets (the films) is copied as is. Files over 24 MiB are split into parts named by content
hash; the page downloads them (with a real progress bar and the browser's Cache API, so a second visit is instant),
joins them into a Blob and hands Unity a blob URL. The build is gzip with Unity's own decompression, so no special
server headers are needed. The page is noindex (an unlisted private preview), and says plainly who made it.
"""
import argparse
import hashlib
import json
import re
import shutil
from pathlib import Path

PART = 24 * 1024 * 1024


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--build", default="/mnt/d/ochrebound-web/Ochrebound/Builds/WebGL")
    ap.add_argument("--out", default="/mnt/d/ochrebound-web/dist")
    ap.add_argument("--template", default="webgl_index.html")
    ap.add_argument("--film", default=None, help="the opening cinematic (mp4), played over the loading game")
    ap.add_argument("--title", default=None, help="the title backdrop image (any format; written as title.webp)")
    ap.add_argument("--music", default=None, help="the lo-fi track the page plays under the film (encoded to AAC)")
    ap.add_argument("--no-streaming", action="store_true", help="leave StreamingAssets out (a build that plays no films from it)")
    ap.add_argument("--streaming-dirs", default="", help="only these StreamingAssets folders (comma list), e.g. giants")
    a = ap.parse_args()
    build, out = Path(a.build), Path(a.out)
    names = {}
    kinds = {"loaderUrl": ".loader.js", "dataUrl": ".data", "frameworkUrl": ".framework.js", "codeUrl": ".wasm"}
    for f in sorted((build / "Build").iterdir()):
        for key, mark in kinds.items():
            if mark in f.name and (key != "loaderUrl" or f.name.endswith(".loader.js")):
                names[key] = f.name
    missing = [k for k in kinds if k not in names]
    if missing:
        raise SystemExit(f"build is missing {missing}")
    if out.exists():
        shutil.rmtree(out)
    (out / "Build").mkdir(parents=True)
    manifest = {}
    for key, fn in names.items():
        src = build / "Build" / fn
        data = src.read_bytes()
        if len(data) <= PART:
            shutil.copy(src, out / "Build" / fn)
            manifest[key] = {"url": "Build/" + fn, "size": len(data)}
        else:
            parts = []
            for i in range(0, len(data), PART):
                chunk = data[i:i + PART]
                pn = f"{fn}.{hashlib.sha256(chunk).hexdigest()[:12]}.part"
                (out / "Build" / pn).write_bytes(chunk)
                parts.append({"url": "Build/" + pn, "size": len(chunk)})
            manifest[key] = {"parts": parts, "size": len(data)}
    # the films stream from StreamingAssets (VideoPlayer URLs), never through the bundle; each stays under the host's limit
    sa = build / ("StreamingAssets" if not a.no_streaming else "__none__")
    giants = []
    if sa.is_dir():
        for f in sorted(sa.rglob("*")):
            if f.is_file() and f.suffix != ".meta":
                if a.streaming_dirs and f.relative_to(sa).parts[0] not in a.streaming_dirs.split(","):
                    continue
                if f.stat().st_size > 25 * 1024 * 1024:
                    raise SystemExit(f"{f.name} is over 25 MiB; a host like Pages would refuse it")
                dst = out / "StreamingAssets" / f.relative_to(sa)
                dst.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy(f, dst)
                rel = f.relative_to(sa).as_posix()
                if rel.startswith("giants/") and f.suffix == ".mp4":
                    # the page holds every giant clip in memory before the game starts (25 Nov 2026): the players read
                    # blob URLs, never the network; the hash in the query makes a new deploy's clip a new fetch
                    giants.append({"file": rel, "url": "StreamingAssets/" + rel + "?v=" + hashlib.sha256(f.read_bytes()).hexdigest()[:12],
                                   "size": f.stat().st_size})
    tpl = (Path(__file__).parent / a.template).read_text()
    film = poster = None
    if a.film and Path(a.film).exists():
        if Path(a.film).stat().st_size > 25 * 1024 * 1024:
            raise SystemExit("the film is over 25 MiB")
        (out / "film").mkdir(exist_ok=True); shutil.copy(a.film, out / "film" / "opening.mp4"); film = "film/opening.mp4"
        # its first frame as the poster: what the Play click shows at once while the film starts (25 Nov 2026)
        import subprocess
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(out / "film" / "opening.mp4"), "-frames:v", "1",
                        "-c:v", "libwebp", "-quality", "88", str(out / "film" / "poster.webp")], check=True)
        poster = "film/poster.webp"
    if a.title:
        from PIL import Image
        im = Image.open(a.title).convert("RGB"); im.thumbnail((2560, 1440)); im.save(out / "title.webp", "WEBP", quality=86, method=6)
    music = None
    if a.music:
        import subprocess
        (out / "music").mkdir(exist_ok=True)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", a.music, "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart",
                        str(out / "music" / "lofi.m4a")], check=True)
        music = "music/lofi.m4a"
    (out / "index.html").write_text(tpl.replace("/*MANIFEST*/null", json.dumps(manifest)).replace("/*FILM*/null", json.dumps(film)).replace("/*POSTER*/null", json.dumps(poster)).replace("/*GIANTS*/null", json.dumps(giants))
                                    .replace("/*MUSIC*/null", json.dumps(music)))
    (out / "robots.txt").write_text("User-agent: *\nDisallow: /\n")
    (out / "_headers").write_text("/*\n  X-Robots-Tag: noindex\n  X-Content-Type-Options: nosniff\n/\n  Cache-Control: no-cache\n/index.html\n  Cache-Control: no-cache\n/Build/*\n  Cache-Control: public, max-age=31536000, immutable\n/StreamingAssets/*\n  Cache-Control: public, max-age=86400\n/film/*\n  Cache-Control: public, max-age=86400\n/music/*\n  Cache-Control: public, max-age=86400\n")
    total = sum(f.stat().st_size for f in out.rglob("*") if f.is_file())
    big = max(f.stat().st_size for f in out.rglob("*") if f.is_file())
    print(json.dumps({k: (v.get("size"), len(v.get("parts", [])) or 1) for k, v in manifest.items()}))
    print(f"site: {sum(1 for f in out.rglob('*') if f.is_file())} files, {total / 1e6:.1f} MB, largest {big / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
