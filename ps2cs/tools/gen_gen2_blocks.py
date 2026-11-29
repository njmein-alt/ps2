"""gen_gen2_blocks.py - map block sheets for the "Gen 2" graphics mode: the Mega Drive maps'
own blocks repainted with generation:2 art, so the maps keep the original's layout, walls,
doors and events but look like the remake.

Gen 2 redrew the towns on other grids (its Paseo is 53 x 38 tiles, the original's 32 x 16
blocks), so its maps cannot be laid under the game. Instead, per tileset:
  - ground: each pixel of a back-layer block that has a ground colour of the original's
    palette (grass, paving...) takes the gen2 texture of that ground, from the assembled gen2
    map (assets/gen2/maps, made by tools/gen2_maps.py);
  - objects: a front-layer object of the original (a house, a tower, a tree: a rectangle of
    blocks at a place on one map) gets a gen2 picture of the same thing, cut from the gen2
    map's object layers (assets/gen2/maps/layers, made by gen2_map_layers.py: see-through
    around them) and fitted into its blocks, standing on their bottom edge. What covers the
    characters is what gen2 draws over them (its top layer), within the original's covering
    blocks.

Reads the game's block sheets (Resources/Ps2Art/blocks_T_P.png.bytes, made by
gen_map_art.py) and layouts (Core/Data.cs); writes Resources/Ps2Gen2/blocks_T_P.png.bytes
at twice the size (1024 x 4096: blocks of 64 x 64).

    python ps2cs/tools/gen_gen2_blocks.py
"""
import os
import re
import sys

import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
sys.path.insert(0, os.path.join(repo, 'tools'))
from ps2art import decomp      # noqa: E402

Image.MAX_IMAGE_PIXELS = None
ART = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Art')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')
GEN2_MAPS = os.path.join(repo, 'assets', 'gen2', 'maps')

# ---- the engine's maps --------------------------------------------------------------------

