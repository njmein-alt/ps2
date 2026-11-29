"""gen2_map_data.py - the playable data of Phantasy Star generation:2's field maps: collision,
people and objects, event boxes. For the Gen 2 mode that plays on gen2's own maps.

A map entry of MAPDATA.DAT (CM-compressed; see tools/gen2_maps.py for the archive and the
picture layers) is, worked out from the data and checked against the drawn maps:
    0x00  u32 P (picture layers), W, H (in 32 x 32 tiles), 7, then 4 more u32
    0x20  P+1 layer records of 16 bytes
          P picture planes of W*H u16 tile words
          u32 (unknown)
          N records of 28 bytes: people and objects (u16 pairs; the 5th-6th u32 are x, y in
            gen2 pixels, the 4th a kind)
          collision: W*H u16, one per 32 x 32 tile: 0 free, 1 wall, other values mark doors,
            edges and events
          M event boxes of 12 bytes: u32 id, u16 x, y, w, h (gen2 pixels). Seen in Paseo:
            500-508 the building doors, 100-106 the town's edges.
N is not stored where we know: it is the smallest that leaves a whole number of sane event
boxes and a collision of small values (one answer for every map; on Paseo, 29, the collision
then lies exactly on the walls and doors).

Writes assets/gen2/maps/data/NNNN.json:
    {"map", "w", "h", "collision": [rows of ints], "records": [[...14 u16...]], "boxes": [[id, x, y, w, h]]}

    python ps2cs/tools/gen2_map_data.py MAPDATA.DAT [map numbers]
"""
import json
import os
import struct
import sys

import numpy as np

sys.dont_write_bytecode = True
repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
sys.path.insert(0, os.path.join(repo, 'tools'))
import gen2_maps as G      # noqa: E402

OUT = os.path.join(repo, 'assets', 'gen2', 'maps', 'data')


def parse(d):
    P, W, H, _ = struct.unpack_from('<4I', d, 0)
    pend = 32 + 16 * (P + 1) + P * W * H * 2
    for N in range(0, 400):
        c = pend + 4 + 28 * N
        t = c + W * H * 2
        L = len(d) - t
        if L < 0:
            break
        if L % 12:
            continue
        b = np.frombuffer(d[t:], np.uint16).reshape(-1, 6).astype(int) if L else np.zeros((0, 6), int)
        if len(b) and not ((b[:, 1] == 0).all() and (b[:, 4] > 0).all() and (b[:, 5] > 0).all()
                           and (b[:, 2] + b[:, 4] <= W * 32 + 32).all() and (b[:, 3] + b[:, 5] <= H * 32 + 32).all()
                           and (b[:, 0] < 4000).all()):
            continue
        col = np.frombuffer(d, np.uint16, W * H, c)
        if (col < 512).mean() < 0.99:
            continue
        recs = np.frombuffer(d, np.uint16, 14 * N, pend + 4).reshape(N, 14).astype(int) if N else np.zeros((0, 14), int)
        return {
            'w': W, 'h': H,
            'collision': col.reshape(H, W).astype(int).tolist(),
            'records': recs.tolist(),
            'boxes': [[int(r[0]), int(r[2]), int(r[3]), int(r[4]), int(r[5])] for r in b],
        }
    return None


def main():
    dat = sys.argv[1]
    want = [int(x) for x in sys.argv[2:]]
    ents = G.archive(dat)
    maps = [i for i, d in enumerate(ents) if G.is_map(d)]
    os.makedirs(OUT, exist_ok=True)
    for m in (want or maps):
        info = parse(ents[m])
        if info is None:
            print(f'map {m}: no layout found')
            continue
        info = {'map': m, **info}
        with open(os.path.join(OUT, f'{m:04d}.json'), 'w', encoding='utf-8', newline='\n') as f:
            json.dump(info, f, separators=(',', ':'))
        print(f'map {m}: {info["w"]}x{info["h"]}, {len(info["records"])} records, {len(info["boxes"])} boxes')


if __name__ == '__main__':
    main()
