"""Build the Seedance reference package's images from the game's own art (no generated imagery, nothing invented):
the concept turnarounds (art/incoming/<id>/<id>_{front,side,back}.png), the painted world layers
(Art/World via world_view.py), the prologue tableaux (Art/Prologue), the clue art (Art/Clues), the brand marks
(Art/Brand) and the paper texture. Output: cinematic/seedance/refs and cinematic/seedance/plates (1920x1080 PNG).

    ~/.venvs/ochrebound/bin/python tools/cinematic/seedance_refs.py [--only NAME]
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageOps

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).parent))
from world_view import view  # noqa: E402

ART = ROOT / "unity/Ochrebound/Assets/Ochrebound/Art"
OUT = ROOT / "cinematic/seedance"
W, H = 1920, 1080


def cutout(path):
    """Concept sheet on white -> RGBA figure (white flood-filled from the border only, so whites inside stay)."""
    im = Image.open(path).convert("RGB")
    a = np.asarray(im).astype(np.int16)
    white = (a.min(axis=2) > 238)
    from scipy import ndimage
    lab, _ = ndimage.label(white)
    border = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
    bg = np.isin(lab, list(border))
    alpha = np.where(bg, 0, 255).astype(np.uint8)
    al = Image.fromarray(alpha).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.8))
    out = im.convert("RGBA"); out.putalpha(al)
    return out.crop(out.getbbox())


def paper(w=W, h=H, tone=(236, 226, 205), grain=0.5):
    """Warm paper: the game's paper texture, tinted and tiled."""
    t = Image.open(ART / "Textures/paper.png").convert("L")
    tile = Image.new("L", (w, h))
    for y in range(0, h, t.height):
        for x in range(0, w, t.width):
            tile.paste(t, (x, y))
    g = np.asarray(tile).astype(np.float32) / 255.0
    g = (g - g.mean()) * grain
    base = np.ones((h, w, 3), np.float32) * np.array(tone, np.float32)
    base *= (1 + g[..., None] * 0.35)
    return Image.fromarray(np.clip(base, 0, 255).astype(np.uint8)).convert("RGBA")


def grade(im, lift=(0, 0, 0), gain=(1, 1, 1), gamma=1.0, sat=1.0):
    a = np.asarray(im.convert("RGB")).astype(np.float32) / 255.0
    if sat != 1.0:
        l = a @ np.array([0.2126, 0.7152, 0.0722], np.float32)
        a = l[..., None] + (a - l[..., None]) * sat
    a = np.clip(a, 0, 1) ** gamma
    a = a * np.array(gain, np.float32) + np.array(lift, np.float32)
    out = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))
    if im.mode == "RGBA":
        out = out.convert("RGBA"); out.putalpha(im.getchannel("A"))
    return out


def vignette(im, strength=0.35, soft=0.9):
    w, h = im.size
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt(((x - w / 2) / (w / 2)) ** 2 + ((y - h / 2) / (h / 2)) ** 2) / 1.414
    m = 1 - strength * np.clip((d - (1 - soft)) / soft, 0, 1) ** 1.6
    a = np.asarray(im.convert("RGB")).astype(np.float32) * m[..., None]
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")


def light(im, cx, cy, r, color, amount, mode="screen"):
    """A soft pool of light (screen) or shade (multiply) centred at (cx, cy) px."""
    w, h = im.size
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    d = np.sqrt((x - cx) ** 2 + (y - cy) ** 2) / r
    m = np.clip(1 - d, 0, 1) ** 2 * amount
    a = np.asarray(im.convert("RGB")).astype(np.float32) / 255.0
    c = np.array(color, np.float32) / 255.0
    if mode == "screen":
        a = 1 - (1 - a) * (1 - c * m[..., None])
    else:
        a = a * (1 - m[..., None] * (1 - c))
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).convert("RGBA")


def grain(im, amount=4.0, seed=3):
    rng = np.random.default_rng(seed)
    a = np.asarray(im.convert("RGB")).astype(np.float32)
    n = rng.normal(0, amount, a.shape[:2]).astype(np.float32)
    n = np.asarray(Image.fromarray(np.clip(n * 8 + 128, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))).astype(np.float32) - 128
    a += n[..., None] / 8 * amount / 4
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")


def save(im, sub, name):
    p = OUT / sub / name
    im.convert("RGB").save(p, optimize=True)
    print(p.relative_to(ROOT), im.size)
    return p


