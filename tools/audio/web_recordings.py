#!/usr/bin/env python3
"""The soundtrack's recordings as the web player fetches them (AAC in an m4a, which every browser plays).

    ~/.venvs/ochrebound/bin/python -I tools/audio/web_recordings.py

The web build leaves five pieces out of its first download (Editor/SoundtrackImport.WebHold); the player asks for each one
the first time it is wanted (Runtime/Game/Soundtrack/ScoreRecordings.cs). Each is made from the best copy there is: the
lossless master where the archive has one, otherwise the game's own recording. Run it again whenever a recording changes.
"""
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GAME = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Audio"
OUT = ROOT / "unity/Ochrebound/Assets/StreamingAssets/soundtrack/music"
PIECES = {
    "menu": GAME / "menu_theme.ogg",
    "night": ROOT / "audio/ost/masters/ochrebound_night_theme.flac",
    "citadel": GAME / "cloud_citadel.ogg",
    "arch": GAME / "film_score.ogg",
    "guide": GAME / "ochre_and_stone.ogg",
}

OUT.mkdir(parents=True, exist_ok=True)
total = 0
for name, src in PIECES.items():
    if not src.is_file():
        raise SystemExit(f"missing {src.relative_to(ROOT)}")
    out = OUT / f"{name}.m4a"
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(src), "-map", "0:a:0", "-vn", "-ar", "44100", "-ac", "2", "-map_metadata", "-1",
                    "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", str(out)], check=True)
    n = out.stat().st_size; total += n
    print(f"{out.relative_to(ROOT)}  {n / 1e6:.2f} MB")
print(f"{total / 1e6:.2f} MB, none of it in the first download")
