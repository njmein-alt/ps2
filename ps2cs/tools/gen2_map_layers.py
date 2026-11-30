"""gen2_map_layers.py - a generation:2 field map's objects apart from its ground, for the Gen 2
graphics mode's block sheets (gen_gen2_blocks.py).

A gen2 map is a stack of tile layers (see tools/gen2_maps.py); the last is the ground, the
ones above hold the buildings, trees and the rest, layer 0 being what is drawn over the
characters. This writes, per map:
    assets/gen2/maps/layers/NNNN-objects.png   every layer but the ground, see-through elsewhere
    assets/gen2/maps/layers/NNNN-top.png       layer 0 only (what covers the characters)

Needs MAPDATA.DAT and SLPM_625.53 from the disc (see assets/gen2/HANDOFF.md):

    python ps2cs/tools/gen2_map_layers.py MAPDATA.DAT SLPM_625.53 81 [more map numbers]
"""
import os
import struct
import sys

import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
sys.path.insert(0, os.path.join(repo, 'tools'))
import gen2_maps as G      # noqa: E402

OUT = os.path.join(repo, 'assets', 'gen2', 'maps', 'layers')


def layer(ents, sets, m, l):
    """Layer l of map m alone, as RGBA (its blend and opacity left out)."""
    d = ents[m]
    P, W, H, _ = struct.unpack_from('<4I', d, 0)
    off = 32 + 16 * P                      # P layer records (assets/gen2/HANDOFF.md)
    a = np.frombuffer(d, np.uint16, W * H, off + l * W * H * 2).reshape(H, W).astype(np.int64)
    T = G.sggg_tiles(ents[sets[l]])
    out = np.zeros((H * 32, W * 32, 4), np.float32)
    for y in range(H):
        row = a[y]
        t = T[row & 0xff].copy()
        hf, vf = (row & 0x8000) > 0, (row & 0x4000) > 0
        if hf.any():
            t[hf] = t[hf][:, :, ::-1]
        if vf.any():
            t[vf] = t[vf][:, ::-1]
        t = t.transpose(1, 0, 2, 3).reshape(32, W * 32, 4).copy()
        t[:, np.repeat((row & 0xff) == 0, 32), 3] = 0
        out[y * 32:(y + 1) * 32] = t
    return Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')


def main():
    args = [a for a in sys.argv[1:] if a != '--top-only']
    top_only = '--top-only' in sys.argv
    dat, elf = args[:2]
    want = [int(x) for x in args[2:]]
    ents = G.archive(dat)
    maps = [i for i, d in enumerate(ents) if G.is_map(d)]
    table = G.layer_table(elf, maps, ents)
    os.makedirs(OUT, exist_ok=True)
    for m in want:
        P = struct.unpack_from('<I', ents[m], 0)[0]
        objects = None
        for l in ([] if top_only else reversed(range(P - 1))):   # every layer but the last (the ground)
            im = layer(ents, table[m], m, l)
            if objects is None:
                objects = im
            else:
                objects.alpha_composite(im)
        if objects is not None:
            objects.save(os.path.join(OUT, f'{m:04d}-objects.png'), optimize=True)
        layer(ents, table[m], m, 0).save(os.path.join(OUT, f'{m:04d}-top.png'), optimize=True)
        print(f'map {m}: {P} layers')


if __name__ == '__main__':
    main()
