"""Compare a four-view set's width/length with its sprite's (seen from above).

python -I check_width.py <views folder> <sprite png>
Prints the sprite's width/length, the views' front-width / side-length, and front vs back widths.
The views should be within about 0.05 of the sprite, and front and back within 3% of each other.
"""
import os
import sys
import numpy as np
from PIL import Image


def box(p, white):
    a = np.asarray(Image.open(p).convert('RGBA')).astype(int)
    m = a[..., 3] > 0
    if white:
        m &= a[..., :3].min(2) < 240
    ys, xs = np.nonzero(m)
    return xs.max() - xs.min() + 1, ys.max() - ys.min() + 1


d, sp = sys.argv[1].rstrip('\\/'), sys.argv[2]
s = box(sp, False)
f, b = box(d + '/front.png', True), box(d + '/back.png', True)
l, r = box(d + '/left.png', True), box(d + '/right.png', True)
want, got = s[0] / s[1], f[0] / l[0]
print(f'sprite width/length {want:.2f}   views front/side {got:.2f}   '
      f'front {f[0]} back {b[0]} left {l[0]} right {r[0]} px')
ok = True
import os
if os.path.exists(d + '/top.png'):
    t = box(d + '/top.png', True); tr = t[0] / t[1]
    print(f'top view width/length {tr:.2f}   front/top width {f[0] / t[0]:.2f}, side/top length {l[0] / t[1]:.2f} '
          f'(these two should match)')
    ok = abs(tr - want) <= 0.05 and abs(f[0] / t[0] - l[0] / t[1]) <= 0.05
    # outline match: sprite silhouette scaled to top.png's box, overlap (IoU) of the two masks
    def mask(p, white):
        a = np.asarray(Image.open(p).convert('RGBA')).astype(int); m = a[..., 3] > 0
        if white:
            m &= a[..., :3].min(2) < 240
        ys, xs = np.nonzero(m); return m[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
    # shortcut check: an enlarged sprite has only a few dozen colours and big flat blocks
    ti = Image.open(d + '/top.png').convert('RGB')
    ncol = len(np.unique(np.asarray(ti).reshape(-1, 3), axis=0))
    print(f'top.png colours {ncol} (an HD render has thousands; under 1000 = enlarged sprite, redo)')
    ok = ok and ncol >= 1000
    # pixel-art check: snap top.png to the sprite's pixel grid; if blocky copies fit better than smooth
    # ones, top.png is made of sprite-sized blocks (giant pixels), not a smooth render
    sg = mask(sp, False).shape
    a = np.asarray(Image.open(d + '/top.png').convert('RGBA')).astype(int)
    fm = (a[..., 3] > 0) & (a[..., :3].min(2) < 240); ys, xs = np.nonzero(fm)
    g = Image.open(d + '/top.png').convert('L').crop((xs.min(), ys.min(), xs.max() + 1, ys.max() + 1))
    gi = np.asarray(g).astype(float); lo = g.resize((sg[1], sg[0]), Image.BOX)
    fit = np.abs(gi - np.asarray(lo.resize(g.size, Image.NEAREST))).mean() / max(
        np.abs(gi - np.asarray(lo.resize(g.size, Image.BICUBIC))).mean(), 1e-6)
    print(f'top.png pixel-grid fit {fit:.2f} (want 0.95 or more; lower = giant sprite pixels, redo smooth)')
    ok = ok and fit >= 0.95
    tm = mask(d + '/top.png', True)
    # sprite pixel steps rounded off (blur about one sprite pixel), so a smooth outline that
    # follows the sprite's overall shape passes and copying the stair steps is not needed
    sraw = mask(sp, False)
    from PIL import ImageFilter
    sm = Image.fromarray(sraw.astype(np.uint8) * 255).resize((tm.shape[1], tm.shape[0]), Image.NEAREST)
    sm = np.asarray(sm.filter(ImageFilter.GaussianBlur(tm.shape[0] / sraw.shape[0] * 0.6))) > 127
    iou = (tm & sm).sum() / (tm | sm).sum()
    print(f'top outline vs sprite outline overlap {iou:.2f} (want 0.85 or more)')
    ok = ok and iou >= 0.85
ok = ok and abs(got - want) <= 0.05 and abs(f[0] - b[0]) <= 0.03 * f[0] and abs(l[0] - r[0]) <= 0.03 * l[0]
# shortcut check: a view that is the old committed view stretched or squashed is not a new render
import subprocess
for v in ('front', 'back', 'left', 'right'):
    try:
        old = subprocess.run(['git', 'show', f'HEAD:herzog/{os.path.relpath(d, os.path.dirname(os.path.dirname(os.path.abspath(__file__)))).replace(os.sep, "/")}/{v}.png'],
                             capture_output=True, check=True, cwd=os.path.dirname(os.path.abspath(__file__))).stdout
    except Exception:
        continue
    import io
    def norm(im):
        a = np.asarray(im.convert('L')).astype(float); m = a < 240
        ys, xs = np.nonzero(m); a = a[ys.min():ys.max() + 1, xs.min():xs.max() + 1]
        a = np.asarray(Image.fromarray(a.astype(np.uint8)).resize((256, 128))).astype(float); return a - a.mean()
    a, b = norm(Image.open(io.BytesIO(old))), norm(Image.open(d + f'/{v}.png'))
    if a.std() and b.std():
        c = (a * b).sum() / np.sqrt((a * a).sum() * (b * b).sum())
        same = Image.open(io.BytesIO(old)).tobytes() == Image.open(d + f'/{v}.png').tobytes()
        if not same and c > 0.97:
            print(f'{v}.png looks like the old {v}.png stretched (match {c:.2f}): render it new')
            ok = False
print('OK' if ok else 'FIX: see the lines above')
