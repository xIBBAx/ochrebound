"""Small stills for the phone edition (19 Dec 2026), cut from art already in the repo. Nothing is repainted.

    ~/.venvs/ochrebound/bin/python -I tools/web/mobile_art.py

Writes tools/web/menu/m/:
  basin-day-{640,820,960}.webp   the Old Quarter under the sleeping giant (menu/folio_colour.webp), cropped to the giant
  basin-night-{640,820}.webp      the same view after curfew: a frame of menu/print-night.mp4, same crop, lamps lit
  print-day.webp, print-night.webp   still previews of the two motion prints (shown before any video is fetched)
  ochre_NN-{160,720,1254}.webp    each Sound Folio jacket with its printed type laid on the art, as one still
  plate-colour-{640,1600}.webp, plate-ink-{640,1600}.webp   the Old Quarter in colour and in first ink

The phone used to fetch the 2560 px title plate (537 KB) for a 330 px stage, and every jacket as a 1254 px JPEG plus a
1254 px PNG type layer plus a depth map. The build (webgl_site.py) versions these names by content hash.
"""
import subprocess
import tempfile
from pathlib import Path

from PIL import Image

HERE = Path(__file__).resolve().parent
MENU = HERE / "menu"
OUT = MENU / "m"
JACKETS = HERE.parents[1] / "unity/Ochrebound/Assets/StreamingAssets/soundtrack/jackets"
CROP_X0 = 0.36            # the giant's whole body, the aqueduct and the bell tower; the plate's own paper sky above
NIGHT_AT = 3.0            # seconds into print-night.mp4: fully printed, lamps lit


def save(im: Image.Image, name: str, width: int, q: int):
    w = min(width, im.width)
    im = im.resize((w, round(im.height * w / im.width)), Image.LANCZOS) if w != im.width else im
    im.save(OUT / name, "WEBP", quality=q, method=6)
    print(f"{name:28s} {im.size[0]}x{im.size[1]} {(OUT / name).stat().st_size / 1024:6.1f} KB")


def frame(video: Path, t: float) -> Image.Image:
    with tempfile.TemporaryDirectory() as d:
        png = Path(d) / "f.png"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-ss", str(t), "-i", str(video), "-frames:v", "1", str(png)], check=True)
        return Image.open(png).convert("RGB")


def crop(im: Image.Image) -> Image.Image:
    return im.crop((round(CROP_X0 * im.width), 0, im.width, im.height))


def main():
    OUT.mkdir(exist_ok=True)
    day = crop(Image.open(MENU / "folio_colour.webp").convert("RGB"))
    for w, q in ((640, 72), (820, 68), (960, 68)):        # q66-80 look the same on this paper grain at 2x zoom
        save(day, f"basin-day-{w}.webp", w, q)
    night = crop(frame(MENU / "print-night.mp4", NIGHT_AT))
    night = night.resize((night.width, round(night.width * day.height / day.width)), Image.LANCZOS)   # same aspect as the day
    for w in (640, 820):
        save(night, f"basin-night-{w}.webp", w, 82)
    save(frame(MENU / "print-day.mp4", 4.8), "print-day.webp", 640, 78)
    save(frame(MENU / "print-night.mp4", NIGHT_AT), "print-night.webp", 640, 78)
    for art in sorted(JACKETS.glob("ochre_*_art.jpg")):
        n = art.name[:8]
        im = Image.open(art).convert("RGBA")
        im.alpha_composite(Image.open(JACKETS / f"{n}_type.png").convert("RGBA").resize(im.size, Image.LANCZOS))
        im = im.convert("RGB")
        save(im, f"{n}-160.webp", 160, 76)
        save(im, f"{n}-720.webp", 720, 80)
        save(im, f"{n}-1254.webp", 1254, 86)
    for src, name in ((MENU / "folio_colour.webp", "plate-colour"), (MENU / "folio.webp", "plate-ink")):
        im = Image.open(src).convert("RGB")
        save(im, f"{name}-640.webp", 640, 78)
        save(im, f"{name}-1600.webp", 1600, 84)


if __name__ == "__main__":
    main()
