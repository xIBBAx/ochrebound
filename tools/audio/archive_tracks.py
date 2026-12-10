#!/usr/bin/env python3
"""Brings the two pieces that were only ever heard outside the game into the Sound Folio, at listening quality.

    ~/.venvs/ochrebound/bin/python -I tools/audio/archive_tracks.py --citadel MASTER.wav --guide ORIGINAL.mp3

  OCHRE-04 Beyond the Cloud Citadel   the opening film's score, whole (the film fades it at 60 s). Without --citadel it is
                                      taken from web_cinematic/opening_cinematic.mp4 itself.
  OCHRE-06 Ochre and Stone            the Field Guide's reading music, levelled the way the guide's own copy is. Without
                                      --guide it is taken from docs/media/audio/field_guide_ambience.mp4.

The long fades below are the pieces' own; only silence is trimmed.
"""
import argparse
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/Ochrebound/Assets/Ochrebound/Resources/Audio"


def encode(src, out, chain):
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", str(src), "-map", "0:a:0", "-vn", "-af", chain, "-ar", "44100", "-ac", "2",
                    "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis", "-q:a", "6", str(out)], check=True)
    print(out.name, out.stat().st_size)


ap = argparse.ArgumentParser(); ap.add_argument("--citadel"); ap.add_argument("--guide"); a = ap.parse_args()
encode(a.citadel or ROOT / "web_cinematic/opening_cinematic.mp4", OUT / "cloud_citadel.ogg", "aresample=44100:resampler=soxr,afade=t=in:d=0.005")
encode(a.guide or ROOT / "docs/media/audio/field_guide_ambience.mp4", OUT / "ochre_and_stone.ogg",
       "atrim=0:176,acompressor=threshold=-24dB:ratio=2.5:attack=120:release=1200:knee=6,afade=t=in:d=1.5,afade=t=out:st=170:d=6,volume=2.5dB,alimiter=limit=0.79" if a.guide else "anull")
