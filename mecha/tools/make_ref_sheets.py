"""Combine each vehicle's reference images into 2 files, so an image generator call needs few files.

python -I make_ref_sheets.py
Writes refs_sheets/<vehicle>_red/ sprite_top.png (the straight-down sprite, big) and style.png
(the four old HD views). The other sprite images are the same vehicle turned, so they are left out. Sprites are enlarged smoothly, so their
pixel steps do not read as part of the shape.
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFont

here = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
VEH = {'commander/02_commander_jet': 'frame48', 'units/05_fwa_motorcycle': 'heading0',
       'units/06_amr51d_armored_car': 'heading0', 'units/07_tax52_tank': 'heading0',
       'units/08_sam42': 'heading0', 'units/09_st57u_boat': 'heading0',
       'units/10_supply_truck': 'heading0', 'units/11_gmr34a_cannon': 'heading0'}
font = ImageFont.load_default(28)


def native(p):
    """undo the nearest-neighbour enlargement the saved sprite already has"""
    im = Image.open(p).convert('RGBA'); a = np.asarray(im)
    for k in (8, 6, 4, 3, 2):
        if a.shape[0] % k == 0 and a.shape[1] % k == 0 and (np.kron(a[::k, ::k], np.ones((k, k, 1), a.dtype)) == a).all():
            return Image.fromarray(a[::k, ::k])
    return im


def smooth(im, size):
    im = im.crop(im.getbbox()); s = min(size / im.width, size / im.height)
    # premultiplied, so the outline does not pick up a dark fringe
    big = im.convert('RGBa').resize((round(im.width * s), round(im.height * s)), Image.BICUBIC).convert('RGBA')
    out = Image.new('RGB', (size, size), 'white')
    out.paste(big, ((size - big.width) // 2, (size - big.height) // 2), big); return out


def grid(tiles, names, size, cols):
    rows = -(-len(tiles) // cols); S = Image.new('RGB', (cols * (size + 40), rows * (size + 80)), 'white')
    d = ImageDraw.Draw(S)
    for i, (t, n) in enumerate(zip(tiles, names)):
        x, y = i % cols * (size + 40) + 20, i // cols * (size + 80) + 10
        d.text((x, y), n, fill='black', font=font); S.paste(t, (x, y + 50))
    return S


for v, top in VEH.items():
    src, name = f'{here}/refs/{v}_red', os.path.basename(v) + '_red'
    out = f'{here}/refs_sheets/{name}'; os.makedirs(out, exist_ok=True)
    smooth(native(f'{src}/{top}.png'), 1400).save(f'{out}/sprite_top.png')
    tiles = []
    for f in ('front', 'left', 'right', 'back'):
        im = Image.open(f'{here}/refs_style/{name}/{f}.png').convert('RGB'); im.thumbnail((1000, 1000), Image.LANCZOS)
        t = Image.new('RGB', (1000, 1000), 'white'); t.paste(im, ((1000 - im.width) // 2, (1000 - im.height) // 2)); tiles.append(t)
    grid(tiles, ['OLD VIEW ' + f for f in ('front', 'left', 'right', 'back')], 1000, 2).save(f'{out}/style.png')
    print(name, native(f'{src}/{top}.png').size)
