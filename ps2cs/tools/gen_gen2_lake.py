"""gen_gen2_lake.py - Motavia's lake for the Gen 2 graphics mode, filled after Climatrol.

The original changes Motavia's lake when Climatrol is shut down (Ps2.Map.cs ps2_map_patch_layout,
asm loc_9258: with Event_flag_Neifirst $C735 its brown bed blocks 0x8B become water 0x89).
Gen 2 draws its Motavia once, with the bed dry (assets/gen2/maps/overworld/0075-motavia.png:
the dark floor between the lake's walls). This paints gen2's own open sea over that floor:

    unity/Assets/PhantasyStar2/Resources/Ps2Gen2/lake.png.bytes   the water, see-through elsewhere
    a 'decor lake Y X H W 53' line for field_00.txt (gen_gen2_fields.py adds it): drawn once
    flag 0x10 + 0x25 is set.

Walking is as gen2's collision has it (the bed is walled off in both states); the dam's valleys
are left as gen2 draws them (covered aqueducts, nothing to fill).

    python ps2cs/tools/gen_gen2_lake.py
"""
import os

import numpy as np
from PIL import Image

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
PIC = os.path.join(repo, 'assets', 'gen2', 'maps', 'overworld', '0075-motavia.png')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2', 'lake.png.bytes')
# where the lake lies (gen2 pixels: y0, x0, y1, x1) and a point on its floor
AREA = (1360, 1500, 2300, 2900)
SEED = (1900, 2200)
SEA = (40, 40, 296, 296)                 # open sea to take the water from (y0, x0, y1, x1)
FLAG = 0x10 + 0x25                        # Consts.FLAGS_EVENT + Event_flag_Neifirst


def floor_mask(a):
    """The lake's floor: the dark, grey pixels joined to SEED (4-way) within AREA."""
    y0, x0, y1, x1 = AREA
    sub = a[y0:y1, x0:x1].astype(int)
    bright = sub.max(axis=2)
    grey = sub.max(axis=2) - sub.min(axis=2)
    dark = (bright < 90) & (grey < 28)
    out = np.zeros(dark.shape, bool)
    sy, sx = SEED[0] - y0, SEED[1] - x0
    assert dark[sy, sx], 'the seed is not on the floor'
    todo = [(sy, sx)]
    out[sy, sx] = True
    while todo:
        y, x = todo.pop()
        for ny, nx in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
            if 0 <= ny < dark.shape[0] and 0 <= nx < dark.shape[1] and dark[ny, nx] and not out[ny, nx]:
                out[ny, nx] = True
                todo.append((ny, nx))
    # specks inside the floor (its marks and shading): filled, a few pixels at a time
    for _ in range(6):
        n = out.copy()
        n[1:-1, 1:-1] |= (out[:-2, 1:-1].astype(int) + out[2:, 1:-1] + out[1:-1, :-2] + out[1:-1, 2:]) >= 3
        out = n
    return out


def main():
    a = np.array(Image.open(PIC).convert('RGB'))
    mask = floor_mask(a)
    y0, x0, y1, x1 = AREA
    sy0, sx0, sy1, sx1 = SEA
    tile = a[sy0:sy1, sx0:sx1]
    th, tw = tile.shape[:2]
    h, w = mask.shape
    water = np.tile(tile, (h // th + 1, w // tw + 1, 1))[:h, :w]
    rgba = np.zeros((h, w, 4), np.uint8)
    rgba[..., :3] = water
    rgba[..., 3] = mask * 255
    ys, xs = np.nonzero(mask)
    by0, by1, bx0, bx1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    by0, bx0 = by0 & ~1, bx0 & ~1
    by1, bx1 = by1 + (by1 - by0) % 2, bx1 + (bx1 - bx0) % 2
    Image.fromarray(rgba[by0:by1, bx0:bx1]).save(OUT, 'PNG', optimize=True)
    line = 'decor lake %d %d %d %d %d' % ((y0 + by0) // 2, (x0 + bx0) // 2, (by1 - by0) // 2, (bx1 - bx0) // 2, FLAG)
    print(f'{mask.sum()} pixels of floor; {line}')
    return line


if __name__ == '__main__':
    main()