data = open(os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Core', 'Data.cs'), encoding='utf-8').read()
_s = data.index('ps2_maps = new')
maps = []                       # (tileset, camera_max, palette)
for m in re.finditer(r'new Ps2MapInfo\(([^)]*)\)', data[_s:data.index('};', _s)]):
    v = [int(x.strip(), 0) for x in m.group(1).split(',')]
    maps.append((v[1] & 0x0F, v[2], v[6]))
_s = data.index('ps2_map_layouts = new')
layouts = [(int(a), int(b)) for a, b in re.findall(r'new Ps2MapLayout\((\d+)u, (\d+)u,', data[_s:data.index('};', _s)])]
_s = data.index('ps2_map_layout_data = new')
layout_data = bytes(int(x, 16) for x in re.findall(r'0x([0-9A-F]{2}),', data[_s:data.index('};', _s)]))


def grid(n):
    """The map's back and front block numbers, rows of blocks."""
    cm = maps[n][1]
    h, w = ((cm << 4) & 0xF00) >> 5, ((cm << 8) & 0xF00) >> 5

    def g(lay):
        lay = (list(lay) + [0] * (w * h))[:w * h]
        return np.array(lay).reshape(h, w)
    return g(decomp(layout_data[layouts[n][0]:])[0]), g(decomp(layout_data[layouts[n][1]:])[0])


# ---- the repaint of each tileset -----------------------------------------------------------
# GROUND: colour of the original (r, g, b) -> texture: (gen2 map, x, y) of a 64 x 64 patch
# OBJECTS: (map, block x, y, w, h) on the original -> (gen2 map, x, y, w, h); the picture is
# fitted into the rectangle's blocks (w x h of 64 px), aspect kept, centred, on the bottom edge;
# a third entry is a ground texture laid under it (where the original's front block hides a
# black back block).
# Each front-layer block number in the rectangle takes its piece; blocks shared between objects
# take the first one's.

PASEO = 'towns/0081-paseo.png'
GRASS = (PASEO, 296, 104)        # patches with no gen2 object on them
PAVING = (PASEO, 384, 700)

TILESETS = {
    # Motavia towns (Paseo's palette)
    (2, 5): {
        'ground': {
            **{c: GRASS for c in [(36, 182, 36), (0, 145, 0), (109, 218, 36), (0, 72, 0), (0, 36, 0), (0, 109, 0)]},
            **{c: PAVING for c in [(145, 145, 145), (72, 72, 72), (182, 182, 182), (255, 255, 255),
                                       (36, 36, 36)]},      # the original's shadows: gen2 buildings have their own
        },
        'objects': [
            ((4, 28, 1, 2, 2), (PASEO, 1204, 126, 154, 156)),     # weapon shop
            ((4, 28, 7, 2, 2), (PASEO, 1424, 410, 156, 164)),    # item shop
            ((4, 28, 12, 2, 2), (PASEO, 1360, 126, 154, 156)),   # armour shop
            ((4, 8, 2, 2, 2), (PASEO, 416, 224, 128, 190)),      # houses
            ((4, 3, 7, 2, 2), (PASEO, 318, 546, 130, 138)),
            ((4, 3, 12, 2, 2), (PASEO, 354, 872, 124, 148)),
            ((4, 22, 7, 2, 2), (PASEO, 1196, 476, 140, 180)),
            ((4, 14, 1, 1, 2), (PASEO, 612, 0, 118, 252)),       # cone tower
            ((4, 22, 3, 2, 2), (PASEO, 1214, 762, 164, 330)),     # tall building
            ((4, 7, 7, 1, 2), (PASEO, 132, 446, 124, 236)),     # tall narrow building
            ((4, 15, 6, 2, 2), (PASEO, 760, 348, 204, 334)),     # central tower
            ((4, 8, 1, 1, 1), (PASEO, 584, 270, 104, 128), GRASS),      # tree
            ((4, 24, 1, 1, 1), (PASEO, 506, 128, 42, 60), GRASS),       # bushes
            ((4, 3, 1, 1, 1), (PASEO, 320, 190, 64, 62), PAVING),        # flower bed
        ],
    },
}


def load(rel):
    return np.array(Image.open(os.path.join(GEN2_MAPS, rel)).convert('RGBA'))


def layers(rel):
    """The gen2 map's object layers and top layer (assets/gen2/maps/layers/NNNN-*.png)."""
    n = os.path.basename(rel)[:4]
    return load(f'layers/{n}-objects.png'), load(f'layers/{n}-top.png')


def tight(pic, x, y, w, h):
    """The rectangle shrunk to the opaque part of the picture inside it."""
    a = pic[y:y + h, x:x + w, 3] > 0
    if not a.any():
        return x, y, w, h
    ys, xs = np.where(a)
    return x + xs.min(), y + ys.min(), xs.max() - xs.min() + 1, ys.max() - ys.min() + 1


def fit(pic, w, h):
    """The picture fitted into w x h (aspect kept), centred across, standing on the bottom."""
    ph, pw = pic.shape[:2]
    k = min(w / pw, h / ph)
    nw, nh = max(1, round(pw * k)), max(1, round(ph * k))
    small = np.array(Image.fromarray(pic).resize((nw, nh), Image.LANCZOS))
    out = np.zeros((h, w, 4), np.uint8)
    x0, y0 = (w - nw) // 2, h - nh
    out[y0:y0 + nh, x0:x0 + nw] = small
    return out


def build(ts, pal, spec):
    src = np.array(Image.open(os.path.join(ART, f'blocks_{ts}_{pal}.png.bytes')).convert('RGBA'))
    big = src.repeat(2, 0).repeat(2, 1)              # unrepainted blocks: the original's, doubled
    pics, objs = {}, {}

    def gen2(rel):
        if rel not in pics:
            pics[rel] = load(rel)
        return pics[rel]

    def gen2_objects(rel):
        if rel not in objs:
            objs[rel] = layers(rel)
        return objs[rel]

    # ground: per pixel of the back-layer blocks (band 0), by the original's colour
    tex = {}
    for colour, (rel, x, y) in spec['ground'].items():
        tex[colour] = gen2(rel)[y:y + 64, x:x + 64]
    for b in range(256):
        by, bx = (b // 16) * 32, (b % 16) * 32
        blk = src[by:by + 32, bx:bx + 32]
        for py in range(32):
            for px in range(32):
                t = tex.get(tuple(int(v) for v in blk[py, px, :3]))
                if t is not None:
                    big[by * 2 + py * 2:by * 2 + py * 2 + 2, bx * 2 + px * 2:bx * 2 + px * 2 + 2] = \
                        t[py * 2:py * 2 + 2, px * 2:px * 2 + 2]

    # objects: front-layer pieces (band 1); the covering band (3) keeps the original's shape
    done = set()
    for obj in spec['objects']:
        (n, mx, my, mw, mh), (rel, gx, gy, gw, gh) = obj[:2]
        base = None
        if len(obj) > 2:
            brel, bx, by = obj[2]
            base = gen2(brel)[by:by + 64, bx:bx + 64]
        _, fg = grid(n)
        body, top = gen2_objects(rel)
        gx, gy, gw, gh = tight(body, gx, gy, gw, gh)
        pic = fit(body[gy:gy + gh, gx:gx + gw], mw * 64, mh * 64)
        over = fit(top[gy:gy + gh, gx:gx + gw], mw * 64, mh * 64)
        for j in range(mh):
            for i in range(mw):
                b = int(fg[my + j, mx + i])
                if b == 0 or b in done:
                    continue
                done.add(b)
                piece = pic[j * 64:(j + 1) * 64, i * 64:(i + 1) * 64]
                if base is not None:
                    under = Image.fromarray(base.copy())
                    under.alpha_composite(Image.fromarray(piece))
                    piece = np.array(under)
                ry, rx = (b // 16) * 64, (b % 16) * 64
                big[512 * 2 + ry:512 * 2 + ry + 64, rx:rx + 64] = piece
                # covering: gen2's top layer, in the blocks the original covers with at all
                covers = big[1536 * 2 + ry:1536 * 2 + ry + 64, rx:rx + 64, 3].any()
                top_piece = over[j * 64:(j + 1) * 64, i * 64:(i + 1) * 64]
                big[1536 * 2 + ry:1536 * 2 + ry + 64, rx:rx + 64] = top_piece if covers else 0
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray(big).save(os.path.join(OUT, f'blocks_{ts}_{pal}.png.bytes'), 'PNG', optimize=True)
    print(f'blocks_{ts}_{pal}: {len(spec["ground"])} ground colours, {len(done)} object blocks')
    return big


def preview(n, big, path):
    """The whole map drawn from the repainted sheet (for checking)."""
    bg, fg = grid(n)
    h, w = bg.shape
    out = np.zeros((h * 64, w * 64, 4), np.uint8)
    for y in range(h):
        for x in range(w):
            for band, ids in ((0, bg), (1, fg)):
                b = int(ids[y, x])
                t = big[band * 1024 + (b // 16) * 64:band * 1024 + (b // 16) * 64 + 64, (b % 16) * 64:(b % 16) * 64 + 64]
                a = t[..., 3:] > 0
                out[y * 64:y * 64 + 64, x * 64:x * 64 + 64] = np.where(a, t, out[y * 64:y * 64 + 64, x * 64:x * 64 + 64])
    Image.fromarray(out).save(path)


def main():
    for (ts, pal), spec in TILESETS.items():
        big = build(ts, pal, spec)
        if len(sys.argv) > 1:
            for n, (t, _, p) in enumerate(maps):
                if (t, p) == (ts, pal):
                    preview(n, big, os.path.join(sys.argv[1], f'gen2_map_{n:02X}.png'))


if __name__ == '__main__':
    main()
