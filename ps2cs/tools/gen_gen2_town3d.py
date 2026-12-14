"""gen_gen2_town3d.py - the Gen 2 towns' buildings for the 3D mode on gen2's own maps.

    python -I ps2cs/tools/gen_gen2_town3d.py <repo root> [check folder]

Each Motavia and Dezolis town picture (Resources/Ps2Gen2/field_NN.png.bytes) is searched for
gen2's buildings, by matching the pictures they were cut from for the Tripo models (one picture of
each kind, the same pixels repeat through the towns). For every town it writes
Resources/Ps2Gen2/field_NN_3d.txt:

    b <model> <cx> <bottom> <width> <tall>
                                       a building: its model (Resources/Ps23D), the middle of its
                                       front and the line its front stands on, its width and how
                                       tall its picture is, in the engine's pixels (half gen2's)
    p <x> <y> <w> <h> <atlas y> <top w>
                                       a patch of the picture (gen2's pixels): where the painted
                                       building and its painted shadow were, painted out (its shape
                                       cut by GrabCut, filled from the town's own ground shifted),
                                       kept in field_NN_3d.png.bytes at <atlas y>; the top layer is
                                       cleared in its first <top w> columns (the building's box)

With a check folder it also saves each town with the buildings found boxed (det_NN.jpg) and the
painted-out picture (clean_NN.jpg).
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

# the picture of each kind: (field, x0, y0, x1, y1) in gen2's pixels, and its model
KINDS = {
    '01': (('08', 146, 356, 308, 518), 'g2_red_shop'),
    '02': (('08', 112, 576, 248, 722), 'g2_blue_shop'),
    '03': (('08', 176, 1132, 348, 1302), 'g2_blue_shop_tanks'),
    '04': (('08', 1068, 566, 1204, 722), 'g2_blue_house'),
    '05': (('04', 190, 870, 326, 1056), 'g2_clinic'),
    '06': (('08', 586, 1222, 724, 1390), 'g2_beige_house'),
    '07': (('05', 286, 122, 414, 288), 'g2_beige_ruin'),
    '08': (('04', 1188, 478, 1346, 670), 'g2_teal_house'),
    '09': (('10', 702, 122, 868, 278), 'g2_dome_house'),
    '10': (('04', 612, 8, 728, 252), 'g2_cone_tower'),
    '11': (('08', 588, 732, 722, 962), 'g2_stacked_tower'),
    '12': (('08', 442, 798, 548, 1020), 'g2_ribbed_tower'),
    '13': (('04', 740, 345, 995, 705), 'g2_central_tower'),
    '14': (('04', 596, 268, 690, 404), 'g2o_tr_tree'),          # (the round leafy tree)
}
TOWNS = ['04', '05', '06', '07', '08', '09', '10', '11', '12']
# how much of each side of a box is surely not the building (the rest is painted out whatever
# GrabCut says): the Central Tower's box holds the grass beside its legs
INSET = {'13': 0.3, '03': 0.06, '10': 0.1}
# what stands just right of a kind's picture and is part of its model (gen2's pixels): the clinic's
# two tanks
EXTEND = {'05': 48}
# a building's width over its box's (the Central Tower's legs span less than its box)
WIDE = {'13': 0.72}
MATCH = 0.6          # a whole picture
SHADOW = 0.8        # how far right of a building its painted shadow may reach, of its width
TANKS = 0.45         # a shop-with-tanks round a plain shop's match
TANKS_THEMSELVES = 0.7   # and its tanks' part of the picture
PART = 0.85          # the top part of a tower another stands in front of


def load(name, mode='RGB'):
    with open(os.path.join(G, f'field_{name}.png.bytes'), 'rb') as f:
        return np.array(Image.open(io.BytesIO(f.read())).convert(mode))


pictures = {n: load(n) for n in TOWNS}
templates = {k: pictures[f][y0:y1, x0:x1] for k, ((f, x0, y0, x1, y1), _) in KINDS.items()}


def overlap(a, b):
    """How much of the smaller of two boxes (x, y, w, h) the other covers."""
    ix = max(0, min(a[0] + a[2], b[0] + b[2]) - max(a[0], b[0]))
    iy = max(0, min(a[1] + a[3], b[1] + b[3]) - max(a[1], b[1]))
    return ix * iy / min(a[2] * a[3], b[2] * b[3])


for town in TOWNS:
    img = pictures[town]
    hits = []
    for k, t in templates.items():
        if t.shape[0] > img.shape[0] or t.shape[1] > img.shape[1]:
            continue
        r = cv2.matchTemplate(img, t, cv2.TM_CCOEFF_NORMED)
        for y, x in zip(*np.where(r > MATCH)):
            hits.append((float(r[y, x]), k, int(x), int(y), t.shape[1], t.shape[0]))
    hits.sort(reverse=True)
    found = []
    for h in hits:
        s, k, x, y, w, hh = h
        if any(abs(x - a[2]) < min(w, a[4]) * 0.5 and abs(y - a[3]) < min(hh, a[5]) * 0.5 for a in found):
            continue
        found.append(h)
    # a plain blue shop with tanks beside it: the shop-with-tanks (its picture holds the plain one's)
    t3 = templates['03']
    for j, a in enumerate(found):
        s, k, x, y, w, hh = a
        if k != '02':
            continue
        x0, y0 = max(0, x - 60), max(0, y - 60)
        win = img[y0:min(img.shape[0], y + hh + 60), x0:min(img.shape[1], x + w + 100)]
        if win.shape[0] < t3.shape[0] or win.shape[1] < t3.shape[1]:
            continue
        r = cv2.matchTemplate(win, t3, cv2.TM_CCOEFF_NORMED)
        _, m, _, (mx, my) = cv2.minMaxLoc(r)
        if m <= TANKS:
            continue
        # and the tanks themselves there (the shop's own picture is most of the match)
        tx = int(t3.shape[1] * 0.68)
        bx, by = x0 + mx + tx, y0 + my
        here = img[by:by + t3.shape[0], bx:bx + t3.shape[1] - tx]
        if here.shape[:2] != t3[:, tx:].shape[:2]:
            continue
        if cv2.matchTemplate(here, t3[:, tx:], cv2.TM_CCOEFF_NORMED)[0, 0] > TANKS_THEMSELVES:
            found[j] = (m, '03', x0 + mx, y0 + my, t3.shape[1], t3.shape[0])
    # the towers half hidden behind another: their top part alone
    for k in ('11', '12'):
        t = templates[k]
        part = t[:int(t.shape[0] * 0.4)]
        r = cv2.matchTemplate(img, part, cv2.TM_CCOEFF_NORMED)
        for y, x in sorted(zip(*np.where(r > PART)), key=lambda p: -r[p[0], p[1]]):
            box = (int(x), int(y), t.shape[1], t.shape[0])
            if any(overlap(box, (a[2], a[3], a[4], a[5])) > 0.5 and abs(a[3] - y) < 20 for a in found):
                continue
            if any(a[1] in ('11', '12') and abs(a[2] - x) < 20 and abs(a[3] - y) < 20 for a in found):
                continue
            found.append((float(r[y, x]), k, *box))

    found = [(s, k, x, y, min(img.shape[1] - x, w + EXTEND.get(k, 0)), hh) for s, k, x, y, w, hh in found]
    # painted out: each building's own shape (GrabCut inside its box: the ground round it stays),
    # a little wider for its outline
    mask = np.zeros(img.shape[:2], np.uint8)
    bgr = cv2.cvtColor(img, cv2.COLOR_RGB2BGR)
    for s, k, x, y, w, hh in found:
        x0, y0 = max(0, x - 12), max(0, y - 12)
        x1, y1 = min(img.shape[1], x + w + 12), min(img.shape[0], y + hh + 12)
        sub = bgr[y0:y1, x0:x1]
        gm = np.zeros(sub.shape[:2], np.uint8)
        bm, fm = np.zeros((1, 65), np.float64), np.zeros((1, 65), np.float64)
        cv2.grabCut(sub, gm, (x - x0 + 2, y - y0 + 2, w - 4, hh - 4), bm, fm, 5, cv2.GC_INIT_WITH_RECT)
        fg = np.where((gm == cv2.GC_FGD) | (gm == cv2.GC_PR_FGD), 255, 0).astype(np.uint8)
        # the largest piece, its holes filled
        n, lab, st, _ = cv2.connectedComponentsWithStats(fg)
        if n > 1:
            fg = np.where(lab == 1 + int(np.argmax(st[1:, cv2.CC_STAT_AREA])), 255, 0).astype(np.uint8)
        cs, _ = cv2.findContours(fg, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
        cv2.drawContours(fg, cs, -1, 255, cv2.FILLED)
        fg = cv2.dilate(fg, np.ones((7, 7), np.uint8))
        # and its middle, which GrabCut can take for ground (a tower's lower floors, as grey as the paving)
        ix = int(w * INSET.get(k, 0.12))
        fg[y - y0 + int(hh * 0.04):y - y0 + hh - int(hh * 0.03), x - x0 + ix:x - x0 + w - ix] = 255
        mask[y0:y1, x0:x1] |= fg
    inside = np.zeros_like(mask)
    for s, k, x, y, w, hh in found:
        inside[y:y + hh, x:x + w] = 255
    mask &= inside
    # and the shadow gen2 painted on the ground to each building's right (the model casts its own):
    # what is much darker than that ground's light part, touching the building
    grey = cv2.GaussianBlur(cv2.cvtColor(img, cv2.COLOR_RGB2GRAY).astype(np.float32), (0, 0), 2)
    shadow = np.zeros_like(mask)
    for s, k, x, y, w, hh in found:
        zx0, zx1 = x + w // 3, min(img.shape[1], x + w + int(w * SHADOW))
        zy0, zy1 = y, min(img.shape[0], y + hh)
        z = grey[zy0:zy1, zx0:zx1]
        free = (mask[zy0:zy1, zx0:zx1] == 0)
        if free.sum() < 100:
            continue
        light = np.percentile(z[free], 75)
        dark = ((z < light * 0.7) & free).astype(np.uint8) * 255
        dark = cv2.morphologyEx(dark, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
        shadow[zy0:zy1, zx0:zx1] |= dark
    # (only the dark pieces that touch a building)
    joined = cv2.dilate(mask, np.ones((9, 9), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats(shadow)
    for i in range(1, n):
        piece = lab == i
        if (joined[piece] > 0).any():
            mask[cv2.dilate(piece.astype(np.uint8), np.ones((7, 7), np.uint8)) > 0] = 255
    inside = cv2.bitwise_or(inside, mask)
    clean = fill(img, mask, inside)

    # the patches, stacked in one picture
    lines, patches, ay = [], [], 0
    for s, k, x, y, w, hh in sorted(found, key=lambda a: (a[3] + a[5], a[2])):
        model = KINDS[k][1]
        lines.append(f'b {model} {(x + w / 2) / 2:.1f} {(y + hh - 3) / 2:.1f} {w * WIDE.get(k, 0.94) / 2:.1f} {(hh - 3) / 2:.1f}')
        px1 = min(img.shape[1], x + w + int(w * SHADOW) + 4)
        lines.append(f'p {x} {y} {px1 - x} {hh} {ay} {w}')
        patches.append(clean[y:y + hh, x:px1])
        ay += hh
    atlas = np.zeros((max(ay, 1), max([p.shape[1] for p in patches] + [1]), 3), np.uint8)
    ay = 0
    for p in patches:
        atlas[ay:ay + p.shape[0], :p.shape[1]] = p
        ay += p.shape[0]
    Image.fromarray(atlas).save(os.path.join(G, f'field_{town}_3d.png.bytes'), 'PNG', optimize=True)
    with open(os.path.join(G, f'field_{town}_3d.txt'), 'w', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    print(town, len(found), 'buildings:', ' '.join(sorted(a[1] for a in found)), flush=True)

    if check:
        os.makedirs(check, exist_ok=True)
        im = Image.fromarray(img)
        d = ImageDraw.Draw(im)
        for s, k, x, y, w, hh in found:
            d.rectangle([x, y, x + w, y + hh], outline=(255, 0, 255), width=4)
            d.text((x + 4, y + 4), f'{k} {s:.2f}', fill=(255, 0, 255))
        im.thumbnail((1400, 1400))
        im.save(os.path.join(check, f'det_{town}.jpg'))
        c = Image.fromarray(clean)
        c.thumbnail((1400, 1400))
        c.save(os.path.join(check, f'clean_{town}.jpg'))
