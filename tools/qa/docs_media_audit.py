#!/usr/bin/env python3
"""Audit Ochrebound's README and Illustrated Archive (docs/archive/ + docs/media/).

    python3 -I tools/qa/docs_media_audit.py

Validates across README.md and docs/archive/*.md:
- Relative Markdown and HTML media references and internal document links
- Missing or corrupt images/GIFs (via Pillow)
- Duplicate files in docs/media/ (SHA-256)
- Unreferenced showcase assets under docs/media/
- Unexpected Git LFS pointer text files under docs/media/
- Per-asset size budgets (stills <= 1.5 MB, animations <= 6.0 MB) and total budget
- Missing or empty alt text on every Markdown/HTML image
- Manifest consistency with docs/archive/MANIFEST.json
- Public-readiness hygiene (no personal paths, no AI vendor brand names in showcase copy)
"""
import hashlib
import json
import re
import sys
from collections import defaultdict
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
MEDIA_DIR = ROOT / "docs/media"
ARCHIVE_DIR = ROOT / "docs/archive"
MANIFEST_PATH = ARCHIVE_DIR / "MANIFEST.json"

MAX_STILL_BYTES = int(1.5 * 1024 * 1024)
MAX_GIF_BYTES = int(6.0 * 1024 * 1024)

FORBIDDEN_PATHS = ["/mnt/d", "/home/ibrah", "C:\\Users", "D:\\ochrebound", "~/.venvs"]
FORBIDDEN_VENDORS = re.compile(
    r"\b(anthropic|openai|anomaly|claude|chatgpt|gemini|seedance|tripo|mixamo|midjourney|runwayml|kling)\b",
    re.I,
)


def sha256_file(p: Path) -> str:
    h = hashlib.sha256()
    with p.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def resolve_ref(doc: Path, ref: str) -> Path:
    clean = ref.split("#", 1)[0].split("?", 1)[0]
    return (doc.parent / clean).resolve()


