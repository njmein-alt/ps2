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
    step ID Y X                 trigger ID, stepped on, runs the original's exit at tile (Y, X)
                                (the overworlds' entrances)
    md H W                      the original map's size
    prism Y X                   the original's exit at tile (Y, X) needs the Prism (Dezolis)
    anchor MY MX GY GX          the original's position (MY, MX) is gen2's (GY, GX)
    object SLOT Y X             the original's map object SLOT stands at (Y, X)

Paseo's pairings are by hand, from the drawn maps. The other towns are paired the same way
automatically (AUTO): doors by where they stand in town (both maps scaled to one size, the
pairing with the least total distance), townspeople in order (gen2 numbers their events 500,
520, ... as the original lists them), other objects and the arrival points by place.

    python ps2cs/tools/gen_gen2_fields.py
"""
import itertools
import json
import os
import re

import numpy as np
from PIL import Image

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
G2 = os.path.join(repo, 'assets', 'gen2', 'maps')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')

# the other towns: the original's map -> (gen2 map, its picture)
AUTO = {
    5: (87, 'towns/0087-arima.png'), 6: (92, 'towns/0092-oputa.png'), 7: (97, 'towns/0097-zema.png'),
    8: (102, 'towns/0102-kueri.png'), 9: (107, 'towns/0107-piata.png'), 10: (119, 'towns/0119-aukba.png'),
    11: (123, 'towns/0123-zosa.png'), 12: (128, 'towns/0128-ryuon.png'),
}

MAP_DEZOLIS = 3
# Dezolis's four entrances that only the Prism shows (Ps2.Map.cs ps2_map_patch_layout): their tiles
PRISM_ENTRANCES = [(80, 720), (112, 1424), (976, 1840), (1904, 528)]

# the overworlds: the original's map -> (gen2 map, its picture)
OVERWORLDS = {0: (75, 'overworld/0075-motavia.png'), 3: (114, 'overworld/0114-dezolis.png')}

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


# ---- the original's maps (Core/Data.cs) ---------------------------------------------------------

_data = open(os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Core', 'Data.cs'), encoding='utf-8').read()


def _arr(name):
    st = _data.index(name + ' = new')
    return [int(v, 16) for v in re.findall(r'0x([0-9A-Fa-f]+)', _data[st:_data.index('};', st)])]


_st = _data.index('ps2_maps = new')
MAPS = [[int(v.strip(), 0) for v in m.group(1).split(',')]
        for m in re.finditer(r'new Ps2MapInfo\(([^)]*)\)', _data[_st:_data.index('};', _st)])]
TRANS = _arr('ps2_map_transitions')
OBJDATA = _arr('ps2_map_object_data')
OBJLISTS = _arr('ps2_map_object_lists')


def md_size(n):
    cm = MAPS[n][2]
    return (cm << 4) & 0xF00, (cm << 8) & 0xF00        # height, width


def md_doors(n):
    """(y, x, type) of the map's door entries (not those to other maps)."""
    out, p = [], MAPS[n][7]
    while TRANS[p] != 0xFF:
        if TRANS[p + 2] != 0:
            out.append((TRANS[p] * 16, TRANS[p + 1] * 16, TRANS[p + 2]))
        p += 6
    return out


def md_arrivals(n):
    """Where the other maps' exits put the party on map n (y, x)."""
    out = set()
    for m in range(len(MAPS)):
        p = MAPS[m][7]
        while p < len(TRANS) and TRANS[p] != 0xFF:
            if TRANS[p + 2] == 0 and TRANS[p + 3] == n:
                out.add((TRANS[p + 4] * 16, TRANS[p + 5] * 16))
            p += 6
    return sorted(out)


def md_objects(n):
    """(slot, id, typesub, y, x) of the map's objects."""
    out, p, slot = [], 6 * OBJLISTS[n], 0
    while OBJDATA[p] | OBJDATA[p + 1]:
        w = OBJDATA[p] << 8 | OBJDATA[p + 1]
        out.append((slot, ((OBJDATA[p] >> 2) & 0x3F) + 0x14, w & 0x3FF,
                    OBJDATA[p + 4] << 8 | OBJDATA[p + 5], OBJDATA[p + 2] << 8 | OBJDATA[p + 3]))
        p += 6
        slot += 1
    return out


# gen2 numbers its door triggers by what they are, the same in every town (checked on the
# drawn maps: 500-502 are the red shops with their signs, 506 the hospital): door -> the
# original's scene type (Ids.SCENE_*)
DOOR_KINDS = {500: 5, 501: 6, 502: 7, 503: 0xF, 504: 2, 505: 3, 506: 4}


def best_pairs(a, b):
    """Pairs (i, j) of points a[i] ~ b[j] (normalised) with the least total distance."""
    def d(i, j):
        return (a[i][0] - b[j][0]) ** 2 + (a[i][1] - b[j][1]) ** 2
    if len(a) <= len(b):
        best = min(itertools.permutations(range(len(b)), len(a)), key=lambda js: sum(d(i, j) for i, j in enumerate(js)))
        return list(enumerate(best))
    best = min(itertools.permutations(range(len(a)), len(b)), key=lambda iss: sum(d(i, j) for j, i in enumerate(iss)))
    return [(i, j) for j, i in enumerate(best)]


def auto(n, m, picture, info):
    """The pairing of the original's town n with gen2's m, worked out from where things are."""
    mh, mw = md_size(n)
    gh, gw = info['height'] * 32, info['width'] * 32
    doors = md_doors(n)
    # gen2's doors: 500-599, and door-sized triggers below 100 (Piata's control tower is 5)
    gdoors = [t for t in info['triggers'] if 500 <= t['id'] < 600 or t['id'] < 100 and t['w'] <= 64 and t['h'] <= 64]
    f = {'gen2': m, 'picture': picture, 'doors': {}, 'exits': [], 'gates': {}, 'objects': {}}
    # by what they are, then the rest by where they are
    for t in list(gdoors):
        kind = DOOR_KINDS.get(t['id'])
        same = [d for d in doors if d[2] == kind]
        if len(same) == 1:
            f['doors'][t['id']] = (same[0][0], same[0][1])
            doors.remove(same[0])
            gdoors.remove(t)
    a = [(y / mh, x / mw) for y, x, _ in doors]
    b = [((t['y'] + t['h'] / 2) / gh, (t['x'] + t['w'] / 2) / gw) for t in gdoors]
    for i, j in best_pairs(a, b):
        f['doors'][gdoors[j]['id']] = (doors[i][0], doors[i][1])
    exits = [t for t in info['triggers'] if 100 <= t['id'] < 200]
    f['exits'] = [t['id'] for t in exits]
    door_spots = [(dy + 16, dx) for dy, dx in f['doors'].values()]
    for y, x in md_arrivals(n):
        if any(abs(y - dy) <= 32 and abs(x - dx) <= 32 for dy, dx in door_spots):
            continue                     # coming out of a building or tower: its door's place
        k = min(exits, key=lambda t: ((t['y'] + t['h'] / 2) / gh - y / mh) ** 2 + ((t['x'] + t['w'] / 2) / gw - x / mw) ** 2)
        f['gates'][(y, x)] = k['id']
    npcs = info['npcs']
    by_event = {p['event']: p for p in npcs}
    others = [p for p in npcs if p['type'] == 7 and p['event'] not in by_event or p['type'] == 7]
    used = set()
    k = 0
    for slot, oid, typesub, y, x in md_objects(n):
        if typesub & 0x300 == 0x100 and 500 + 20 * k in by_event:       # a townsperson
            p = by_event[500 + 20 * k]
            k += 1
        else:
            cand = [q for q in others if id(q) not in used]
            if typesub & 0x300 == 0x100:
                k += 1
            if not cand:
                f['objects'][slot] = (y / mh * gh, x / mw * gw)
                continue
            p = min(cand, key=lambda q: (q['y'] / gh - y / mh) ** 2 + (q['x'] / gw - x / mw) ** 2)
            used.add(id(p))
        f['objects'][slot] = (p['y'], p['x'])
    return f


def overworld_exits(n):
    """Where leaving a town or dungeon puts the party on overworld n (ps2_overworld_exits)."""
    st = _data.index('ps2_overworld_exits = new')
    rows = re.findall(r'\{0x([0-9A-F]{2}),0x([0-9A-F]{2}),0x([0-9A-F]{2}),\}', _data[st:_data.index('};', st)])
    return sorted({(int(y, 16) * 16, int(x, 16) * 16) for m, y, x in rows if int(m, 16) == n})


def auto_overworld(n, m, picture, info):
    """The pairing of the original's overworld n with gen2's m: each of the original's exits with
    gen2's nearest trigger (both maps scaled to one size), arrivals just outside it."""
    mh, mw = md_size(n)
    gh, gw = info['height'] * 32, info['width'] * 32
    trans, p = [], MAPS[n][7]
    while TRANS[p] != 0xFF:
        trans.append((TRANS[p] * 16, TRANS[p + 1] * 16))
        p += 6
    cands = [t for t in info['triggers'] if t['w'] <= 256 and t['h'] <= 256]
    # one entrance's sides are separate triggers (Paseo's emblem has four): group them
    groups = []
    for t in cands:
        near = [g for g in groups if any(u['x'] < t['x'] + t['w'] + 64 and u['x'] + u['w'] > t['x'] - 64 and
                                         u['y'] < t['y'] + t['h'] + 64 and u['y'] + u['h'] > t['y'] - 64 for u in g)]
        merged = [t] + [u for g in near for u in g]
        groups = [g for g in groups if g not in near] + [merged]

    def centre(g):
        return (sum(u['y'] + u['h'] / 2 for u in g) / len(g), sum(u['x'] + u['w'] / 2 for u in g) / len(g))

    def dist(g, ty, tx):
        cy, cx = centre(g)
        return ((cy - ty / mh * gh) ** 2 + (cx - tx / mw * gw) ** 2) ** 0.5
    f = {'gen2': m, 'picture': picture, 'steps': {}, 'arrive': [], 'objects': {}}
    paired, owner = {}, {}
    limit = 420 if n == 0 else 900          # gen2 moved some of Dezolis's entrances further than Motavia's
    # the closest pairs first; a group already taken only by the same entrance (a neighbouring tile)
    for ty, tx in sorted(trans, key=lambda q: min(dist(g, *q) for g in groups)):
        free = [g for g in groups if id(g) not in owner or
                abs(owner[id(g)][0] - ty) <= 64 and abs(owner[id(g)][1] - tx) <= 64]
        g = min(free, key=lambda g: dist(g, ty, tx)) if free else None
        if g is None or dist(g, ty, tx) > limit:
            # gen2 has nothing there: a stand-in trigger where the original's exit falls on gen2's map
            # (placed on free ground by the writer), so no place becomes unreachable
            sid = 900 + len(f.setdefault('standins', []))
            f['standins'].append({'id': sid, 'x': tx / mw * gw - 16, 'y': ty / mh * gh - 16, 'w': 32, 'h': 32})
            f['steps'][sid] = (ty, tx)
            paired[(ty, tx)] = f['standins'][-1]
            print(f'  map {n}: no gen2 trigger near the exit at ({ty}, {tx}): stand-in {sid}')
            continue
        owner.setdefault(id(g), (ty, tx))
        paired[(ty, tx)] = g[0]
        for u in g:
            f['steps'].setdefault(u['id'], owner[id(g)])
    if n == MAP_DEZOLIS:
        f['prism'] = PRISM_ENTRANCES
    for ay, ax in sorted(set(md_arrivals(n)) | set(overworld_exits(n))):
        near = [(ty, tx) for ty, tx in paired if abs(ty - ay) <= 96 and abs(tx - ax) <= 96]
        if near:
            ty, tx = min(near, key=lambda q: (q[0] - ay) ** 2 + (q[1] - ax) ** 2)
            t = paired[(ty, tx)]
            cy, cx = t['y'] + t['h'] / 2, t['x'] + t['w'] / 2
            dy, dx = ay - ty, ax - tx
            if dy == 0 and dx == 0:
                dy = 16
            # just outside the trigger, on the side the original puts the party
            if abs(dy) >= abs(dx):
                gy, gx = cy + (1 if dy > 0 else -1) * (t['h'] / 2 + 48), cx
            else:
                gy, gx = cy, cx + (1 if dx > 0 else -1) * (t['w'] / 2 + 48)
        else:
            gy, gx = ay / mh * gh, ax / mw * gw
        f['arrive'].append((ay, ax, gy, gx))
    npcs = [q for q in info['npcs']]
    used = set()
    for slot, oid, typesub, y, x in md_objects(n):
        cand = [q for q in npcs if id(q) not in used]
        q = min(cand, key=lambda q: (q['y'] / gh - y / mh) ** 2 + (q['x'] / gw - x / mw) ** 2) if cand else None
        if q is not None and ((q['y'] / gh - y / mh) ** 2 + (q['x'] / gw - x / mw) ** 2) < 0.03 ** 2:
            used.add(id(q))
            f['objects'][slot] = (q['y'], q['x'])
        else:
            f['objects'][slot] = (y / mh * gh, x / mw * gw)
    return f


def snap_free(mask, y, x, avoid=()):
    """The nearest 16 x 16 cell to (y, x) that is mostly free (engine pixels, cell corners), not on
    the map's border and not touching the boxes in `avoid` (gen2 triggers, gen2 pixels)."""
    h, w = mask.shape
    best = None
    for dy in range(-64, 65, 16):
        for dx in range(-64, 65, 16):
            cy, cx = ((y + dy) // 16) * 16, ((x + dx) // 16) * 16
            if cy < 16 or cx < 16 or cy + 32 > h or cx + 32 > w:
                continue
            if mask[cy:cy + 16, cx:cx + 16].mean() > 0.4:
                continue
            if any(t['x'] < 2 * cx + 48 and t['x'] + t['w'] > 2 * cx - 16 and t['y'] < 2 * cy + 48 and t['y'] + t['h'] > 2 * cy - 16
                   for t in avoid):
                continue
            d = dy * dy + dx * dx
            if best is None or d < best[0]:
                best = (d, cy, cx)
    return (best[1], best[2]) if best else ((y // 16) * 16, (x // 16) * 16)


def main():
    objects = json.load(open(os.path.join(G2, 'collision', 'objects.json'), encoding='utf-8'))
    os.makedirs(OUT, exist_ok=True)
    fields = dict(FIELDS)
    for n, (m, picture) in AUTO.items():
        fields[n] = auto(n, m, picture, objects[f'{m:04d}'])
    for n, (m, picture) in OVERWORLDS.items():
        fields[n] = auto_overworld(n, m, picture, objects[f'{m:04d}'])
    for n, f in fields.items():
        m = f['gen2']
        info = objects[f'{m:04d}']
        full = np.array(Image.open(os.path.join(G2, 'collision', f'{m:04d}.png')).convert('L')) > 127
        H, W = full.shape[0] // 2, full.shape[1] // 2
        mask = full.reshape(H, 2, W, 2).mean(axis=(1, 3)) >= 0.5
        Image.fromarray((mask * 255).astype(np.uint8)).save(os.path.join(OUT, f'field_{n:02d}_mask.png.bytes'), 'PNG', optimize=True)
        Image.open(os.path.join(G2, f['picture'])).convert('RGB').save(os.path.join(OUT, f'field_{n:02d}.png.bytes'), 'PNG', optimize=True)
        Image.open(os.path.join(G2, 'layers', f'{m:04d}-top.png')).save(os.path.join(OUT, f'field_{n:02d}_top.png.bytes'), 'PNG', optimize=True)

        trig = {t['id']: t for t in info['triggers']}
        for t in f.get('standins', []):
            # a stand-in trigger: moved onto the nearest free ground
            y, x = snap_free(mask, int(t['y'] + 16) // 2, int(t['x'] + 16) // 2)
            t.update(y=y * 2, x=x * 2)
            trig[t['id']] = t
        lines = [f'gen2 {m} {W} {H}', 'md %d %d' % md_size(n)]
        for t in list(info['triggers']) + f.get('standins', []):
            lines.append(f"trigger {t['id']} {t['y'] // 2} {t['x'] // 2} {(t['h'] + 1) // 2} {(t['w'] + 1) // 2}")
        for tid, (ty, tx) in f.get('steps', {}).items():
            lines.append(f'step {tid} {ty} {tx}')
        for ty, tx in f.get('prism', []):
            lines.append(f'prism {ty} {tx}')
        steps = [trig[t] for t in f.get('steps', {})]
        for ay, ax, gy, gx in f.get('arrive', []):
            y, x = snap_free(mask, int(gy) // 2, int(gx) // 2, steps)
            lines.append(f'anchor {ay} {ax} {y} {x}')
        for tid, (dy, dx) in f.get('doors', {}).items():
            lines.append(f'door {tid} {dy} {dx}')
            t = trig[tid]
            # in front of the door: the original's party stands a step below its door tile
            gy, gx = snap_free(mask, (t['y'] + t['h']) // 2 + 2, (t['x'] + t['w'] // 2) // 2)
            lines.append(f'anchor {dy + 16} {dx} {gy} {gx}')
        for tid in f.get('exits', []):
            lines.append(f'exit {tid}')
        for (my, mx), tid in f.get('gates', {}).items():
            t = trig[tid]
            cy, cx = (t['y'] + t['h'] // 2) // 2, (t['x'] + t['w'] // 2) // 2
            # a step inside the town from the gate
            iy, ix = cy, cx
            if t['w'] > t['h']:
                iy += 40 if t['y'] < H else -40
            else:
                ix += 40 if t['x'] < W else -40
            exits = [trig[e] for e in f['exits'] if e in trig]
            gy, gx = snap_free(mask, iy, ix, exits)
            lines.append(f'anchor {my} {mx} {gy} {gx}')
        people, towers = [], []
        if 'people' in f:
            people = [p for p in info['npcs'] if 500 <= p['event'] < 500 + 20 * f['people'] and p['event'] % 20 == 0]
            for p in sorted(people, key=lambda p: p['event']):
                slot = (p['event'] - 500) // 20
                y, x = snap_free(mask, p['y'] // 2, p['x'] // 2)
                lines.append(f'object {slot} {y + 8} {x + 8}')
            first, event = f['tower_objects']
            towers = sorted([p for p in info['npcs'] if p['event'] == event], key=lambda p: (p['y'], p['x']))
            for k, p in enumerate(towers):
                lines.append(f"object {first + k} {(p['y'] // 2 // 16) * 16 + 8} {(p['x'] // 2 // 16) * 16 + 8}")
        for slot, (y, x) in f.get('objects', {}).items():
            y, x = snap_free(mask, int(y) // 2, int(x) // 2)
            lines.append(f'object {slot} {y + 8} {x + 8}')
        with open(os.path.join(OUT, f'field_{n:02d}.txt'), 'w', encoding='utf-8', newline='\n') as fo:
            fo.write('\n'.join(lines) + '\n')
        print(f'field {n}: gen2 {m}, {W}x{H}, {len(f.get("doors", {}))} doors, {len(f.get("steps", {}))} entrances, '
              f'{len(f.get("arrive", []))} arrivals, {len(people) + len(f.get("objects", {}))} objects')


if __name__ == '__main__':
    main()
