"""pack.py [out folder] [names ...] : the finished pictures -> the files that ship (Assets/StreamingAssets/menuworld/*.paint).

One file per picture, small enough for any web host. Colour is JPEG (jpegli, 4:4:4) in strips whose edges lie on JPEG's own
8 x 8 grid, so the strips meet exactly as one picture would; what is cut out travels beside it as a grey PNG. Data (depths)
is gzip over the differences from texel to texel, exact to the bit. The browser unpacks a strip at a time on its own threads
(Plugins/WebGL/OchrePaint.jslib); the Unity editor builds its block-compressed copies from the same files
(Editor/MenuWorldBuilder.cs, Unpack), so both show the same paint.

    file:  "OPNT", length of the head (uint32), the head (JSON), then the pieces it points to.
"""
import gzip, json, os, struct, subprocess, sys, tempfile
import cv2, numpy as np

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); SRC = os.environ.get('MENUWORLD_SRC', HERE + '/out')
CJ = os.environ.get('CJPEGLI', '/mnt/d/ochrebound-tools/libjxl/v0.11.2/in/cjpegli')
LIMIT = 24 << 20                                                                                    # a web host takes 25 MiB a file


def jpeg(bgr, d):
    with tempfile.TemporaryDirectory(dir='/tmp') as t:
        a, b = t + '/a.ppm', t + '/b.jpg'; h, w = bgr.shape[:2]
        with open(a, 'wb') as f: f.write(b'P6\n%d %d\n255\n' % (w, h)); f.write(bgr[..., ::-1].tobytes())
        subprocess.run([CJ, a, b, '-d', str(d), '--chroma_subsampling=444', '-p', '2'], check=True, capture_output=True)
        return open(b, 'rb').read()


def grey(a):
    ok, b = cv2.imencode('.png', a, [cv2.IMWRITE_PNG_COMPRESSION, 9, cv2.IMWRITE_PNG_STRATEGY, cv2.IMWRITE_PNG_STRATEGY_FILTERED]); ok2, c = cv2.imencode('.png', a, [cv2.IMWRITE_PNG_COMPRESSION, 9])
    return min(b.tobytes(), c.tobytes(), key=len)


class File:
    def __init__(self, **head): self.head, self.body = dict(head), []; self.at = 0
    def put(self, b): p = [self.at, len(b)]; self.body.append(b); self.at += len(b); return p
    def save(self, path):
        h = json.dumps(self.head, separators=(',', ':')).encode(); h += b' ' * (-(8 + len(h)) % 16); data = b'OPNT' + struct.pack('<I', len(h)) + h + b''.join(self.body)
        if len(data) > LIMIT: raise SystemExit(f'{path} is {len(data)} bytes, more than a web host takes')
        open(path, 'wb').write(data); return len(data)


def strips(h, step):
    y = 0
    while y < h: n = min(step, h - y); yield y, n; y += n