def character_sheet(cid):
    """Front, side and back at full height and two large head studies (front and profile), on plain warm paper.
    No words on the sheet: text in a reference leaks into generated video."""
    src = ROOT / "art/incoming" / cid
    views = {v: cutout(src / f"{cid}_{v}.png") for v in ("front", "side", "back")}
    sheet = paper(tone=(239, 232, 216), grain=0.35)
    fh = 1010
    x = 40
    for v in ("front", "side", "back"):
        f = views[v]; s = fh / f.height
        f2 = f.resize((int(f.width * s), fh), Image.LANCZOS)
        sheet.alpha_composite(f2, (x, H - fh - 35)); x += f2.width + 30
    # head studies from the full-resolution sheets (front and side): the top ~19% of the figure
    right = x + 20
    pw = W - right - 40
    for k, v in enumerate(("front", "side")):
        f = views[v]
        hh = int(f.height * 0.2)
        ys, xs = np.where(np.asarray(f.getchannel("A"))[:hh] > 128); cx = int((xs.min() + xs.max()) / 2)
        box = (max(0, cx - int(hh * 0.66)), 0, min(f.width, cx + int(hh * 0.66)), hh)
        head = f.crop(box)
        s = min(pw / head.width, 500 / head.height)
        head = head.resize((int(head.width * s), int(head.height * s)), Image.LANCZOS)
        sheet.alpha_composite(head, (right + (pw - head.width) // 2, 30 + k * 525))
    return grain(sheet, 2.0)


def _plan_lines(d, ox, oy, w, h, ink, seed=7, width=4):
    """The bridge plan both sheets share, line for line: Hesper's arched bridge in elevation (the deck, five arches
    hung from it, the posts), a joint detail and a measured scale, drawn as a hand would (a small steady wobble)."""
    rng = np.random.default_rng(seed)

    def line(pts):
        P = []
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            n = max(2, int(np.hypot(x1 - x0, y1 - y0) / 6))
            for t in np.linspace(0, 1, n, endpoint=False):
                P.append((x0 + (x1 - x0) * t, y0 + (y1 - y0) * t))
        P.append(pts[-1])
        d.line([(ox + x * w + rng.normal(0, 0.55), oy + y * h + rng.normal(0, 0.55)) for x, y in P], fill=ink, width=width, joint="curve")

    deck = 0.30
    line([(0.06, deck), (0.94, deck)]); line([(0.06, deck + 0.025), (0.94, deck + 0.025)])
    posts = np.linspace(0.06, 0.94, 6)
    for p in posts:
        line([(p, deck - 0.06), (p, 0.62)])
    for a, b in zip(posts, posts[1:]):
        xs = np.linspace(a, b, 24)
        ys = deck + 0.03 + 0.17 * np.sin((xs - a) / (b - a) * np.pi)
        line(list(zip(xs, ys)))
    for p in posts:                                            # rails
        line([(p, deck - 0.06), (min(p + 0.176, 0.94), deck - 0.06)]) if p < 0.93 else None
    line([(0.06, 0.62), (0.94, 0.62)])
    # scale with ticks
    line([(0.10, 0.80), (0.90, 0.80)])
    for k, t in enumerate(np.linspace(0.10, 0.90, 17)):
        line([(t, 0.80), (t, 0.80 - (0.035 if k % 4 == 0 else 0.018))])
    # the joint detail (top right): a peg through two members, drawn large
    cx, cy, r = 0.80, 0.12, 0.055
    line([(cx - 0.10, cy - 0.03), (cx + 0.10, cy - 0.03)]); line([(cx - 0.10, cy + 0.03), (cx + 0.10, cy + 0.03)])
    th = np.linspace(0, 2 * np.pi, 40)
    line(list(zip(cx + 0.012 * np.cos(th) * h / w * 1.0, cy + 0.012 * np.sin(th))))
    line([(0.70, 0.17), (posts[3] + 0.005, deck - 0.005)])      # leader to the joint it details
    return posts, deck


def plan_sheet(kind, w=860, h=640):
    """kind 'checked': worn warm paper, the red warning circle on the joint, the ochre thumbprint.
    kind 'smooth': the Copyhouse's copy: the same lines on bright cold paper, nothing else."""
    if kind == "checked":
        sh = paper(w, h, tone=(233, 219, 188), grain=0.9)
        ink = (58, 40, 28)
    else:
        sh = paper(w, h, tone=(246, 246, 242), grain=0.12)
        ink = (34, 34, 38)
    d = ImageDraw.Draw(sh)
    m = 46
    posts, deck = _plan_lines(d, m, m, w - 2 * m, h - 2 * m, ink, width=4 if kind == "checked" else 3)
    if kind == "checked":
        # the warning: a red ring round the joint at the third post and a hand's short strike beside it
        jx, jy = m + posts[3] * (w - 2 * m), m + deck * (h - 2 * m)
        for k in range(3):
            d.ellipse((jx - 46 - k, jy - 40 - k, jx + 46 + k, jy + 40 + k), outline=(178, 42, 30), width=2)
        d.line([(jx + 52, jy - 58), (jx + 96, jy - 92)], fill=(178, 42, 30), width=4)
        d.line([(jx + 58, jy - 50), (jx + 104, jy - 84)], fill=(178, 42, 30), width=3)
        n = int(w * 0.137)
        tp = Image.open(ART / "Clues/thumb_large.png").convert("RGBA").resize((n, n), Image.LANCZOS).rotate(-12, expand=True, resample=Image.BICUBIC)
        for _ in range(2 if w > 1000 else 1):
            sh.alpha_composite(tp, (w - tp.width - int(w * 0.047), h - tp.height - int(h * 0.047)))
        sh = light(sh, w * 0.2, h * 0.8, w * 0.7, (120, 90, 50), 0.10, mode="multiply")   # handled, a little browned
    # a hairline edge so the sheet separates from the table
    d = ImageDraw.Draw(sh); d.rectangle((0, 0, w - 1, h - 1), outline=(150, 140, 120) if kind == "checked" else (205, 205, 205), width=2)
    return sh


def table(w=W, h=H):
    """A dark warm stall counter for the pages to lie on (painted flat, the town's wood brown)."""
    t = paper(w, h, tone=(92, 62, 40), grain=1.2)
    a = np.asarray(t.convert("RGB")).astype(np.float32)
    rng = np.random.default_rng(5)
    y = np.arange(h, dtype=np.float32)[:, None]
    streak = np.sin(y / 6.5 + np.sin(np.arange(w)[None, :] / 140.0) * 2.0) * 5 + rng.normal(0, 2, (h, w))
    for k in range(1, 5):                                      # plank seams
        a[int(h * k / 5) - 2:int(h * k / 5) + 2] *= 0.55
    a += streak[..., None] * np.array([1.0, 0.75, 0.5])
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")


def shadowed(im, off=(10, 14), blur=12, alpha=110):
    s = Image.new("RGBA", (im.width + 60, im.height + 60), (0, 0, 0, 0))
    sa = Image.new("L", im.size, alpha)
    s.paste((0, 0, 0, 255), (30 + off[0], 30 + off[1]), sa)
    s = s.filter(ImageFilter.GaussianBlur(blur))
    s.alpha_composite(im, (30, 30))
    return s


def unchecked_page_ref():
    bg = table()
    a = shadowed(plan_sheet("checked").rotate(1.2, expand=True, resample=Image.BICUBIC))
    b = shadowed(plan_sheet("smooth").rotate(-0.8, expand=True, resample=Image.BICUBIC))
    bg.alpha_composite(a, (40, (H - a.height) // 2)); bg.alpha_composite(b, (W - b.width - 40, (H - b.height) // 2))
    return grain(light(bg, W * 0.35, H * 0.3, W * 0.9, (255, 236, 200), 0.35), 2.5)


def morning(im, warm=1.0):
    """Early sun from the left, low and gold; shade a touch cooler (the Margin at first light)."""
    im = grade(im, lift=(0.012, 0.006, 0.0), gain=(1.04, 1.0, 0.94), gamma=1.03, sat=1.04)
    im = light(im, -200, -150, 2400, (255, 214, 160), 0.30 * warm)
    return light(im, W + 300, H + 200, 1700, (150, 160, 200), 0.18, mode="multiply")


def plate_market():
    """F02 start: the Paper Market's notice board at eye level, nobody in shot yet; the street runs left to right."""
    im = view(8.55, 1.95, 8.2, W)
    return grain(vignette(morning(im), 0.28), 2.5)


def plate_pillar():
    """F05 start: the Claude Code Pillar's warm door on the terrace. The logo, the two old prints and the lamp are placed
    exactly where WorldBuilder places them (door root x 76, y 4.2; logo y 6.55, 1.5 m wide; prints at +0.9/+0.99 m)."""
    cx, cy, w = 76.0, 4.95, 7.6
    im = view(cx, cy, w, W)
    s = W / w; h = w * 9 / 16
    P = lambda x, y: (int((x - cx + w / 2) * s), int(H - (y - cy + h / 2) * s))

    def put(path, x, y, width_m, rot=0.0):
        g = Image.open(path).convert("RGBA")
        g = g.resize((int(width_m * s), int(width_m * s * g.height / g.width)), Image.LANCZOS)
        if rot:
            g = g.rotate(rot, expand=True, resample=Image.BICUBIC)
        px, py = P(x, y)
        im.alpha_composite(g, (px - g.width // 2, py - g.height // 2))
    put(ART / "Brand/claude_code_logo.png", 76.0, 6.55, 1.5)
    put(ART / "Clues/thumb_large.png", 76.9, 4.95, 0.15, -8)
    put(ART / "Clues/thumb_small.png", 76.99, 4.62, 0.105, 6)
    lx, ly = P(76.0, 4.8)
    im = light(im, lx, ly, 3.2 * s, (255, 199, 122), 0.45)              # the open door's lamp: warm, tuned
    return grain(vignette(morning(im, 0.8), 0.3), 2.5)


def sunlit_margin_ref():
    """The town as the game paints it: the Paper Market and its terraces under the cliff (top) and the Pillar terrace
    (bottom). Two 1920x540 bands."""
    top = morning(view(11.0, 5.0, 24.0, W)).crop((0, 140, W, 680))
    bot = morning(view(80.0, 6.6, 24.0, W)).crop((0, 300, W, 840))
    out = Image.new("RGBA", (W, H)); out.alpha_composite(top, (0, 0)); out.alpha_composite(bot, (0, 540))
    d = ImageDraw.Draw(out); d.line([(0, 540), (W, 540)], fill=(236, 226, 205), width=6)
    return grain(out, 2.0)


def thumbprint_ref():
    """The two old ochre prints on the Claude Pillar's door frame, at insert density (the game's own clue art on the
    frame's painted stone): large and small, a little apart, one tilted each way."""
    st = Image.open(ART / "Textures/stone.png").convert("RGB")
    bg = Image.new("RGB", (W, H))
    for y in range(0, H, st.height):
        for x in range(0, W, st.width):
            bg.paste(st, (x, y))
    bg = grade(bg.convert("RGBA"), gain=(1.08, 0.98, 0.86), sat=0.8)
    # the frame: a warm pale jamb (left) meeting the door's dark wood (right)
    d = ImageDraw.Draw(bg)
    d.rectangle((1400, 0, W, H), fill=(110, 72, 44, 255))
    d.line([(1400, 0), (1400, H)], fill=(60, 40, 28, 255), width=8)
    tl = Image.open(ART / "Clues/thumb_large.png").convert("RGBA").resize((430, 430), Image.LANCZOS).rotate(-8, expand=True, resample=Image.BICUBIC)
    ts = Image.open(ART / "Clues/thumb_small.png").convert("RGBA").resize((300, 300), Image.LANCZOS).rotate(6, expand=True, resample=Image.BICUBIC)
    for _ in range(2):
        bg.alpha_composite(tl, (520, 140)); bg.alpha_composite(ts, (760, 560))
    return grain(light(bg, 1100, 300, 1500, (255, 210, 150), 0.35), 2.5)


def logos_sheet():
    """The marks already in the game (Art/Brand), unaltered, for compositing in post. Not a Seedance upload."""
    bg = paper(tone=(238, 230, 214), grain=0.3)
    items = [("claude_code_logo.png", (110, 150), 1100), ("claude_spark.png", (1390, 90), 380),
             ("openai_lockup.png", (110, 560), 900), ("openai_blossom.png", (1120, 560), 330), ("opencode_logo.png", (1570, 540), 260)]
    for f, (x, y), wpx in items:
        g = Image.open(ART / "Brand" / f).convert("RGBA")
        g = g.resize((wpx, int(wpx * g.height / g.width)), Image.LANCZOS)
        bg.alpha_composite(g, (x, y))
    return bg


CINE = ROOT / "art/build/cinematic/painted"


def _sky(top, bottom, sun=None, clouds=0.18):
    """A vertical gradient sky with the game's own cloud texture laid over it thinly."""
    y = np.linspace(0, 1, H, dtype=np.float32)[:, None, None]
    a = np.array(top, np.float32) * (1 - y) + np.array(bottom, np.float32) * y
    a = np.broadcast_to(a, (H, W, 3)).copy()
    sky = np.asarray(Image.open(ART / "World/sky.png").convert("L").resize((W, H), Image.LANCZOS)).astype(np.float32) / 255
    a += (sky - sky.mean())[..., None] * 255 * clouds
    out = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")
    if sun:
        out = light(out, sun[0], sun[1], sun[2], sun[3], sun[4])
    return out


def _copyhouse():
    b = Image.open(CINE / "ch_low_pro_t2_bg/000.png").convert("RGBA")
    m = Image.open(CINE / "ch_low_pro_t2_mid/000.png").convert("RGBA")
    out = Image.new("RGBA", m.size, (0, 0, 0, 0)); out.alpha_composite(b); out.alpha_composite(m)
    return out


def _window_mask(ch):
    """The one open shutter: the dark arch high on the hall (the darkest compact region around its known place)."""
    a = np.asarray(ch).astype(np.float32)
    lum = a[..., :3] @ np.array([0.3, 0.59, 0.11], np.float32)
    m = np.zeros(lum.shape, bool)
    x0, x1, y0, y1 = 1100, 1290, 540, 740
    sub = (lum[y0:y1, x0:x1] < 70) & (a[y0:y1, x0:x1, 3] > 200)
    m[y0:y1, x0:x1] = sub
    return Image.fromarray((m * 255).astype(np.uint8))


def plate_copyhouse_dawn():
    """F01 start: Dar an-Naskh at first light from the street far below; the one dark open shutter high on the hall."""
    sky = _sky((84, 104, 140), (238, 196, 150), sun=(-100, 1000, 1500, (255, 205, 140), 0.55), clouds=0.12)
    ch = grade(_copyhouse(), gain=(1.02, 0.97, 0.92), sat=0.95)
    ch = light(ch, 300, 900, 1700, (255, 196, 130), 0.30)                   # low sun from the left
    ch.putalpha(_copyhouse().getchannel("A"))
    # soot above the open shutter, where three years ago the fire breathed out
    sm = Image.new("L", (W, H), 0); ImageDraw.Draw(sm).polygon([(1150, 600), (1236, 600), (1214, 470), (1196, 395), (1176, 470)], fill=120)
    sm = sm.filter(ImageFilter.GaussianBlur(22))
    soot = Image.new("RGBA", (W, H), (52, 40, 34, 255)); soot.putalpha(ImageChops.multiply(sm, ch.getchannel("A")))
    ch.alpha_composite(soot)
    sky.alpha_composite(ch)
    return grain(vignette(sky, 0.30), 2.5)


def plate_copyhouse_fire():
    """F04 start (three years ago): the same frame at night, the same open shutter lit from inside by fire."""
    sky = _sky((14, 16, 30), (58, 34, 40), sun=(1190, 900, 1200, (255, 120, 50), 0.35), clouds=0.06)
    base = _copyhouse()
    ch = grade(base, gain=(0.22, 0.24, 0.36), gamma=1.2, sat=0.6)
    ch = light(ch, 1190, 1150, 900, (255, 120, 40), 0.55)                    # fire light rising from the hall below
    ch.putalpha(base.getchannel("A"))
    wm = _window_mask(base).filter(ImageFilter.MaxFilter(5))
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    d = np.clip(1 - np.sqrt((x - 1190) ** 2 + ((y - 700) * 0.8) ** 2) / 120, 0, 1)
    glow = np.stack([255 * np.ones_like(d), 120 + 120 * d, 40 + 150 * d ** 2], -1)
    gw = Image.fromarray(glow.astype(np.uint8)).convert("RGBA"); gw.putalpha(wm)
    ch.alpha_composite(gw)
    sky.alpha_composite(ch)
    sky = light(sky, 1190, 660, 420, (255, 150, 70), 0.55)                    # the light spilling out of the shutter
    rng = np.random.default_rng(11)                                          # a few burning flakes lifting from it
    d2 = ImageDraw.Draw(sky)
    for _ in range(22):
        fx = 1190 + rng.normal(0, 90); fy = 640 - abs(rng.normal(0, 260))
        r = rng.uniform(1.5, 3.5)
        d2.ellipse((fx - r, fy - r * 0.6, fx + r, fy + r * 0.6), fill=(255, int(rng.uniform(140, 210)), 90, 235))
    return grain(vignette(sky, 0.45), 3.0)


def plate_pages():
    """F03 start: the two sheets side by side on the dyer's stall counter in the market, close, under the striped
    awning's shadow; the checked plan (left: red warning, ochre print) and the Copyhouse's smooth copy (right)."""
    bg = table()
    a = plan_sheet("checked", 1180, 878).rotate(2.0, expand=True, resample=Image.BICUBIC)
    b = plan_sheet("smooth", 1180, 878).rotate(-1.4, expand=True, resample=Image.BICUBIC)
    bg.alpha_composite(shadowed(a, blur=16), (-250, 120))
    bg.alpha_composite(shadowed(b, blur=16), (920, 90))
    # the awning's red-and-white stripes as soft shadow bands across everything (the market at morning)
    y, x = np.mgrid[0:H, 0:W].astype(np.float32)
    band = (np.sin((x * 0.55 + y) / 95.0) > 0.35).astype(np.float32)
    band = np.asarray(Image.fromarray((band * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(14))).astype(np.float32) / 255
    top = np.clip(1 - y / (H * 0.55), 0, 1)
    m = band * top * 0.22
    arr = np.asarray(bg.convert("RGB")).astype(np.float32) * (1 - m[..., None] * np.array([0.6, 0.85, 0.95]))
    bg = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8)).convert("RGBA")
    bg = light(bg, 200, 700, 1800, (255, 214, 160), 0.30)
    return grain(vignette(bg, 0.32), 2.5)


def style_master():
    """The look in one sheet, no words: the painted town (gouache on paper, ink line), the Copyhouse in the same paint,
    the two travellers as drawn, and the palette as the game uses it."""
    out = paper(tone=(232, 222, 202), grain=0.35)
    m = plate_market().resize((936, 527), Image.LANCZOS)
    c = plate_copyhouse_dawn().resize((936, 527), Image.LANCZOS)
    out.alpha_composite(m, (16, 16)); out.alpha_composite(c, (968, 16))
    x = 40
    for cid in ("ishia", "kai"):
        f = cutout(ROOT / "art/incoming" / cid / f"{cid}_front.png")
        s = 500 / f.height
        f = f.resize((int(f.width * s), 500), Image.LANCZOS)
        out.alpha_composite(f, (x, 565)); x += f.width + 40
    pal = [(232, 222, 202), (200, 152, 98), (176, 120, 72), (110, 72, 44), (58, 40, 28),     # paper, ochre, clay, wood, ink
           (178, 42, 30), (214, 96, 52), (44, 74, 120), (52, 96, 98), (236, 236, 232)]       # warning red, scarf vermilion, coat indigo, tunic teal, smooth white
    d = ImageDraw.Draw(out)
    for k, col in enumerate(pal):
        cx0 = x + 30 + (k % 5) * 150; cy0 = 600 + (k // 5) * 160
        d.rectangle((cx0, cy0, cx0 + 130, cy0 + 130), fill=col + (255,), outline=(60, 45, 35, 255), width=2)
    tp = Image.open(ART / "Clues/thumb_large.png").convert("RGBA").resize((150, 150), Image.LANCZOS)
    out.alpha_composite(tp, (x + 30, 925))
    tp2 = Image.open(ART / "Clues/thumb_small.png").convert("RGBA").resize((105, 105), Image.LANCZOS)
    out.alpha_composite(tp2, (x + 200, 950))
    return grain(out, 1.8)


# ---- v2: plates built like shots, not screenshots (22 Nov, after "try again") -------------------------------------

def view_cine(cx, cy, w, fx, extra=None, loader=None):
    """world_view with a lens: each painted layer composited separately with its own focus blur and air (haze), the
    playfield sharp, the foreground soft and dark. extra(name, canvas) can draw onto a layer before it is treated."""
    sky = loader("sky", "sky.png") if loader else Image.open(ART / "World/sky.png")
    out = sky.convert("RGBA").resize((W, H), Image.LANCZOS)
    for name in ("far", "mid", "near", "play", "fore"):
        L = view(cx, cy, w, W, layers=[name], sky=False, loader=loader)
        if extra:
            extra(name, L)
        blur, haze, amt, dark = fx.get(name, (0, (0, 0, 0), 0, 0))
        if blur:
            L = L.filter(ImageFilter.GaussianBlur(blur))
        if amt or dark:
            a = np.asarray(L).astype(np.float32)
            rgb = a[..., :3] * (1 - amt) + np.array(haze, np.float32) * amt
            rgb *= (1 - dark)
            a[..., :3] = rgb
            L = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")
        out.alpha_composite(L)
    return out


AIR = (236, 214, 182)
LENS = {"far": (7, AIR, 0.50, 0), "mid": (4, AIR, 0.30, 0), "near": (1.8, AIR, 0.14, 0), "play": (0, AIR, 0, 0),
        "fore": (9, (40, 28, 20), 0.35, 0.25)}


def beams(im, origin, angle_deg, n=4, spread=900, width=(60, 160), amount=0.10, seed=2):
    """A few soft shafts of morning light through dust, from one side (screen), never a lens flare."""
    rng = np.random.default_rng(seed)
    m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m)
    ox, oy = origin; t = np.radians(angle_deg)
    for k in range(n):
        off = (k - n / 2) * spread / n + rng.normal(0, 40)
        wdt = rng.uniform(*width)
        px, py = -np.sin(t), np.cos(t)
        x0, y0 = ox + px * off, oy + py * off
        L = 2600
        d.polygon([(x0 - px * wdt / 2, y0 - py * wdt / 2), (x0 + px * wdt / 2, y0 + py * wdt / 2),
                   (x0 + px * wdt * 1.6 + np.cos(t) * L, y0 + py * wdt * 1.6 + np.sin(t) * L),
                   (x0 - px * wdt * 1.6 + np.cos(t) * L, y0 - py * wdt * 1.6 + np.sin(t) * L)], fill=int(255 * rng.uniform(0.5, 1)))
    m = np.asarray(m.filter(ImageFilter.GaussianBlur(40))).astype(np.float32) / 255 * amount
    a = np.asarray(im.convert("RGB")).astype(np.float32) / 255
    c = np.array([1.0, 0.86, 0.66], np.float32)
    a = 1 - (1 - a) * (1 - c * m[..., None])
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).convert("RGBA")


def plate_market_v2():
    im = view_cine(8.7, 1.42, 6.3, LENS)
    im = morning(im)
    im = beams(im, (-300, -200), 38, n=5, amount=0.11)
    return grain(vignette(im, 0.34), 2.5)


def plate_pillar_v2():
    cx, cy, w = 76.0, 4.95, 7.6
    s = W / w; h = w * 9 / 16
    P = lambda x, y: (int((x - cx + w / 2) * s), int(H - (y - cy + h / 2) * s))

    def marks(name, L):
        if name != "play":
            return
        def put(path, x, y, width_m, rot=0.0, alpha=1.0):
            g = Image.open(path).convert("RGBA")
            g = g.resize((int(width_m * s), int(width_m * s * g.height / g.width)), Image.LANCZOS)
            if rot:
                g = g.rotate(rot, expand=True, resample=Image.BICUBIC)
            if alpha < 1:
                g.putalpha(g.getchannel("A").point(lambda v: int(v * alpha)))
            px, py = P(x, y)
            L.alpha_composite(g, (px - g.width // 2, py - g.height // 2))
        put(ART / "Brand/claude_code_logo.png", 76.0, 6.55, 1.5)
        put(ART / "Clues/thumb_large.png", 76.9, 4.95, 0.15, -8)
        put(ART / "Clues/thumb_small.png", 76.99, 4.62, 0.105, 6)
    im = view_cine(cx, cy, w, LENS, extra=marks)
    lx, ly = P(76.0, 4.8)
    im = morning(im, 0.8)
    im = light(im, lx, ly, 3.0 * s, (255, 196, 118), 0.42)
    im = beams(im, (-300, -300), 40, n=4, amount=0.09, seed=5)
    return grain(vignette(im, 0.34), 2.5)


def _cloud_sky(top, mid, low, sun_xy, sun_rgb, cloud_lit, cloud_shade, clouds=0.75):
    """A painted sky: a three-stop gradient, the game's own clouds lit from below on the sun's side."""
    y = np.linspace(0, 1, H, dtype=np.float32)[:, None]
    x = np.linspace(0, 1, W, dtype=np.float32)[None, :]
    t = np.clip(y * 1.1 - x * 0.25 + 0.1, 0, 1)
    g = np.where(t[..., None] < 0.5, np.array(top) * (1 - t[..., None] * 2) + np.array(mid) * t[..., None] * 2,
                 np.array(mid) * (2 - t[..., None] * 2) + np.array(low) * (t[..., None] * 2 - 1)).astype(np.float32)
    sk = np.asarray(Image.open(ART / "World/sky.png").convert("RGB").resize((W, H), Image.LANCZOS)).astype(np.float32)
    cm = np.clip((sk.min(axis=2) - 175) / 60, 0, 1)                  # the white of the clouds
    cm = np.asarray(Image.fromarray((cm * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3))).astype(np.float32) / 255
    under = np.clip(cm - np.roll(cm, 18, axis=0), 0, 1)              # the side facing down, toward the low sun
    col = np.array(cloud_shade, np.float32) * (1 - under[..., None]) + np.array(cloud_lit, np.float32) * under[..., None]
    g = g * (1 - cm[..., None] * clouds) + col * cm[..., None] * clouds
    out = Image.fromarray(np.clip(g, 0, 255).astype(np.uint8)).convert("RGBA")
    return light(out, sun_xy[0], sun_xy[1], 1500, sun_rgb, 0.6)


def _cliff_lip(tone_gain, rim_rgb, rim_amt, seed=4):
    """The cliff edge the street looks up past: the far layer's own painted strata, cut along an uneven top."""
    rock = view(8, 6, 13, W, layers=["far"], sky=False)
    rock = rock.crop((W // 2, 0, W, H // 2)).resize((W * 2, H), Image.LANCZOS)
    rock = grade(rock, gain=tone_gain, sat=0.85)
    rng = np.random.default_rng(seed)
    xs = np.linspace(0, W, 40)
    top = 1012 + np.cumsum(rng.normal(0, 6, 40)); top -= (top.mean() - 1012)
    top[:10] -= np.linspace(150, 0, 10)                                  # rising a little toward the left
    poly = [(0, H)] + [(float(x), float(t)) for x, t in zip(xs, top)] + [(W, H)]
    m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).polygon(poly, fill=255)
    m = m.filter(ImageFilter.GaussianBlur(1.2))
    lip = rock.crop((0, 0, W, H)); lip.putalpha(m)
    rim = Image.new("L", (W, H), 0); ImageDraw.Draw(rim).line([(float(x), float(t)) for x, t in zip(xs, top)], fill=255, width=5)
    rim = ImageChops.multiply(rim.filter(ImageFilter.GaussianBlur(2.5)), m)
    r = Image.new("RGBA", (W, H), rim_rgb + (255,)); r.putalpha(rim.point(lambda v: int(v * rim_amt)))
    lip.alpha_composite(r)
    return lip


def _rim(alpha, side=(-1, -1), rgb=(255, 210, 150), amt=0.9, width=5):
    """A thin light rim on the building's silhouette, on the edges facing the light."""
    a = np.asarray(alpha).astype(np.float32) / 255
    sh = np.roll(np.roll(a, -side[1] * width, axis=0), -side[0] * width, axis=1)
    edge = np.clip(a - sh, 0, 1)
    e = Image.fromarray((edge * 255 * amt).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.8))
    out = Image.new("RGBA", alpha.size, rgb + (255,)); out.putalpha(ImageChops.multiply(e, alpha))
    return out


def _soot(seed=9):
    """Soot breathed up the wall from the open shutter three years ago: dry-brushed tongues, not an airbrushed blob."""
    rng = np.random.default_rng(seed)
    m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m)
    for k in range(6):
        x0 = 1160 + k * 14 + rng.normal(0, 6); y0 = 596
        hgt = rng.uniform(120, 230); lean = rng.normal(8, 10)
        d.polygon([(x0 - 14, y0), (x0 + 14, y0), (x0 + lean + 4, y0 - hgt), (x0 + lean - 4, y0 - hgt * 0.92)],
                  fill=int(rng.uniform(45, 90)))
    m = m.filter(ImageFilter.GaussianBlur(15))
    pg = Image.open(ART / "Textures/paper.png").convert("L").resize((W, H))
    pg = pg.point(lambda v: 255 if v > 118 else int(v * 1.6))        # dry brush: the paper's tooth breaks the stroke
    m = ImageChops.multiply(m, pg)
    s = Image.new("RGBA", (W, H), (44, 34, 30, 255)); s.putalpha(m)
    return s


def plate_copyhouse_dawn_v2():
    sky = _cloud_sky((60, 80, 122), (176, 156, 170), (250, 200, 146), (-120, 960), (255, 196, 128),
                     cloud_lit=(255, 206, 160), cloud_shade=(150, 146, 172))
    base = _copyhouse(); A = base.getchannel("A")
    ch = grade(base, gain=(1.0, 0.95, 0.9), sat=0.92)
    ch = light(ch, 0, 1000, 2000, (255, 190, 128), 0.34)
    ch = light(ch, W, 0, 1700, (120, 130, 170), 0.22, mode="multiply")
    ch.putalpha(A)
    ch.alpha_composite(_soot())
    sh = Image.new("RGBA", (W, H)); sh.alpha_composite(ch); sh.putalpha(ImageChops.multiply(A, ch.getchannel("A")))
    sky.alpha_composite(ch)
    sky.alpha_composite(_rim(A, (-1, -1), (255, 214, 160), 0.85))
    sky = light(sky, 300, 1080, 1300, (250, 214, 176), 0.30)          # morning air rising off the town below
    sky.alpha_composite(_cliff_lip((0.62, 0.55, 0.52), (255, 196, 130), 0.9))
    sky = beams(sky, (-400, 1200), -32, n=3, amount=0.07, seed=8)
    return grain(vignette(sky, 0.32), 2.4)


def plate_copyhouse_fire_v2():
    sky = _cloud_sky((8, 10, 22), (20, 18, 34), (52, 30, 34), (1190, 1180), (255, 110, 40),
                     cloud_lit=(70, 44, 44), cloud_shade=(22, 22, 34), clouds=0.5)
    base = _copyhouse(); A = base.getchannel("A")
    ch = grade(base, gain=(0.16, 0.17, 0.26), gamma=1.25, sat=0.55)
    ch = light(ch, 1190, 1250, 1000, (255, 110, 36), 0.65)
    ch.putalpha(A)
    # smoke from the shutter, leaning downwind: the game's cloud texture inside a widening plume
    pm = Image.new("L", (W, H), 0)
    ImageDraw.Draw(pm).polygon([(1150, 640), (1235, 640), (1560, -50), (1050, -50)], fill=200)
    pm = pm.filter(ImageFilter.GaussianBlur(60))
    tex = Image.open(ART / "World/sky.png").convert("L").resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(4))
    tex = ImageOps.autocontrast(tex).point(lambda v: int(80 + v * 0.7))
    smoke = Image.new("RGBA", (W, H), (44, 38, 42, 255)); smoke.putalpha(ImageChops.multiply(pm, tex))
    sky.alpha_composite(smoke)
    sky = light(sky, 1190, 560, 500, (255, 120, 50), 0.30)             # the smoke lit from beneath
    wm = _window_mask(base).filter(ImageFilter.MaxFilter(5))
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    dd = np.clip(1 - np.sqrt((xx - 1190) ** 2 + ((yy - 700) * 0.8) ** 2) / 120, 0, 1)
    glow = np.stack([255 * np.ones_like(dd), 110 + 130 * dd, 30 + 170 * dd ** 2], -1)
    gw = Image.fromarray(glow.astype(np.uint8)).convert("RGBA"); gw.putalpha(wm)
    ch.alpha_composite(gw)
    sky.alpha_composite(ch)
    sky.alpha_composite(_rim(A, (1, -1), (255, 130, 60), 0.6, 4))
    sky = light(sky, 1190, 680, 330, (255, 150, 70), 0.55)
    sky.alpha_composite(_cliff_lip((0.16, 0.13, 0.16), (255, 120, 50), 0.8))
    rng = np.random.default_rng(11); d2 = ImageDraw.Draw(sky)
    for _ in range(14):
        fx = 1200 + rng.normal(40, 110); fy = 600 - abs(rng.normal(0, 300))
        r = rng.uniform(1.6, 3.2)
        d2.ellipse((fx - r, fy - r * 0.6, fx + r, fy + r * 0.6), fill=(255, int(rng.uniform(150, 215)), 100, 230))
    return grain(vignette(sky, 0.5), 3.0)


def planks():
    """Poly Haven 'Weathered Planks' (CC0), painted down toward the town's gouache: flattened, warmed, softened."""
    t = Image.open(ROOT.parent / "ochrebound-refs/polyhaven/weathered_planks_diff_2k.jpg").convert("RGB")
    t = t.resize((W * 1, int(W * t.height / t.width)), Image.LANCZOS).crop((0, 0, W, H)).rotate(0)
    t = t.filter(ImageFilter.MedianFilter(5)).filter(ImageFilter.GaussianBlur(1.0))
    t = ImageOps.posterize(t, 5)
    return grade(t.convert("RGBA"), lift=(0.02, 0.0, 0.0), gain=(0.82, 0.62, 0.44), gamma=1.1, sat=0.9)


def plan_sheet_v2(kind, w, h):
    return plan_sheet(kind, w, h)


def plate_pages_v2():
    bg = planks()
    a = plan_sheet_v2("checked", 1180, 878).rotate(2.0, expand=True, resample=Image.BICUBIC)
    b = plan_sheet_v2("smooth", 1180, 878).rotate(-1.4, expand=True, resample=Image.BICUBIC)
    bg.alpha_composite(shadowed(a, blur=18, alpha=130), (-250, 120))
    bg.alpha_composite(shadowed(b, blur=18, alpha=130), (920, 90))
    # the stall awning's shadow: its scalloped valance edge across the top of the frame, light through red cloth faintly warm
    m = Image.new("L", (W, H), 0); d = ImageDraw.Draw(m)
    edge = [(0, 0), (W, 0), (W, 250)]
    for k in range(13, -1, -1):
        x = k * W / 13
        edge += [(x + W / 26, 330 - 0.06 * x), (x, 250 - 0.06 * x)]
    d.polygon(edge, fill=255)
    m = np.asarray(m.filter(ImageFilter.GaussianBlur(34))).astype(np.float32) / 255
    arr = np.asarray(bg.convert("RGB")).astype(np.float32) / 255
    arr = arr * (1 - m[..., None] * (1 - np.array([0.74, 0.62, 0.60], np.float32)))
    bg = Image.fromarray((np.clip(arr, 0, 1) * 255).astype(np.uint8)).convert("RGBA")
    bg = light(bg, 150, 760, 1700, (255, 214, 160), 0.26)
    return grain(vignette(bg, 0.38), 2.5)


def memory_room_ref():
    """The lamplit workshop of the prologue's first tableau (Art/Prologue t1: the Unfinished Atlas on its shelves, the
    desk, a checked plan with its print), graded to evening lamplight: the set of Ishia's memory in Film 03."""
    P = ART / "Prologue"
    im = Image.new("RGBA", (2400, 1350), (34, 22, 16, 255))
    for p in ("bg", "mid", "near"):
        im.alpha_composite(Image.open(P / f"t1_{p}.png").convert("RGBA"))
    im = im.crop((200, 0, 2200, 1125)).resize((W, H), Image.LANCZOS)
    im = grade(im, gain=(0.78, 0.62, 0.46), gamma=1.15, sat=1.05)
    im = light(im, 560, 560, 1100, (255, 186, 110), 0.55)
    im = light(im, W, H, 1600, (60, 40, 40), 0.35, mode="multiply")
    return grain(vignette(im, 0.45), 2.5)


# ---- v3: Meadow Light, the owner's reference look (22 Nov) ---------------------------------------------------------
# Cobalt sky, emerald meadows with small white flowers, white stone with blue-violet shadow, deep blue cliffs, high
# clear sun, one red accent. Plates read the repainted world (art/build/world/frames_meadow, paint.py --classes
# world_<layer>) through the same crop and air as tools/art/world_export.py --look meadow.

import json as _json
import importlib.util as _ilu

_spec = _ilu.spec_from_file_location("world_export", ROOT / "tools/art/world_export.py")
WE = _ilu.module_from_spec(_spec)
_argv, sys.argv = sys.argv, [sys.argv[0]]
_spec.loader.exec_module(WE)
sys.argv = _argv
MEADOW_SRC = ROOT / "art/build/world/frames_meadow"
_MARGIN = {L: _json.loads((ROOT / f"art/build/world/passes/{L}/tiles.json").read_text())["margin_px"]
           for L in ("far", "mid", "near", "play", "fore")}
_cache = {}


def meadow_loader(layer, file):
    if layer == "sky":
        if "sky" not in _cache:
            _cache["sky"] = WE.sky_meadow_image().convert("RGBA")
        return _cache["sky"]
    key = (layer, file)
    if key in _cache:
        return _cache[key]
    i = int(file.split("_")[-1].split(".")[0])
    f = MEADOW_SRC / layer / f"{i:03d}.png"
    if not f.exists():
        raise FileNotFoundError(f"meadow tile not painted yet: {f}")
    im = np.asarray(Image.open(f).convert("RGBA"), dtype=np.float64) / 255
    m = _MARGIN[layer]
    im = im[m:-m, m:-m] if m else im
    amt, col = WE.HAZE_MEADOW[layer]
    if amt:
        im[..., :3] = im[..., :3] * (1 - amt) + np.array(col) * amt
    if layer == "fore":
        im[..., :3] *= WE.FORE_SHADE
    out = Image.fromarray((np.clip(im, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    _cache[key] = out
    return out


BLUE_AIR = (178, 202, 244)
LENS_MEADOW = {"far": (6, BLUE_AIR, 0.16, 0), "mid": (3.5, BLUE_AIR, 0.07, 0), "near": (1.5, BLUE_AIR, 0.02, 0),
               "play": (0, BLUE_AIR, 0, 0), "fore": (9, (18, 44, 26), 0.30, 0.18)}


def noon(im):
    """High clear sun: a touch more saturation, white light from the upper left, cool blue shade lower right."""
    im = grade(im, gain=(1.0, 1.0, 1.02), gamma=0.98, sat=1.10)
    im = light(im, -200, -250, 2300, (255, 250, 238), 0.16)
    return light(im, W + 200, H + 200, 1700, (186, 198, 240), 0.14, mode="multiply")


def grass_lip(top=950, seed=21, night=False, blur=2.2):
    """The meadow right under a low lens: dense blades with a ragged top, emerald in the sun (deep teal at night),
    small white flowers, a little soft like the near edge of a shallow focus."""
    rng = np.random.default_rng(seed)
    big = Image.new("RGBA", (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(big)
    base = [(42, 110, 36), (58, 140, 40), (78, 164, 46), (34, 92, 34), (96, 178, 60)]
    if night:
        base = [(14, 36, 40), (18, 46, 48), (24, 56, 56), (10, 28, 34), (30, 64, 62)]
    d.rectangle((0, top + 40, W, H), fill=base[0] + (255,))
    for _ in range(4200):
        x = rng.uniform(-20, W + 20); hgt = rng.uniform(18, 80) * (1.0 if rng.random() > 0.12 else 1.5)
        y0 = rng.uniform(top + 30, H + 10); lean = rng.normal(-10, 14)
        w0 = rng.uniform(3, 7)
        c = base[rng.integers(0, len(base))]
        d.polygon([(x - w0, y0), (x + w0, y0), (x + lean, y0 - hgt)], fill=c + (255,))
    for _ in range(420):
        x = rng.uniform(0, W); y = rng.uniform(top + 10, H); r = rng.uniform(2.0, 4.5)
        col = (246, 246, 240) if rng.random() > 0.2 else (242, 226, 150)
        if night:
            col = (120, 140, 150)
        d.ellipse((x - r, y - r, x + r, y + r), fill=col + (255,))
    return big.filter(ImageFilter.GaussianBlur(blur))


def _cliff_band(top_y, night=False, left_y=930):
    """The deep blue cliff the Copyhouse stands on: the far layer's repainted rock (unhazed), deepened, with vertical
    crags lit on their left faces, a grassy crest, and its top falling away diagonally to the left (the reference's
    long diagonal)."""
    raw = lambda layer, file: (_raw_tile(layer, file))
    rock = view(8, 6, 13, W, layers=["far"], sky=False, loader=raw).crop((W // 2, 0, W, H // 2)).resize((W * 2, H), Image.LANCZOS)
    rock = rock.crop((0, 0, W, H))
    a = np.asarray(rock.convert("RGB")).astype(np.float32) / 255
    rng = np.random.default_rng(8)
    xs_ = np.arange(W, dtype=np.float32)
    crag = np.zeros(W, np.float32)
    for f, amp in ((1 / 460, 0.6), (1 / 190, 0.3), (1 / 97, 0.12)):
        crag += amp * np.sin(xs_ * f * 2 * np.pi + rng.uniform(0, 6.28))
    edge = np.clip(np.diff(np.concatenate([[0], crag])) * 60, -1, 1)          # lit where the crag turns toward the sun
    yy = np.arange(H, dtype=np.float32)[:, None]
    blot = WE.noise(H, W, 256, 31).astype(np.float32) - 0.5                  # big patches so no column runs straight down
    shade = 0.80 + 0.16 * crag[None, :] + 0.12 * edge[None, :] + 0.35 * blot - 0.0002 * (yy - top_y).clip(0)
    shade = np.asarray(Image.fromarray(np.clip(shade * 160, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6))).astype(np.float32) / 160
    a = a * shade[..., None]
    deep = np.array([0.20, 0.26, 0.50], np.float32)
    a = a * 0.55 + deep * 0.45 * (a.mean(axis=2, keepdims=True) / max(a.mean(), 1e-3))
    if night:
        a = a * np.array([0.32, 0.38, 0.58], np.float32)
    rock = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).convert("RGBA")
    xs = np.linspace(0, W, 64)
    base = np.interp(xs, [0, W * 0.55, W], [left_y, top_y, top_y - 6])
    tops = base + np.cumsum(rng.normal(0, 4, 64)) * 0.6
    poly = [(0, H)] + [(float(x), float(t)) for x, t in zip(xs, tops)] + [(W, H)]
    m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).polygon(poly, fill=255)
    band = rock.copy(); band.putalpha(m.filter(ImageFilter.GaussianBlur(1)))
    g = Image.new("L", (W, H), 0); dg = ImageDraw.Draw(g)
    dg.line([(float(x), float(t) + 6) for x, t in zip(xs, tops)], fill=255, width=18)
    for x, t in zip(np.linspace(0, W, 220), np.interp(np.linspace(0, W, 220), xs, tops)):   # grass hanging over the edge
        dg.polygon([(x - 5, t + 10), (x + 5, t + 10), (x + rng.normal(0, 3), t + 14 + abs(rng.normal(0, 12)))], fill=255)
    green = Image.new("RGBA", (W, H), ((30, 60, 50) if night else (78, 156, 48)) + (255,)); green.putalpha(ImageChops.multiply(g.filter(ImageFilter.GaussianBlur(1.2)), m.point(lambda v: 255)))
    band.alpha_composite(green)
    return band


def _raw_tile(layer, file):
    i = int(file.split("_")[-1].split(".")[0])
    im = Image.open(MEADOW_SRC / layer / f"{i:03d}.png").convert("RGBA")
    m = _MARGIN[layer]
    return im.crop((m, m, im.width - m, im.height - m)) if m else im


CH_SCALE, CH_BASE = 0.60, 600


def _copyhouse_small(scale=CH_SCALE, base_y=CH_BASE):
    ch = _copyhouse()
    A = ch.getchannel("A")
    bb = A.getbbox()
    ch = ch.resize((int(W * scale), int(H * scale)), Image.LANCZOS)
    out = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    bottom = int(bb[3] * scale)
    out.alpha_composite(ch, (int(W * (1 - scale) * 0.62), base_y - bottom))
    return out


def plate_copyhouse_day_v3():
    """F01 start: from low in the meadow, the deep blue cliff and the sealed Copyhouse on top, white against cobalt."""
    sky = meadow_loader("sky", "sky.png").resize((W, H), Image.LANCZOS)
    sky = light(sky, 300, 120, 1400, (255, 255, 250), 0.18)
    base = _copyhouse_small(); A = base.getchannel("A")
    ch = grade(base, gain=(1.02, 1.02, 1.04), sat=0.95)
    ch = light(ch, 200, 0, 1900, (255, 252, 244), 0.22)
    ch = light(ch, W, H, 1600, (150, 165, 225), 0.22, mode="multiply")
    ch.putalpha(A)
    soot = _soot()
    soot = soot.resize((int(W * CH_SCALE), int(H * CH_SCALE)), Image.LANCZOS)
    s2 = Image.new("RGBA", (W, H), (0, 0, 0, 0)); bb = _copyhouse().getchannel("A").getbbox()
    s2.alpha_composite(soot, (int(W * (1 - CH_SCALE) * 0.62), CH_BASE - int(bb[3] * CH_SCALE)))
    ch.alpha_composite(s2)
    sky.alpha_composite(ch)
    sky.alpha_composite(_rim(A, (-1, -1), (255, 255, 250), 0.7))
    sky.alpha_composite(_cliff_band(CH_BASE - 14))
    sky = light(sky, W * 0.5, 1040, 1300, (200, 220, 250), 0.22)        # a little blue air at the foot of the cliff
    sky.alpha_composite(grass_lip(1000))
    return grain(vignette(noon(sky), 0.26), 2.2)


def plate_copyhouse_night_v3():
    """F04 start (three years ago): the same frame on a quiet moonlit night, the shutter glowing, a few embers."""
    y = np.linspace(0, 1, H, dtype=np.float32)[:, None, None]
    g = np.array((10, 16, 44), np.float32) * (1 - y) + np.array((30, 44, 92), np.float32) * y
    sky = Image.fromarray(np.broadcast_to(g, (H, W, 3)).astype(np.uint8)).convert("RGBA")
    rng = np.random.default_rng(4); d = ImageDraw.Draw(sky)
    for _ in range(260):                                         # stars
        x, yy = rng.uniform(0, W), rng.uniform(0, H * 0.62); r = rng.uniform(0.6, 1.8)
        d.ellipse((x - r, yy - r, x + r, yy + r), fill=(230, 236, 255, int(rng.uniform(120, 255))))
    sky = light(sky, 260, 160, 900, (190, 205, 255), 0.30)           # moonlight from the upper left
    base = _copyhouse_small(); A = base.getchannel("A")
    ch = grade(base, gain=(0.30, 0.36, 0.58), gamma=1.15, sat=0.6)
    ch = light(ch, 200, 0, 1500, (170, 190, 255), 0.25)
    ch.putalpha(A)
    # the shutter, lit from inside (located in the scaled frame)
    wm = _window_mask(_copyhouse()).filter(ImageFilter.MaxFilter(5))
    wm = wm.resize((int(W * CH_SCALE), int(H * CH_SCALE)), Image.LANCZOS)
    w2 = Image.new("L", (W, H), 0); bb = _copyhouse().getchannel("A").getbbox()
    ox, oy = int(W * (1 - CH_SCALE) * 0.62), CH_BASE - int(bb[3] * CH_SCALE)
    w2.paste(wm, (ox, oy))
    wb = w2.getbbox(); cx, cy = (wb[0] + wb[2]) // 2, (wb[1] + wb[3]) // 2
    glow = Image.new("RGBA", (W, H), (255, 176, 92, 255)); glow.putalpha(w2)
    ch.alpha_composite(glow)
    sky.alpha_composite(ch)
    sky = light(sky, cx, cy, 300, (255, 160, 80), 0.45)
    sky.alpha_composite(_cliff_band(CH_BASE - 14, night=True))
    sky.alpha_composite(grass_lip(1000, night=True))
    d = ImageDraw.Draw(sky)
    for _ in range(9):                                           # a few embers drifting up, like fireflies
        fx = cx + rng.normal(30, 70); fy = cy - abs(rng.normal(60, 140)); r = rng.uniform(1.8, 3.0)
        d.ellipse((fx - r, fy - r, fx + r, fy + r), fill=(255, 196, 120, 230))
    return grain(vignette(sky, 0.4), 2.6)


def plate_market_v3():
    im = view_cine(8.7, 1.42, 6.3, LENS_MEADOW, loader=meadow_loader)
    return grain(vignette(noon(im), 0.26), 2.2)


def plate_pillar_v3():
    cx, cy, w = 76.0, 4.95, 7.6
    s = W / w; h = w * 9 / 16
    P = lambda x, y: (int((x - cx + w / 2) * s), int(H - (y - cy + h / 2) * s))

    def marks(name, L):
        if name != "play":
            return
        def put(path, x, y, width_m, rot=0.0):
            g = Image.open(path).convert("RGBA")
            g = g.resize((int(width_m * s), int(width_m * s * g.height / g.width)), Image.LANCZOS)
            if rot:
                g = g.rotate(rot, expand=True, resample=Image.BICUBIC)
            px, py = P(x, y)
            L.alpha_composite(g, (px - g.width // 2, py - g.height // 2))
        put(ART / "Brand/claude_code_logo.png", 76.0, 6.55, 1.5)
        put(ART / "Clues/thumb_large.png", 76.9, 4.95, 0.15, -8)
        put(ART / "Clues/thumb_small.png", 76.99, 4.62, 0.105, 6)
    im = view_cine(cx, cy, w, LENS_MEADOW, extra=marks, loader=meadow_loader)
    lx, ly = P(76.0, 4.8)
    im = noon(im)
    im = light(im, lx, ly, 2.6 * s, (255, 200, 128), 0.34)
    return grain(vignette(im, 0.28), 2.2)


def sunlit_margin_ref_v3():
    top = noon(view(11.0, 5.0, 24.0, W, loader=meadow_loader)).crop((0, 140, W, 680))
    bot = noon(view(80.0, 6.6, 24.0, W, loader=meadow_loader)).crop((0, 300, W, 840))
    out = Image.new("RGBA", (W, H)); out.alpha_composite(top, (0, 0)); out.alpha_composite(bot, (0, 540))
    ImageDraw.Draw(out).line([(0, 540), (W, 540)], fill=(240, 240, 246), width=6)
    return grain(out, 2.0)


def plate_pages_v3():
    """F03 start: as v2, in clear daylight (the awning's red-and-white shade stays: the one warm accent)."""
    im = plate_pages_v2()
    return grain(grade(im, gain=(0.98, 1.0, 1.05), sat=1.04), 1.5)


def thumbprint_ref_v3():
    im = thumbprint_ref()
    a = np.asarray(im.convert("RGB")).astype(np.float32)
    a[:, :1400] = a[:, :1400] * 0.35 + np.array([226, 226, 236], np.float32) * 0.65 * (a[:, :1400].mean(axis=2, keepdims=True) / a[:, :1400].mean())
    out = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")
    tl = Image.open(ART / "Clues/thumb_large.png").convert("RGBA").resize((430, 430), Image.LANCZOS).rotate(-8, expand=True, resample=Image.BICUBIC)
    ts = Image.open(ART / "Clues/thumb_small.png").convert("RGBA").resize((300, 300), Image.LANCZOS).rotate(6, expand=True, resample=Image.BICUBIC)
    for _ in range(2):
        out.alpha_composite(tl, (520, 140)); out.alpha_composite(ts, (760, 560))
    return grain(light(out, 1100, 300, 1500, (255, 236, 200), 0.25), 2.0)


def style_master_v3():
    out = paper(tone=(236, 236, 242), grain=0.3)
    out.alpha_composite(plate_market_v3().resize((936, 527), Image.LANCZOS), (16, 16))
    out.alpha_composite(plate_copyhouse_day_v3().resize((936, 527), Image.LANCZOS), (968, 16))
    x = 40
    for cid in ("ishia", "kai"):
        f = cutout(ROOT / "art/incoming" / cid / f"{cid}_front.png")
        sc = 500 / f.height
        f = f.resize((int(f.width * sc), 500), Image.LANCZOS)
        out.alpha_composite(f, (x, 565)); x += f.width + 40
    pal = [(28, 64, 194), (59, 111, 236), (169, 200, 246), (87, 170, 48), (44, 107, 34),        # cobalt, sky, horizon, meadow, deep grass
           (241, 240, 246), (93, 102, 144), (61, 74, 124), (217, 68, 42), (46, 58, 96)]         # white stone, lavender shade, blue cliff, accent red, coat indigo
    d = ImageDraw.Draw(out)
    for k, col in enumerate(pal):
        cx0 = x + 30 + (k % 5) * 150; cy0 = 600 + (k // 5) * 160
        d.rectangle((cx0, cy0, cx0 + 130, cy0 + 130), fill=col + (255,), outline=(40, 44, 60, 255), width=2)
    tp = Image.open(ART / "Clues/thumb_large.png").convert("RGBA").resize((150, 150), Image.LANCZOS)
    out.alpha_composite(tp, (x + 30, 925))
    tp2 = Image.open(ART / "Clues/thumb_small.png").convert("RGBA").resize((105, 105), Image.LANCZOS)
    out.alpha_composite(tp2, (x + 200, 950))
    return grain(out, 1.6)


# ---- Films 06-08 (22 Nov): two new first frames; everything else reuses the hosted references ---------------------

def plate_hillpath_ishia_v3():
    """F07 start: the meadow below the Copyhouse, closer and lower than Film 01's frame; the real Ishia (her concept
    side view, unaltered) standing in the long grass at the left third, looking up and right at the window."""
    sky = meadow_loader("sky", "sky.png").resize((W, H), Image.LANCZOS)
    sky = light(sky, 300, 120, 1400, (255, 255, 250), 0.18)
    sc, base_y = 0.46, 520
    ch_full = _copyhouse(); bb = ch_full.getchannel("A").getbbox()
    ch = grade(ch_full, gain=(1.02, 1.02, 1.04), sat=0.95)
    ch = light(ch, 200, 0, 1900, (255, 252, 244), 0.22); ch.putalpha(ch_full.getchannel("A"))
    soot = _soot(); ch.alpha_composite(soot)
    ch = ch.resize((int(W * sc), int(H * sc)), Image.LANCZOS)
    layer = Image.new("RGBA", (W, H), (0, 0, 0, 0)); layer.alpha_composite(ch, (int(W * 0.50), base_y - int(bb[3] * sc)))
    sky.alpha_composite(layer)
    sky.alpha_composite(_cliff_band(base_y - 10, left_y=820))
    sky = light(sky, W * 0.5, 1000, 1300, (200, 220, 250), 0.20)
    girl = cutout(ROOT / "art/incoming/ishia/ishia_side.png")
    hgt = 640; girl = girl.resize((int(girl.width * hgt / girl.height), hgt), Image.LANCZOS)
    girl = grade(girl, gain=(1.02, 1.0, 0.98), sat=1.02)
    shadow = Image.new("RGBA", (girl.width + 200, 60), (0, 0, 0, 0))
    ImageDraw.Draw(shadow).ellipse((60, 10, girl.width + 140, 50), fill=(20, 50, 20, 110))
    shadow = shadow.filter(ImageFilter.GaussianBlur(12))
    gx, gy = 330, 1050 - hgt
    sky.alpha_composite(shadow, (gx - 100, 1050 - 34))
    sky.alpha_composite(girl, (gx, gy))
    sky.alpha_composite(grass_lip(990, seed=33, blur=1.6))
    return grain(vignette(noon(sky), 0.26), 2.2)


def plate_pillar_stair_v3():
    """F08 start: the Pillar Stair, the big stone steps climbing right toward the terrace, white houses above."""
    im = view_cine(67.0, 2.4, 9.0, LENS_MEADOW, loader=meadow_loader)
    return grain(vignette(noon(im), 0.26), 2.2)


# ---- Films 09/10 (22 Nov): the choice films, one per sibling, one attachment each (first frame with the character) --

def _place(img, fig, x, feet_y, h):
    fig = fig.resize((int(fig.width * h / fig.height), h), Image.LANCZOS)
    sh = Image.new("RGBA", (fig.width + 160, 50), (0, 0, 0, 0))
    ImageDraw.Draw(sh).ellipse((50, 8, fig.width + 110, 42), fill=(20, 30, 50, 90))
    img.alpha_composite(sh.filter(ImageFilter.GaussianBlur(10)), (x - 80, feet_y - 28))
    img.alpha_composite(fig, (x, feet_y - h))
    return img


def plate_ishia_door_v3():
    """F09 start (Ishia chosen): Ishia, as drawn (concept side view), standing before the Claude Code Pillar's warm
    door on the terrace, facing it; the door, plaque, lamp and prints exactly as the game places them (plate F05)."""
    im = Image.open(OUT / "plates/F05_Start_ClaudePillar_Door.png").convert("RGBA")
    girl = grade(cutout(ROOT / "art/incoming/ishia/ishia_side.png"), gain=(1.02, 1.0, 0.98), sat=1.02)
    im = _place(im, girl, 560, 985, 400)
    return grain(light(im, 960, 700, 520, (255, 200, 128), 0.12), 1.4)


def plate_kai_terrace_v3():
    """F10 start (Kai chosen): from behind Kai (concept back view) on the Pillar terrace's parapet, the Copyhouse far
    off on its deep blue cliff across the meadows, cobalt sky."""
    sky = meadow_loader("sky", "sky.png").resize((W, H), Image.LANCZOS)
    sky = light(sky, 300, 120, 1400, (255, 255, 250), 0.18)
    sc, base_y = 0.34, 470
    ch_full = _copyhouse(); bb = ch_full.getchannel("A").getbbox()
    ch = grade(ch_full, gain=(1.02, 1.02, 1.04), sat=0.95); ch.putalpha(ch_full.getchannel("A")); ch.alpha_composite(_soot())
    ch = ch.resize((int(W * sc), int(H * sc)), Image.LANCZOS)
    lay = Image.new("RGBA", (W, H), (0, 0, 0, 0)); lay.alpha_composite(ch, (int(W * 0.56), base_y - int(bb[3] * sc)))
    sky.alpha_composite(lay)
    sky.alpha_composite(_cliff_band(base_y - 8, left_y=700))
    sky = light(sky, W * 0.5, 820, 1300, (200, 220, 250), 0.22)
    sky.alpha_composite(grass_lip(760, seed=41, blur=3.0))                 # the meadows between, softer with distance
    # the terrace parapet underfoot: the repainted play layer's own stone, a band across the bottom
    wall = view(76.0, 3.6, 7.6, W, layers=["play"], sky=False, loader=meadow_loader).crop((0, 600, W, 1080))
    band = Image.new("RGBA", (W, H), (0, 0, 0, 0)); band.alpha_composite(wall, (0, 860))
    sky.alpha_composite(band)
    boy = grade(cutout(ROOT / "art/incoming/kai/kai_back.png"), gain=(1.0, 1.0, 1.02), sat=1.0)
    sky = _place(sky, boy, 420, 900, 640)
    return grain(vignette(noon(sky), 0.26), 2.2)
