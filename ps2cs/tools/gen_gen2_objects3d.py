"""gen_gen2_objects3d.py - the Gen 2 dungeons' and overworlds' objects for the 3D mode on gen2's maps.

    python -I ps2cs/tools/gen_gen2_objects3d.py <repo root> [check folder]

The objects (pines, mountains, ice pillars, pads, capsules...) were cut from gen2's dungeon and
overworld pictures and made as Tripo models (tripo/objects/gen2, tools/gen_3d_models.cjs:
Resources/Ps23D/g2o_NN_name). Each picture of the kind is searched for in every gen2 map that is not
a town (the same pixels repeat), and where found it is painted out of the ground and its model
stands. For each map with any it writes Resources/Ps2Gen2/field_NN_3d.txt and field_NN_3d.png.bytes
in the towns' format (ps2cs/tools/gen_gen2_town3d.py):

    b <model> <cx> <bottom> <width> <tall>     an object, in the engine's pixels (half gen2's)
    p <x> <y> <w> <h> <atlas y> <top w>        a patch of the picture painted out (gen2's pixels)

With a check folder it also saves each map with the objects found boxed (obj_det_NN.jpg) and the
painted-out picture (obj_clean_NN.jpg).
"""
import io
import os
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen2_fill import fill   # noqa: E402

root = os.path.abspath(sys.argv[1])
check = sys.argv[2] if len(sys.argv) > 2 else None
G = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')
M = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps23D')

# each object's picture: (field, x, y, w, h) in gen2's pixels; the model is g2o_NN_* in Ps23D
# (the object sheet's numbers; those not modelled yet, or redone, are left off)
KINDS = {
    '01': ('00', 994, 462, 124, 98), '02': ('00', 2916, 548, 88, 84), '03': ('00', 2338, 384, 94, 88),
    '04': ('00', 4164, 740, 88, 92), '05': ('00', 1120, 1632, 96, 96), '06': ('00', 3776, 1664, 96, 96),
    '09': ('03', 612, 196, 88, 84), '10': ('03', 800, 240, 32, 36), '11': ('67', 352, 96, 64, 64),
    '12': ('21', 1072, 448, 32, 64), '13': ('21', 2176, 352, 64, 96), '14': ('67', 496, 128, 64, 64),
    '16': ('100', 672, 2304, 64, 64), '18': ('72', 1376, 992, 96, 64), '19': ('72', 304, 928, 32, 64),
    '20': ('18', 2688, 1088, 32, 32), '21': ('19', 704, 320, 32, 32), '22': ('100', 1154, 352, 60, 56),
    '24': ('30', 896, 2624, 64, 64), '26': ('18', 1920, 992, 64, 48), '29': ('48', 7600, 784, 128, 128),
    '30': ('50', 100, 1860, 88, 84), '31': ('17', 576, 640, 64, 64), '34': ('63_1', 964, 1312, 56, 64),
    '40': ('72', 2432, 832, 64, 192),
    # (2026-12-13: the second set; 47's picture is a pair of dragons on a wall: one of them)
    '35': ('23', 896, 224, 128, 64), '41': ('38', 1824, 928, 256, 160), '42': ('49', 5892, 1380, 216, 84),
    '45': ('63', 1088, 1304, 192, 104), '46': ('65', 2176, 896, 128, 128), '47': ('78', 3552, 736, 128, 160),
    # (2026-12-13: the third set)
    '07': ('00', 3076, 3432, 88, 76), '08': ('02', 1728, 1952, 96, 92), '15': ('67', 416, 480, 64, 64),
    '17': ('28_1', 992, 832, 32, 64), '23': ('24', 1952, 672, 128, 128), '25': ('40', 2660, 1604, 88, 84),
    '27': ('99', 544, 2048, 32, 64), '28': ('23', 2116, 644, 88, 84), '32': ('50', 580, 388, 184, 84),
    '33': ('52', 1088, 2240, 192, 160), '36': ('23', 1952, 288, 64, 96), '37': ('40', 2564, 1604, 88, 84),
    '38': ('63', 868, 740, 88, 84), '39': ('30', 1312, 512, 128, 128), '43': ('51', 2212, 996, 88, 180),
    '44': ('58', 2144, 1952, 128, 128),
}
TOWNS = {'04', '05', '06', '07', '08', '09', '10', '11', '12'}
MATCH = 0.8          # a whole picture
COLOUR = 30          # most a found picture's mean colour may differ from the object's (0-255)
SHADOW = 0.6         # how far right of an object its painted shadow may reach, of its width