def picture(layers, d, sizes, kind='2d', form='bc7', chunk=0, turn=True, lossless=False, **more):
    """layers: BGR or BGRA pictures. chunk: a page is cut into squares of this side, each with its own smaller sizes. turn: the card counts rows from the bottom."""
    h, w = layers[0].shape[:2]; f = File(w=w, h=h, sizes=sizes, layers=len(layers), kind=kind, form=form, **more, parts=[]); err = n = 0.
    for l, a in enumerate(layers):
        if turn: a = a[::-1]
        al = a[..., 3] if a.shape[2] == 4 else None
        for cy, ch in strips(h, chunk or h):
            for cx, cw in strips(w, chunk or w):
                part = dict(l=l, x=cx, y=cy, w=cw, h=ch, t=[]); step = max(8, (4 << 20) // (cw * 4) & ~7)                                                 # about 4 MB of picture at a time
                for y, k in strips(ch, step):
                    c = np.ascontiguousarray(a[cy + y:cy + y + k, cx:cx + cw, :3]); b = cv2.imencode('.png', c, [cv2.IMWRITE_PNG_COMPRESSION, 9])[1].tobytes() if lossless else jpeg(c, d); t = dict(y=y, h=k, c=f.put(b))
                    if al is not None:
                        m = np.ascontiguousarray(al[cy + y:cy + y + k, cx:cx + cw])
                        if m.min() < 255: t['a'] = f.put(grey(m))
                    e = cv2.imdecode(np.frombuffer(b, np.uint8), cv2.IMREAD_COLOR).astype(np.float32) - c; see = np.ones(c.shape[:2], bool) if al is None else m > 0; err += float((e[see] ** 2).sum()); n += see.sum() * 3; part['t'].append(t)
                f.head['parts'].append(part)
    return f, 10 * np.log10(65025 / max(err / max(n, 1), 1e-9))


def depths(path, blocks):
    """half floats: blocks = [(name, w, h, channels, layers)], one after another in the file."""
    raw = np.fromfile(path, '<u2'); f = File(kind='depth', form='r16f', parts=[]); at = 0
    for name, w, h, ch, layers in blocks:
        for l in range(layers):
            a = raw[at:at + w * h * ch].reshape(h, w, ch); at += w * h * ch; d = a.copy(); d[:, 1:] -= a[:, :-1]; d[1:, 0] -= a[:-1, 0]
            b = np.concatenate([(d >> 8).astype(np.uint8).transpose(2, 0, 1).ravel(), (d & 255).astype(np.uint8).transpose(2, 0, 1).ravel()])
            f.head['parts'].append(dict(to=name, l=l, w=w, h=h, n=ch, z=f.put(gzip.compress(b.tobytes(), 9, mtime=0))))
    assert at == raw.size, (at, raw.size); return f, 99.


def rd(n): a = cv2.imread(f'{SRC}/{n}.png', -1); assert a is not None, n; return a


def foot(s, below=1700, till=2900, wide=12):
    """The Story painting holds sky where the quay stands, for the quay is a thing of its own. So the kerb's last pixels were mixed with sky, a pale
    thread all along the foot of the wall. The kerb's own paint goes on a few pixels under the wall instead (below the horizon, where no sky is ever seen)."""
    lane = (s[..., 3] >= 250).astype(np.uint8); lane[:below] = 0; lane[:, till:] = 0; lane = cv2.erode(cv2.morphologyEx(lane, cv2.MORPH_OPEN, np.ones((1, 41), np.uint8)), np.ones((3, 3), np.uint8))      # (not the dark of the far arches, which stands up out of the kerb)
    far, name = cv2.distanceTransformWithLabels(1 - lane, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL); y, x = np.nonzero(lane); of = np.zeros(name.max() + 1, np.int64); of[name[y, x]] = np.arange(len(y))
    m = (s[..., 3] < 250) & (far <= wide); m[:below] = False; o = s.copy(); k = of[name[m]]; o[m, :3] = s[y[k], x[k], :3]; o[m, 3] = 255; return o


FULL = 3840
MADE = dict(
    # mark: the fourth channel says what stands before the sky, and cuts nothing out: the page's packer (OchrePaint.jslib) keeps the colour everywhere
    story=lambda: picture([foot(rd('story'))], .8, 7, mark=1), options=lambda: picture([rd('options')], .8, 7), sound=lambda: picture([rd('sound')], .8, 7, mark=1), films=lambda: picture([rd('films')], .8, 7),
    surfaces=lambda: picture([rd('surfaces')], .8, 10, chunk=2048, half=1), street=lambda: picture([rd('street')], .8, 10, chunk=2048, half=1), relief=lambda: picture([rd('relief')], .8, 5, chunk=2048, half=1), standing=lambda: picture([rd('standing')], .8, 4, chunk=2048, half=1),      # half: a small screen takes them at half their size
    titan=lambda: picture([rd('titan_full')], .7, 1), eyes=lambda: picture([rd('eyes')], .5, 1, form='srgb8'), east=lambda: picture([rd('east')], .9, 7), tree=lambda: picture([rd('tree')], .7, 7),
    sky=lambda: picture([rd('sky_' + n) for n in ('px', 'nx', 'py', 'ny', 'pz', 'nz')], .7, 1, kind='cube', turn=False, mark=1),
    light=lambda: picture([rd('light')], .4, 1, mark=1),
    life=lambda: picture([rd('life_' + n) for n in ('story', 'options', 'sound', 'films')], 0, 1, kind='array', form='rgba8', lossless=True),
    drift=lambda: picture([np.repeat(a[..., None], 3, -1) for a in np.fromfile(SRC + '/drift.r8', np.uint8).reshape(6, 256, 256)], 0, 1, kind='cube', form='r8', turn=False, lossless=True),
    seen=lambda: depths(SRC + '/seen.r16', [('seen', 960, 540, 1, 8), ('span', 480, 270, 2, 8)]))

if __name__ == '__main__':
    out = sys.argv[1]; os.makedirs(out, exist_ok=True); total = 0
    for n in sys.argv[2:] or MADE:
        f, db = MADE[n](); s = f.save(f'{out}/{n}.paint'); total += s; print(f'{n:9s} {s / 2**20:6.2f} MB  {db:5.1f} dB', flush=True)
    print(f'all {total / 2**20:.1f} MB')
