"""gen_gen2_water.py - where the water is on each gen2 map picture, for the 3D mode's moving water.

    python -I ps2cs/tools/gen_gen2_water.py <repo root> [check folder]

Gen2's maps are painted pictures (Resources/Ps2Gen2/field_NN.png.bytes), their water part of the
picture. A pixel is water where its colour is close to one sampled from gen2's own water (the sea,
the dungeons' pools, the ice cave's sea): blue roofs, glass and pale floors are not. Small specks
and thin lines are dropped. For each map with water it writes
field_NN_water.png.bytes: a mask at the engine's size (half gen2's), white = water, soft at the
edge (Ps2World3D.BuildField lays the moving water over the picture there, Ps2Gen2Water.shader).

With a check folder it saves each map with its water tinted red (water_NN.jpg).
"""
import io
import os
import sys

import cv2
import numpy as np
from PIL import Image

root = os.path.abspath(sys.argv[1])
check = sys.argv[2] if len(sys.argv) > 2 else None
G = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')

# real water, sampled (field, x, y, w, h in gen2 px): the sea, a dungeon's pools, the ice cave's sea
SWATCHES = [('00', 150, 150, 400, 400), ('48', 965, 1290, 40, 90), ('43', 300, 360, 70, 50),
            ('21', 100, 100, 400, 400), ('07', 115, 20, 30, 150)]   # (… and a town's canal)
CLOSE = 9.0          # Lab distance from a sampled colour (the picture blurred 5 px)
MIN_AREA = 2500      # gen2 px
# the maps with water, and on them what looks like it and is not (x, y, w, h in gen2 px; checked by eye
# 2026-12-13: elsewhere only blue building sides, wall trims and glass floors matched)
ALLOW = {'00': [(1450, 1350, 1300, 1050)],       # (the overworld's dark crater round the central city)
         '01': [], '02_1': [], '07': [], '09': [], '20': [], '21': [], '22': [],
         '36': [], '37': [], '43': [], '44': [], '45': [], '46': [], '47': [], '48': [], '49': [],
         '58': [], '59': []}


def lab(img):
    return cv2.cvtColor(cv2.GaussianBlur(img, (5, 5), 0), cv2.COLOR_RGB2LAB).astype(np.float32)


def load(name):
    with open(os.path.join(G, f'field_{name}.png.bytes'), 'rb') as f:
        return np.array(Image.open(io.BytesIO(f.read())).convert('RGB'))


centres = []
for f, x, y, w, h in SWATCHES:
    px = lab(load(f))[y:y + h, x:x + w].reshape(-1, 3)
    _, _, c = cv2.kmeans(px, 10, None, (cv2.TERM_CRITERIA_EPS + cv2.TERM_CRITERIA_MAX_ITER, 30, 0.5), 3, cv2.KMEANS_PP_CENTERS)
    centres.append(c)
centres = np.concatenate(centres)


def water_mask(img):
    L = lab(img)
    best = np.full(img.shape[:2], 1e9, np.float32)
    for c in centres:
        best = np.minimum(best, np.sqrt(((L - c) ** 2).sum(2)))
    m = (best < CLOSE).astype(np.uint8) * 255
    m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((15, 15), np.uint8))     # (thin lines off: wall trims)
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8))
    n, lab_, st, _ = cv2.connectedComponentsWithStats(m)
    keep = np.zeros(n, bool)
    for i in range(1, n):
        keep[i] = st[i, cv2.CC_STAT_AREA] >= MIN_AREA
    return keep[lab_]


names = sorted(f[6:-10] for f in os.listdir(G) if f.startswith('field_') and f.endswith('.png.bytes')
               and '_3d' not in f and '_top' not in f and '_water' not in f)
for name in names:
    out = os.path.join(G, f'field_{name}_water.png.bytes')
    if name not in ALLOW:
        if os.path.exists(out):
            os.remove(out)
        continue
    img = load(name)
    m = water_mask(img)
    for x, y, w, h in ALLOW[name]:
        m[y:y + h, x:x + w] = False
    share = m.mean()
    if share < 0.002:
        if os.path.exists(out):
            os.remove(out)
        continue
    small = cv2.resize(m.astype(np.uint8) * 255, (img.shape[1] // 2, img.shape[0] // 2), interpolation=cv2.INTER_AREA)
    small = cv2.GaussianBlur(small, (0, 0), 1.5)
    Image.fromarray(small).save(out, 'PNG', optimize=True)
    print(name, f'{100 * share:.1f}% water', flush=True)
    if check:
        os.makedirs(check, exist_ok=True)
        t = img.copy()
        t[m] = (t[m] * 0.4 + np.array([255, 0, 0]) * 0.6).astype(np.uint8)
        im = Image.fromarray(t)
        im.thumbnail((1200, 1200))
        im.save(os.path.join(check, f'water_{name}.jpg'), quality=80)