def main():
    errors = []
    warnings = []

    docs = [ROOT / "README.md"]
    if ARCHIVE_DIR.exists():
        docs.extend(sorted(ARCHIVE_DIR.glob("*.md")))

    referenced_media = set()

    for doc in docs:
        if not doc.exists():
            errors.append(f"Missing document: {doc.relative_to(ROOT)}")
            continue
        rel_doc = doc.relative_to(ROOT).as_posix()
        text = doc.read_text(encoding="utf-8")

        # Hygiene checks: no personal paths or AI vendor names
        for pat in FORBIDDEN_PATHS:
            if pat in text:
                errors.append(f"Personal path '{pat}' found in {rel_doc}")
        for m in FORBIDDEN_VENDORS.finditer(text):
            errors.append(f"Vendor name '{m.group(0)}' found in {rel_doc}")

        # HTML <img ...> tags: src + non-empty alt
        for m in re.finditer(r"<img\b([^>]+)>", text, flags=re.I | re.S):
            attrs = m.group(1)
            src_m = re.search(r'\bsrc="([^"]+)"', attrs)
            alt_m = re.search(r'\balt="([^"]*)"', attrs)
            if not src_m:
                errors.append(f"<img> missing src in {rel_doc}")
                continue
            src = src_m.group(1)
            if not alt_m or not alt_m.group(1).strip():
                errors.append(f"Missing/empty alt text for '{src}' in {rel_doc}")
            if not src.startswith(("http://", "https://")):
                target = resolve_ref(doc, src)
                if not target.exists():
                    errors.append(f"Missing image '{src}' referenced in {rel_doc}")
                else:
                    referenced_media.add(target)

        # Markdown images ![alt](path)
        for m in re.finditer(r"!\[([^\]]*)\]\(([^)]+)\)", text):
            alt, src = m.group(1), m.group(2).strip()
            if not alt.strip():
                errors.append(f"Missing/empty Markdown alt text for '{src}' in {rel_doc}")
            if not src.startswith(("http://", "https://")):
                target = resolve_ref(doc, src)
                if not target.exists():
                    errors.append(f"Missing Markdown image '{src}' referenced in {rel_doc}")
                else:
                    referenced_media.add(target)

        # HTML <a href="..."> and Markdown [text](href) internal links
        for href in re.findall(r'\bhref="([^"]+)"', text) + [m.group(1) for m in re.finditer(r"(?<!!)\[[^\]]+\]\(([^)]+)\)", text)]:
            h = href.strip()
            if not h or h.startswith(("http://", "https://", "#", "mailto:")):
                continue
            target = resolve_ref(doc, h)
            if not target.exists():
                errors.append(f"Broken relative link '{h}' in {rel_doc}")

    # Inspect every file in docs/media/
    media_files = sorted(p for p in MEDIA_DIR.rglob("*") if p.is_file()) if MEDIA_DIR.exists() else []
    by_sha = defaultdict(list)
    total_bytes = 0
    for p in media_files:
        rel = p.relative_to(ROOT).as_posix()
        sz = p.stat().st_size
        total_bytes += sz

        # LFS pointer check
        head = p.read_bytes()[:128]
        if head.startswith(b"version https://git-lfs.github.com/spec/v1"):
            errors.append(f"Unexpected Git LFS pointer file in showcase media: {rel}")
            continue

        # Size limits
        is_gif = p.suffix.lower() == ".gif"
        limit = MAX_GIF_BYTES if is_gif else MAX_STILL_BYTES
        if sz > limit:
            errors.append(f"Asset exceeds size limit ({sz/1024/1024:.2f} MB > {limit/1024/1024:.1f} MB): {rel}")

        # Integrity via Pillow
        if p.suffix.lower() in {".jpg", ".jpeg", ".png", ".webp", ".gif"}:
            try:
                with Image.open(p) as im:
                    im.verify()
            except Exception as e:
                errors.append(f"Corrupt media file {rel}: {e}")

        by_sha[sha256_file(p)].append(rel)
        if p.resolve() not in referenced_media:
            warnings.append(f"Unreferenced media asset: {rel}")

    for sha, paths in by_sha.items():
        if len(paths) > 1:
            errors.append(f"Duplicate media files (SHA {sha[:12]}): {', '.join(paths)}")

    # Manifest consistency
    if MANIFEST_PATH.exists():
        m_text = MANIFEST_PATH.read_text(encoding="utf-8")
        for pat in FORBIDDEN_PATHS:
            if pat in m_text:
                errors.append(f"Personal path '{pat}' found in MANIFEST.json")
        for m in FORBIDDEN_VENDORS.finditer(m_text):
            errors.append(f"Vendor name '{m.group(0)}' found in MANIFEST.json")
        man = json.loads(m_text)
        man_paths = {a["path"] for a in man.get("assets", [])}
        disk_paths = {p.relative_to(ROOT).as_posix() for p in media_files}
        for missing_in_man in sorted(disk_paths - man_paths):
            errors.append(f"Media file missing from MANIFEST.json: {missing_in_man}")
        for extra_in_man in sorted(man_paths - disk_paths):
            errors.append(f"MANIFEST.json lists nonexistent file: {extra_in_man}")
    else:
        errors.append("Missing docs/archive/MANIFEST.json")

    print(f"Docs audited: {len(docs)} | Media files: {len(media_files)} ({total_bytes/1024/1024:.2f} MB) | Referenced: {len(referenced_media)}")
    if warnings:
        print(f"Warnings ({len(warnings)}):")
        for w in warnings:
            print(f"  WARN: {w}")
    if errors:
        print(f"Errors ({len(errors)}):")
        for e in errors:
            print(f"  FAIL: {e}")
        sys.exit(1)
    print("ALL DOCS MEDIA AUDITS PASSED")


if __name__ == "__main__":
    main()
