"""gen_gen2_fields.py - the maps the Gen 2 mode plays on generation:2's own version of
(Core/Ps2.Gen2.cs). Per map, into unity/Assets/PhantasyStar2/Resources/Ps2Gen2/:
    field_NN.txt        what goes where (below), in engine pixels (gen2's halved)
    field_NN_mask.png   collision, one pixel per engine pixel, white = solid
                        (assets/gen2/maps/collision/NNNN.png, made by tools/gen2_collision.py)
    field_NN.png        the gen2 map as drawn (assets/gen2/maps/...), full size
    field_NN_top.png    its top layer, what covers the characters (assets/gen2/maps/layers)

field_NN.txt lines:
    gen2 M W H                  gen2 map number, size in engine pixels
    trigger ID Y X H W          gen2's trigger boxes (assets/gen2/maps/collision/objects.json)
    door ID Y X                 trigger ID runs the original's door entry at tile (Y, X)
    exit ID                     trigger ID leads out of the map (the original's town edge)
    anchor MY MX GY GX          the original's position (MY, MX) is gen2's (GY, GX)
    object SLOT Y X             the original's map object SLOT stands at (Y, X)

The pairings are by hand, from the drawn maps: the same buildings in the same part of town,
people in order (gen2 numbers its townspeople's events 500, 520, ... as the original lists
them), objects by place.

    python ps2cs/tools/gen_gen2_fields.py
"""
import json
import os

import numpy as np
from PIL import Image

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
G2 = os.path.join(repo, 'assets', 'gen2', 'maps')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')

FIELDS = {
    # Paseo: the original's map 4, gen2's 81
    4: {
        'gen2': 81, 'picture': 'towns/0081-paseo.png',
        # gen2 door trigger -> the original's door tile (y, x), from ps2_map_transitions
        'doors': {
            500: (80, 928),     # weapon store
            501: (432, 928),    # armour store
            502: (272, 928),    # item store
            503: (272, 112),    # teleport station
            504: (112, 272),    # data memory
            505: (432, 112),    # clone labs
            506: (336, 240),    # hospital
            507: (240, 512),    # central tower
            508: (272, 720),    # Rolf's house
        },
        'exits': [100, 101, 102, 103, 104, 105, 106],
        # the original's town gates (y, x) -> gen2's gate trigger, arriving just inside it
        'gates': {
            (144, 32): 105, (368, 32): 102, (144, 1008): 106, (368, 1008): 103,
            (16, 512): 100, (496, 512): 101,
        },
        # the original's object slots: 0-15 townspeople = gen2 events 500, 520, ...;
        # 16-19 the four by the cone towers = gen2's type 7 objects of event 360, by place
        'people': 16,
        'tower_objects': (16, 360),
    },
}


def snap_free(mask, y, x):
    """The nearest 16 x 16 cell to (y, x) that is mostly free (engine pixels, cell corners)."""
    h, w = mask.shape
    best = None
    for dy in range(-64, 65, 16):
        for dx in range(-64, 65, 16):
            cy, cx = ((y + dy) // 16) * 16, ((x + dx) // 16) * 16
            if cy < 0 or cx < 0 or cy + 16 > h or cx + 16 > w:
                continue
            if mask[cy:cy + 16, cx:cx + 16].mean() > 0.4:
                continue
            d = dy * dy + dx * dx
            if best is None or d < best[0]:
                best = (d, cy, cx)
    return (best[1], best[2]) if best else ((y // 16) * 16, (x // 16) * 16)


def main():
    objects = json.load(open(os.path.join(G2, 'collision', 'objects.json'), encoding='utf-8'))
    os.makedirs(OUT, exist_ok=True)
    for n, f in FIELDS.items():
        m = f['gen2']
        info = objects[f'{m:04d}']
        full = np.array(Image.open(os.path.join(G2, 'collision', f'{m:04d}.png')).convert('L')) > 127
        H, W = full.shape[0] // 2, full.shape[1] // 2
        mask = full.reshape(H, 2, W, 2).mean(axis=(1, 3)) >= 0.5
        Image.fromarray((mask * 255).astype(np.uint8)).save(os.path.join(OUT, f'field_{n:02d}_mask.png.bytes'), 'PNG', optimize=True)
        Image.open(os.path.join(G2, f['picture'])).convert('RGB').save(os.path.join(OUT, f'field_{n:02d}.png.bytes'), 'PNG', optimize=True)
        Image.open(os.path.join(G2, 'layers', f'{m:04d}-top.png')).save(os.path.join(OUT, f'field_{n:02d}_top.png.bytes'), 'PNG', optimize=True)

        trig = {t['id']: t for t in info['triggers']}
        lines = [f'gen2 {m} {W} {H}']
        for t in info['triggers']:
            lines.append(f"trigger {t['id']} {t['y'] // 2} {t['x'] // 2} {(t['h'] + 1) // 2} {(t['w'] + 1) // 2}")
        for tid, (dy, dx) in f['doors'].items():
            lines.append(f'door {tid} {dy} {dx}')
            t = trig[tid]
            # in front of the door: the original's party stands a step below its door tile
            gy, gx = snap_free(mask, (t['y'] + t['h']) // 2 + 2, (t['x'] + t['w'] // 2) // 2)
            lines.append(f'anchor {dy + 16} {dx} {gy} {gx}')
        for tid in f['exits']:
            lines.append(f'exit {tid}')
        for (my, mx), tid in f['gates'].items():
            t = trig[tid]
            cy, cx = (t['y'] + t['h'] // 2) // 2, (t['x'] + t['w'] // 2) // 2
            # a step inside the town from the gate
            iy, ix = cy, cx
            if t['w'] > t['h']:
                iy += 24 if t['y'] < H else -24
            else:
                ix += 24 if t['x'] < W else -24
            gy, gx = snap_free(mask, iy, ix)
            lines.append(f'anchor {my} {mx} {gy} {gx}')
        people = [p for p in info['npcs'] if 500 <= p['event'] < 500 + 20 * f['people'] and p['event'] % 20 == 0]
        for p in sorted(people, key=lambda p: p['event']):
            slot = (p['event'] - 500) // 20
            y, x = snap_free(mask, p['y'] // 2, p['x'] // 2)
            lines.append(f'object {slot} {y + 8} {x + 8}')
        first, event = f['tower_objects']
        towers = sorted([p for p in info['npcs'] if p['event'] == event], key=lambda p: (p['y'], p['x']))
        for k, p in enumerate(towers):
            lines.append(f"object {first + k} {(p['y'] // 2 // 16) * 16 + 8} {(p['x'] // 2 // 16) * 16 + 8}")
        with open(os.path.join(OUT, f'field_{n:02d}.txt'), 'w', encoding='utf-8', newline='\n') as fo:
            fo.write('\n'.join(lines) + '\n')
        print(f'field {n}: gen2 {m}, {W}x{H}, {len(f["doors"])} doors, {len(people)} people, {len(towers)} objects')


if __name__ == '__main__':
    main()
