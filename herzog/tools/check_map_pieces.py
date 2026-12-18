"""Check HD map pieces against the original pieces: python -I check_map_pieces.py <map name>

For each piece prints how well the layout matches the original (correlation of brightness after
shrinking both to 144 px) and the average colour difference. Layout below 0.70 = the piece shows
the wrong place or things moved: redo it. Colour difference above 30 = colours drifted.
"""
import os, sys
import numpy as np
from PIL import Image

here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
m = sys.argv[1]
bad = []
for r in range(4):
    for c in range(4):
        hp = f'{here}/maps_hd/pieces/{m}/r{r}c{c}.png'
        if not os.path.exists(hp):
            print(f'r{r}c{c}: missing'); continue
        o = np.asarray(Image.open(f'{here}/maps/pieces/{m}/r{r}c{c}.png').convert('RGB').resize((144, 144), Image.BOX)).astype(float)
        h = np.asarray(Image.open(hp).convert('RGB').resize((144, 144), Image.BOX)).astype(float)
        lo, lh = o.mean(2) - o.mean(), h.mean(2) - h.mean()
        corr = (lo * lh).sum() / np.sqrt((lo * lo).sum() * (lh * lh).sum())
        dc = np.abs(o.mean((0, 1)) - h.mean((0, 1))).max()
        ok = corr >= 0.70 and dc <= 30
        if not ok:
            bad.append(f'r{r}c{c}')
        print(f'r{r}c{c}: layout {corr:5.2f}  colour diff {dc:4.1f}  {"OK" if ok else "REDO"}')
print('ALL OK' if not bad else 'REDO: ' + ' '.join(bad))
