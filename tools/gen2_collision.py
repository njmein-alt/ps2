#!/usr/bin/env python3
"""Extract collision data from Phantasy Star generation:2 (PS2, SLPM-62553) field maps.

Usage: python3 gen2_collision.py MAPDATA.DAT OUT_DIR [map numbers...]

For each map it writes OUT_DIR/NNNN.png, a 1-bit image at 32 px per tile where
white = solid for a character on foot, and OUT_DIR/objects.json with every map's
NPC records and trigger rectangles.

How the game does collision (read from the executable, addresses are in SLPM_625.53)
------------------------------------------------------------------------------------
Data
  - After a map's tile planes come: u32 NPC count + 28-byte NPC records, the
    collision plane (W*H u16, one cell per 32x32 tile), then u32 trigger count +
    12-byte trigger records (u32 id, u16 x, y, w, h in pixels).
  - Only the low byte of a collision cell is used. It picks a 32x32 shape in
    MAPDATA entry 112, a 512x512 sheet of 16x16 shapes (full block, half blocks,
    slopes, circles...). At start-up (0x1006c0) the sheet is packed into a 1-bit
    bitmap: bit set where the pixel's palette index is not 0.
  - Cell 0 is fully free. Flip bits are not used for collision.

Point test (0x112a78 / 0x112c30)
  cell = plane[(y // 32) * W + x // 32] & 0xff
  solid = cell != 0 and sheet[(cell >> 4) * 32 + y % 32][(cell & 15) * 32 + x % 32]
  So collision is per pixel, not per tile.

Walking (0x115100, called from the field movement code at 0x10cb..)
  - x and y are moved separately, x first. Positions are floats.
  - The character is a 28x28 box. Moving along an axis tests three points on the
    leading edge: 14 px ahead of the new position, at -14, 0 and +14 px across.
  - If any point is blocked the step shrinks by 1 px and is retried until it is 0.
  - Corner sliding: if a step is fully blocked, the code probes 16..23 px to either
    side of the leading edge; if one side is free it nudges the character 4 px
    that way so they slide round the corner.
  - Outside the map counts as solid, except on the two overworlds, which wrap.

Other blockers (0x115520)
  - NPCs and objects: a 31x31 box around each one (some object types use a
    51x39 box shifted up). Returns 2 instead of 1 so callers can tell.
  - A trigger rectangle with id 50 makes solid pixels inside it passable while a
    game flag is set (not traced further; probably doors that open).

Jet scooter (0x115348 / 0x116818, movement code at 0x10d5e0)
  - Uses a separate grid, MAPDATA entry 309 (180x120 u16, Motavia only), with the
    same shape sheet but the opposite rule: it may only move where the bit is SET
    (water). Its box is 32x32 and its corner probe is 20 px ahead.
"""
import struct, sys, os, json
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gen2_maps import archive, is_map

def shape_sheet(ents):
    d = ents[112]; w, h = struct.unpack_from('<HH', d, 8)
    pix = np.frombuffer(d, np.uint8, w*h, 0x410).reshape(h, w)
    return (pix != 0).reshape(16, 32, 16, 32).transpose(0, 2, 1, 3).reshape(256, 32, 32)

def parse(d):
    P, W, H, _ = struct.unpack_from('<4I', d, 0)
    p = 32 + 16*P + P*W*H*2
    n, = struct.unpack_from('<I', d, p)
    npcs = []
    for i in range(n):
        typ, x, y, a, ev, _z, pal = struct.unpack_from('<IIIHH8sI', d, p+4+28*i)
        npcs.append(dict(type=typ, x=x, y=y, a=a, event=ev, palette=pal))
    c = p + 4 + 28*n
    grid = np.frombuffer(d, np.uint16, W*H, c).reshape(H, W)
    t = c + W*H*2; nt, = struct.unpack_from('<I', d, t)
    trig = [dict(zip(('id', 'x', 'y', 'w', 'h'), struct.unpack_from('<IHHHH', d, t+4+12*i))) for i in range(nt)]
    return W, H, grid, npcs, trig

def solid_mask(grid, sheet):
    H, W = grid.shape
    return sheet[grid & 0xff].transpose(0, 2, 1, 3).reshape(H*32, W*32)

def is_solid(grid, sheet, x, y):
    """The game's point test for a character on foot."""
    H, W = grid.shape
    if not (0 <= x < W*32 and 0 <= y < H*32): return True
    cell = int(grid[y >> 5, x >> 5]) & 0xff
    return cell != 0 and bool(sheet[cell][y & 31, x & 31])

if __name__ == '__main__':
    dat, outdir = sys.argv[1:3]; want = [int(x) for x in sys.argv[3:]]
    ents = archive(dat); sheet = shape_sheet(ents); os.makedirs(outdir, exist_ok=True)
    objs = {}
    for m in (want or [i for i, d in enumerate(ents) if is_map(d)]):
        try: W, H, grid, npcs, trig = parse(ents[m])
        except (struct.error, ValueError): print('map', m, 'skipped (no collision block)'); continue
        Image.fromarray(solid_mask(grid, sheet)).convert('1').save(f'{outdir}/{m:04d}.png')
        objs[f'{m:04d}'] = dict(width=W, height=H, npcs=npcs, triggers=trig)
        print('map', m, f'{W}x{H}', 'npcs', len(npcs), 'triggers', len(trig))
    # Motavia water grid used by the jet scooter
    if not want:
        g = np.frombuffer(ents[309], np.uint16).reshape(120, 180)
        Image.fromarray(solid_mask(g, sheet)).convert('1').save(f'{outdir}/0309-motavia-water.png')
    json.dump(objs, open(f'{outdir}/objects.json', 'w'), indent=1)