# the Motavia overworld's five town pictures, made of the towns' own building models
# (gen_gen2_town3d.py), one box (x0 y0 x1 y1, gen2's pixels) per building drawn; the trees stay drawn
TOWN_ICONS = {'00': [
    ('g2_teal_house', 1579, 1232, 1597, 1251), ('g2_teal_house', 1639, 1232, 1657, 1251),
    ('g2_cone_tower', 1591, 1255, 1607, 1290), ('g2_cone_tower', 1626, 1255, 1641, 1290),
    ('g2_ribbed_tower', 1579, 1278, 1595, 1313), ('g2_ribbed_tower', 1609, 1278, 1625, 1313),
    ('g2_ribbed_tower', 1639, 1278, 1655, 1313),
    ('g2_cone_tower', 2209, 1702, 2222, 1737), ('g2_cone_tower', 2259, 1703, 2272, 1738),
    ('g2_central_tower', 2222, 1707, 2259, 1760), ('g2_stacked_tower', 2273, 1708, 2292, 1740),
    ('g2_stacked_tower', 2189, 1732, 2209, 1771),
    ('g2_cone_tower', 2208, 1741, 2222, 1771), ('g2_cone_tower', 2256, 1741, 2270, 1771),
    ('g2_teal_house', 1769, 2033, 1786, 2053), ('g2_teal_house', 1786, 2033, 1803, 2053),
    ('g2_stacked_tower', 1782, 2062, 1803, 2097), ('g2_cone_tower', 1815, 2043, 1834, 2078),
    ('g2_ribbed_tower', 1847, 2017, 1863, 2054), ('g2_ribbed_tower', 1866, 2017, 1881, 2054),
    ('g2_ribbed_tower', 1866, 2057, 1881, 2093),
    ('g2_cone_tower', 1180, 2406, 1197, 2442), ('g2_cone_tower', 1207, 2406, 1225, 2442),
    ('g2_stacked_tower', 1192, 2438, 1212, 2470), ('g2_ribbed_tower', 1174, 2443, 1188, 2480),
    ('g2_ribbed_tower', 1216, 2443, 1231, 2480),
    ('g2_teal_house', 1166, 2482, 1183, 2501), ('g2_teal_house', 1223, 2480, 1239, 2498),
    ('g2_cone_tower', 2844, 2242, 2864, 2298), ('g2_teal_house', 2803, 2280, 2821, 2298),
    ('g2_teal_house', 2803, 2303, 2821, 2323), ('g2_stacked_tower', 2834, 2311, 2854, 2353),
    ('g2_ribbed_tower', 2797, 2320, 2812, 2356), ('g2_ribbed_tower', 2860, 2320, 2875, 2356),
    # (2026-12-14: and their trees, the towns' tree model)
    ('g2o_tr_tree', 1577, 1222, 1587, 1238), ('g2o_tr_tree', 1590, 1222, 1601, 1238), ('g2o_tr_tree', 1604, 1222, 1615, 1238),
    ('g2o_tr_tree', 1619, 1222, 1630, 1238), ('g2o_tr_tree', 1633, 1222, 1645, 1238), ('g2o_tr_tree', 1647, 1222, 1658, 1238),
    ('g2o_tr_tree', 1576, 1251, 1587, 1267), ('g2o_tr_tree', 1577, 1268, 1587, 1280), ('g2o_tr_tree', 1647, 1251, 1658, 1267),
    ('g2o_tr_tree', 1648, 1268, 1659, 1284), ('g2o_tr_tree', 1584, 1310, 1596, 1330), ('g2o_tr_tree', 1639, 1310, 1650, 1330),
    ('g2o_tr_tree', 2189, 1713, 2202, 1730), ('g2o_tr_tree', 2203, 1723, 2211, 1733), ('g2o_tr_tree', 2192, 1752, 2202, 1768),
    ('g2o_tr_tree', 2264, 1723, 2274, 1737), ('g2o_tr_tree', 2275, 1752, 2287, 1768), ('g2o_tr_tree', 1772, 2020, 1785, 2038),
    ('g2o_tr_tree', 1787, 2020, 1800, 2038), ('g2o_tr_tree', 1812, 2020, 1824, 2039), ('g2o_tr_tree', 1826, 2020, 1838, 2039),
    ('g2o_tr_tree', 1769, 2066, 1780, 2083), ('g2o_tr_tree', 1769, 2085, 1780, 2103), ('g2o_tr_tree', 1845, 2085, 1857, 2103),
    ('g2o_tr_tree', 1163, 2402, 1175, 2421), ('g2o_tr_tree', 1189, 2402, 1201, 2418), ('g2o_tr_tree', 1204, 2402, 1217, 2418),
    ('g2o_tr_tree', 1229, 2402, 1242, 2420), ('g2o_tr_tree', 1229, 2421, 1243, 2440), ('g2o_tr_tree', 1176, 2434, 1187, 2445),
    ('g2o_tr_tree', 1221, 2434, 1232, 2445), ('g2o_tr_tree', 1192, 2485, 1204, 2505), ('g2o_tr_tree', 1207, 2485, 1219, 2505),
    ('g2o_tr_tree', 2789, 2246, 2800, 2264), ('g2o_tr_tree', 2802, 2246, 2814, 2264), ('g2o_tr_tree', 2789, 2266, 2800, 2283),
    ('g2o_tr_tree', 2789, 2285, 2800, 2302), ('g2o_tr_tree', 2789, 2305, 2800, 2323), ('g2o_tr_tree', 2830, 2280, 2841, 2297),
    ('g2o_tr_tree', 2865, 2250, 2877, 2268), ('g2o_tr_tree', 2865, 2268, 2877, 2286),
]}

