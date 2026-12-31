"""Builds ../src/sprites.bin (all frames) and ../src/bunny.ico. Only needed when the drawing changes.
Requires: numpy, numba, scipy, pillow, skia-python, imagequant. Takes about 15 minutes."""
import io, os, struct, sys; from concurrent.futures import ProcessPoolExecutor
from bunny import *; from poses import *; from PIL import Image
D16, D8, D5 = [i * 22.5 for i in range(16)], [i * 45. for i in range(8)], [0., 45., 90., 135., 180.]
SIDE = 256
def table():
    """The order must match the Poses class in src/Sprites.cs."""
    f = {**SIT, 'eye': 0.}
    L = [(run(i / 8), D16) for i in range(8)] + [({}, D16), ({'eye': 0.}, D16)]
    L += [(scratch(t), D8) for t in (-1, 0, 1)] + [(pat(t), D8) for t in (0, .5, 1)] + [(sniff(t), D8) for t in (0, 1)] + [(stand_up(t), D8) for t in (0, 1)]
    L += [(between({}, SIT, .35), D5), (between({}, SIT, .75), D5), (SIT, D5), (f, D5), (look(1, 12), D5), (look(-1), D5)]
    L += [(wash(t), D5) for t in (-1, 0, 1)] + [(lambda c, t=t: ears(t, c), D5) for t in (0, .5, 1)]
    L += [(nibble(r, m), D5) for r in (1., .66, .33) for m in (0, 1)]
    L += [(between({}, stretch(0), .5), D5), (stretch(0), D5), (stretch(0, 0.), D5), (stretch(1, 0.), D5)]
    L += [(between({}, sleep(0), .4), D5), (between({}, sleep(0), .8), D5)] + [(sleep(s), D5) for s in (0, .5, 1)] + [(binky(i), D5) for i in range(8)]
    L += [(lambda c, t=t, s=s: flop(t, c, s), D5) for t, s in ((.3, 0), (.68, 0), (1, 0), (1, 1))]
    return [(p(c) if callable(p) else p, c) for p, ds in L for c in ds]
def png(im):
    import imagequant
    q = imagequant.quantize_pil_image(im, dithering_level=0.6, max_colors=256, min_quality=0, max_quality=100)
    b = io.BytesIO(); q.save(b, 'PNG', optimize=True); return b.getvalue()
def make(i): p, c = table()[i]; return png(draw(p, c, size=SIDE))
def head():
    im = draw({**SIT}, 78, size=512, unit=8.6, ground=1.27, elev=24.)
    return im
if __name__ == '__main__':
    n = len(table()); print(n, 'frames')
    with ProcessPoolExecutor() as ex: P = list(ex.map(make, range(n), chunksize=4))
    with open('../src/sprites.bin', 'wb') as f:
        f.write(b'BUN1' + struct.pack('<ii', n, SIDE)); o = 12 + 4 * n
        for b in P: f.write(struct.pack('<i', o)); o += len(b)
        for b in P: f.write(b)
    print(os.path.getsize('../src/sprites.bin'))
    t = head(); box = t.getbbox(); c = max(box[2] - box[0], box[3] - box[1]); x = (box[0] + box[2]) // 2; t = t.crop((x - c // 2, box[1], x - c // 2 + c, box[1] + c))
    t.save('../src/bunny.ico', sizes=[(k, k) for k in (16, 20, 24, 32, 48, 64, 128, 256)])
