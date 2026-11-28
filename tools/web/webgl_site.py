"""Turn the Unity WebGL build into a static site any host can serve (Cloudflare Pages: 25 MiB per file).

    ~/.venvs/ochrebound/bin/python -I tools/web/webgl_site.py [--build D:/ochrebound-web/Ochrebound/Builds/WebGL] [--out D:/ochrebound-web/dist]
    npx wrangler@4 pages deploy D:/ochrebound-web/dist --project-name ochrebound --branch main

Unity's four files (loader, data, framework, code) are taken from the build folder by kind; StreamingAssets (the films) is copied as is. Files over 24 MiB are split into parts named by content
hash; the page downloads them (with a real progress bar and the browser's Cache API, so a second visit is instant),
joins them into a Blob and hands Unity a blob URL. The build is gzip with Unity's own decompression, so no special
server headers are needed.

Launch (owner, 28 Nov 2026): the page is public (share cards need the social crawlers; --private puts noindex back),
carries Open Graph / Twitter cards with absolute URLs (--site-url), a web manifest, an optional Cloudflare Web Analytics
beacon (--analytics-token; nothing is loaded without one), and _headers: hashed /Build files and ?v=-versioned page
assets immutable for a year, the page itself always revalidated, nothing marked no-transform. Every file stays under
25 MiB (Cloudflare's static-asset limit) or the build stops.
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
    ap.add_argument("--menu-music", default=None, help="the title page's theme (audio/ost, approved 28 Nov 2026; encoded to AAC)")
    ap.add_argument("--no-streaming", action="store_true", help="leave StreamingAssets out (a build that plays no films from it)")
    ap.add_argument("--streaming-dirs", default="", help="only these StreamingAssets folders (comma list), e.g. giants")
    ap.add_argument("--site-url", default="https://ochrebound.ibrahim-sultan.workers.dev/", help="the public address (share cards need absolute URLs)")
    ap.add_argument("--analytics-token", default="", help="Cloudflare Web Analytics site token (the beacon is added only with one)")
    ap.add_argument("--private", action="store_true", help="an unlisted preview: noindex, robots Disallow")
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
    menu_music = None
    if a.menu_music:
        import subprocess
        (out / "music").mkdir(exist_ok=True)
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", a.menu_music, "-c:a", "aac", "-b:a", "160k", "-movflags", "+faststart",
                        str(out / "music" / "menu.m4a")], check=True)
        menu_music = "music/menu.m4a"
    # the page's own scripts and art (28 Nov 2026): the hardware probe's GPU benchmark tables (detect-gpu, served from here,
    # never from a CDN), the Folio, the fonts, the wordmark and the share card
    for sub in ("vendor", "menu"):
        src_dir = Path(__file__).resolve().parent / sub
        if src_dir.is_dir():
            shutil.copytree(src_dir, out / sub, dirs_exist_ok=True)
    site = a.site_url if a.site_url.endswith("/") else a.site_url + "/"
    html = (tpl.replace("/*MANIFEST*/null", json.dumps(manifest)).replace("/*FILM*/null", json.dumps(film)).replace("/*POSTER*/null", json.dumps(poster))
               .replace("/*GIANTS*/null", json.dumps(giants)).replace("/*MUSIC*/null", json.dumps(music)).replace("/*MENUMUSIC*/null", json.dumps(menu_music))
               .replace("/*SITEURL*/", site))
    # every page asset gets its content hash in the query, so a year-long immutable cache is safe across deploys
    def version(m):
        rel = m.group(2)
        f = out / rel
        if not f.is_file():
            return m.group(0)
        return f"{m.group(1)}{rel}?v={hashlib.sha256(f.read_bytes()).hexdigest()[:10]}"
    html = re.sub(r'(["(=])((?:menu|vendor|film|music)/[A-Za-z0-9_./-]+\.(?:webp|png|jpg|svg|woff2|js|mjs|m4a|mp4))(?![?\w])', version, html)
    beacon = ""
    if a.analytics_token:
        beacon = ('<script defer src="https://static.cloudflareinsights.com/beacon.min.js" '
                  f'data-cf-beacon=\'{json.dumps({"token": a.analytics_token})}\'></script>')
    html = html.replace("<!--CFBEACON-->", beacon)
    if a.private:
        html = html.replace('<meta charset="utf-8">', '<meta charset="utf-8">\n<meta name="robots" content="noindex, nofollow">', 1)
    (out / "index.html").write_text(html)
    (out / "manifest.webmanifest").write_text(json.dumps({
        "name": "Ochrebound", "short_name": "Ochrebound", "start_url": "./", "display": "fullscreen", "orientation": "landscape",
        "background_color": "#120c09", "theme_color": "#f3e9dc", "description": "Walk the sunlit quarter of the Ochre Basin beneath the Giants.",
        "icons": [{"src": "menu/og-card.jpg", "sizes": "1200x630", "type": "image/jpeg"}]}, indent=1))
    (out / "robots.txt").write_text("User-agent: *\nDisallow: /\n" if a.private else f"User-agent: *\nAllow: /\n\nSitemap: {site}sitemap.xml\n")
    if not a.private:
        (out / "sitemap.xml").write_text(f'<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9"><url><loc>{site}</loc></url></urlset>\n')
    hdr = ["/*", "  X-Content-Type-Options: nosniff", "  Referrer-Policy: strict-origin-when-cross-origin"]
    if a.private:
        hdr.append("  X-Robots-Tag: noindex")
    hdr += ["/", "  Cache-Control: public, max-age=0, must-revalidate", "/index.html", "  Cache-Control: public, max-age=0, must-revalidate",
            "/Build/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/menu/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/vendor/*", "  Cache-Control: public, max-age=86400",            # imported by path (unversioned): a day
            "/film/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/music/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/StreamingAssets/*", "  Cache-Control: public, max-age=31536000, immutable",
            "/manifest.webmanifest", "  Cache-Control: public, max-age=3600"]
    (out / "_headers").write_text("\n".join(hdr) + "\n")
    over = [f for f in out.rglob("*") if f.is_file() and f.stat().st_size >= 25 * 1024 * 1024]
    if over:
        raise SystemExit(f"over 25 MiB: {[str(f) for f in over]}")
    total = sum(f.stat().st_size for f in out.rglob("*") if f.is_file())
    big = max(f.stat().st_size for f in out.rglob("*") if f.is_file())
    print(json.dumps({k: (v.get("size"), len(v.get("parts", [])) or 1) for k, v in manifest.items()}))
    print(f"site: {sum(1 for f in out.rglob('*') if f.is_file())} files, {total / 1e6:.1f} MB, largest {big / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
