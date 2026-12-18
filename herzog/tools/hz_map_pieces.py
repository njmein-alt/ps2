"""Cut the 8 decoded maps into overlapping pieces for an HD repaint, and stitch repainted pieces back.

cut:    python -I hz_map_pieces.py cut    <herzog/maps> <herzog/maps/pieces>
stitch: python -I hz_map_pieces.py stitch <herzog/maps_hd/pieces> <herzog/maps_hd>

Each map is 2048 x 2048 (64 x 64 blocks of 32 px). It is cut into a 4 x 4 grid of 512 px cells;
each piece is its cell plus OV px of the neighbours on every side (filled with edge pixels at the
map border), so 576 x 576. The repaint is 4x: 2304 x 2304. Stitch blends the overlaps linearly.
"""
import os, sys, glob
from PIL import Image
import numpy as np

CELL, OV, N, UP = 512, 32, 4, 4


def cut(src, out):
    for p in sorted(glob.glob(os.path.join(src, 'map*.png'))):
        name = os.path.splitext(os.path.basename(p))[0]
        a = np.asarray(Image.open(p).convert('RGB'))
        a = np.pad(a, ((OV, OV), (OV, OV), (0, 0)), mode='edge')
        d = os.path.join(out, name); os.makedirs(d, exist_ok=True)
        for r in range(N):
            for c in range(N):
                y, x = r * CELL, c * CELL
                Image.fromarray(a[y:y + CELL + 2 * OV, x:x + CELL + 2 * OV]).save(
                    os.path.join(d, f'r{r}c{c}.png'))
        print(name)


def stitch(src, out):
    os.makedirs(out, exist_ok=True)
    C, O = CELL * UP, OV * UP
    P = C + 2 * O
    ramp = np.ones(P, np.float32)
    ramp[:2 * O] = np.linspace(0, 1, 2 * O, dtype=np.float32)
    ramp[-2 * O:] = ramp[:2 * O][::-1]
    w = np.outer(ramp, ramp)[..., None]
    for d in sorted(glob.glob(os.path.join(src, 'map*'))):
        name = os.path.basename(d)
        acc = np.zeros((N * C + 2 * O,) * 2 + (3,), np.float32)
        wt = np.zeros(acc.shape[:2] + (1,), np.float32)
        missing = []
        for r in range(N):
            for c in range(N):
                f = os.path.join(d, f'r{r}c{c}.png')
                if not os.path.exists(f):
                    missing.append(f'r{r}c{c}'); continue
                im = np.asarray(Image.open(f).convert('RGB').resize((P, P), Image.LANCZOS), np.float32)
                y, x = r * C, c * C
                acc[y:y + P, x:x + P] += im * w; wt[y:y + P, x:x + P] += w
        if missing:
            print(name, 'missing', ' '.join(missing)); continue
        img = (acc / np.maximum(wt, 1e-6))[O:-O, O:-O]
        Image.fromarray(np.clip(img + 0.5, 0, 255).astype(np.uint8)).save(os.path.join(out, name + '.png'))
        print(name, 'ok')


if __name__ == '__main__':
    {'cut': cut, 'stitch': stitch}[sys.argv[1]](sys.argv[2], sys.argv[3])