def load(name):
    with open(os.path.join(G, f'field_{name}.png.bytes'), 'rb') as f:
        return np.array(Image.open(io.BytesIO(f.read())).convert('RGB'))


models = {}
for f in os.listdir(M):
    if f.startswith('g2o_') and f.endswith('.glb'):
        models[f[4:6]] = f[:-4]
templates = {}
for k, (f, x, y, w, h) in KINDS.items():
    if k in models:
        templates[k] = load(f)[y:y + h, x:x + w]
print(len(templates), 'objects with models', flush=True)

names = sorted(f[6:-4] for f in os.listdir(G) if f.startswith('field_') and f.endswith('.txt') and '_3d' not in f)
names = [n for n in names if n not in TOWNS and os.path.exists(os.path.join(G, f'field_{n}.png.bytes'))]
if len(sys.argv) > 3:
    names = [n for n in names if n in sys.argv[3].split(',')]
for name in names:
    img = load(name)
    hits = []
    for k, t in templates.items():
        if t.shape[0] > img.shape[0] or t.shape[1] > img.shape[1]:
            continue
        r = cv2.matchTemplate(img, t, cv2.TM_CCOEFF_NORMED)
        tm = t.reshape(-1, 3).mean(0)
        for y, x in zip(*np.where(r > MATCH)):
            # (the match ignores colour: an ice pillar's shape on sand is no ice pillar)
            sm = img[y:y + t.shape[0], x:x + t.shape[1]].reshape(-1, 3).mean(0)
            if np.abs(sm - tm).max() > COLOUR:
                continue
            hits.append((float(r[y, x]), k, int(x), int(y), t.shape[1], t.shape[0]))
    hits.sort(reverse=True)
    found = []
    for h in hits:
        s, k, x, y, w, hh = h
        if any(abs(x - a[2]) < min(w, a[4]) * 0.6 and abs(y - a[3]) < min(hh, a[5]) * 0.6 for a in found):
            continue
        found.append(h)
    for m, x0, y0, x1, y1 in TOWN_ICONS.get(name, []):
        found.append((2.0, m, x0, y0, x1 - x0, y1 - y0))
    if not found:
        continue
    # painted out: each object's own shape (GrabCut inside its box), a little wider for its outline
    mask = np.zeros(img.shape[:2], np.uint8)
    bgr = cv2.cvtColor(img, cv2.COLOR_RGB2BGR)
    for s, k, x, y, w, hh in found:
        x0, y0 = max(0, x - 8), max(0, y - 8)
        x1, y1 = min(img.shape[1], x + w + 8), min(img.shape[0], y + hh + 8)
        sub = bgr[y0:y1, x0:x1]
        gm = np.zeros(sub.shape[:2], np.uint8)
        bm, fm = np.zeros((1, 65), np.float64), np.zeros((1, 65), np.float64)
        try:
            cv2.grabCut(sub, gm, (x - x0 + 1, y - y0 + 1, max(2, w - 2), max(2, hh - 2)), bm, fm, 5, cv2.GC_INIT_WITH_RECT)
            fg = np.where((gm == cv2.GC_FGD) | (gm == cv2.GC_PR_FGD), 255, 0).astype(np.uint8)
        except cv2.error:
            fg = np.zeros(sub.shape[:2], np.uint8)
        cs, _ = cv2.findContours(fg, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        cv2.drawContours(fg, cs, -1, 255, cv2.FILLED)
        fg = cv2.dilate(fg, np.ones((5, 5), np.uint8))
        ix, iy = int(w * 0.2), int(hh * 0.2)                 # (its middle surely the object)
        fg[y - y0 + iy:y - y0 + hh - iy, x - x0 + ix:x - x0 + w - ix] = 255
        mask[y0:y1, x0:x1] |= fg
    inside = np.zeros_like(mask)
    for s, k, x, y, w, hh in found:
        inside[max(0, y - 4):y + hh + 4, max(0, x - 4):x + w + 4] = 255
    mask &= inside
    # and the shadow gen2 painted to each object's right, touching it (the model casts its own)
    grey = cv2.GaussianBlur(cv2.cvtColor(img, cv2.COLOR_RGB2GRAY).astype(np.float32), (0, 0), 2)
    shadow = np.zeros_like(mask)
    for s, k, x, y, w, hh in found:
        zx0, zx1 = x + w // 3, min(img.shape[1], x + w + int(w * SHADOW))
        zy0, zy1 = y, min(img.shape[0], y + hh)
        z = grey[zy0:zy1, zx0:zx1]
        free = (mask[zy0:zy1, zx0:zx1] == 0)
        if free.sum() < 60:
            continue
        light = np.percentile(z[free], 75)
        dark = ((z < light * 0.7) & free).astype(np.uint8) * 255
        dark = cv2.morphologyEx(dark, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
        shadow[zy0:zy1, zx0:zx1] |= dark
    joined = cv2.dilate(mask, np.ones((7, 7), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(shadow)
    for i in range(1, n):
        piece = lab == i
        if (joined[piece] > 0).any() and st[i, cv2.CC_STAT_AREA] < 4000:
            mask[cv2.dilate(piece.astype(np.uint8), np.ones((5, 5), np.uint8)) > 0] = 255
    inside = cv2.bitwise_or(inside, mask)
    clean = fill(img, mask, inside)

    lines, patches, ay = [], [], 0
    for s, k, x, y, w, hh in sorted(found, key=lambda a: (a[3] + a[5], a[2])):
        lines.append(f'b {models.get(k, k)} {(x + w / 2) / 2:.1f} {(y + hh - 2) / 2:.1f} {w * 0.94 / 2:.1f} {(hh - 2) / 2:.1f}')
        px0, py0 = max(0, x - 4), max(0, y - 4)
        px1 = min(img.shape[1], x + w + int(w * SHADOW) + 4)
        py1 = min(img.shape[0], y + hh + 4)
        lines.append(f'p {px0} {py0} {px1 - px0} {py1 - py0} {ay} {x + w + 4 - px0}')
        patches.append(clean[py0:py1, px0:px1])
        ay += py1 - py0
    atlas = np.zeros((max(ay, 1), max(p.shape[1] for p in patches), 3), np.uint8)
    ay = 0
    for p in patches:
        atlas[ay:ay + p.shape[0], :p.shape[1]] = p
        ay += p.shape[0]
    Image.fromarray(atlas).save(os.path.join(G, f'field_{name}_3d.png.bytes'), 'PNG', optimize=True)
    with open(os.path.join(G, f'field_{name}_3d.txt'), 'w', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    kinds = {}
    for a in found:
        kinds[a[1]] = kinds.get(a[1], 0) + 1
    print(name, len(found), 'objects:', ' '.join(f'{k}x{v}' for k, v in sorted(kinds.items())), flush=True)

    if check:
        os.makedirs(check, exist_ok=True)
        im = Image.fromarray(img)
        d = ImageDraw.Draw(im)
        for s, k, x, y, w, hh in found:
            d.rectangle([x, y, x + w, y + hh], outline=(255, 0, 255), width=3)
            d.text((x + 3, y + 3), f'{k}', fill=(255, 0, 255))
        im.thumbnail((1600, 1600))
        im.save(os.path.join(check, f'obj_det_{name}.jpg'), quality=85)
        c = Image.fromarray(clean)
        c.thumbnail((1600, 1600))
        c.save(os.path.join(check, f'obj_clean_{name}.jpg'), quality=85)
