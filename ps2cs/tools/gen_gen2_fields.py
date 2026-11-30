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
    fall ID                     boxes numbered ID are a pit: stepping in drops a floor
    void 1                      ... only where gen2's collision is solid under them (the towers' void)
    hole ID Y X                 trigger ID is a hole: one lands on the floor below at (Y, X)
    gate SLOT Y X H W           the box is solid while the door in object SLOT is shut
    prism Y X                   the original's exit at tile (Y, X) needs the Prism (Dezolis)
    anchor MY MX GY GX          the original's position (MY, MX) is gen2's (GY, GX)
    object SLOT Y X             the original's map object SLOT stands at (Y, X)

Paseo's pairings are by hand, from the drawn maps. The other towns are paired the same way
automatically (AUTO): doors by where they stand in town (both maps scaled to one size, the
pairing with the least total distance), townspeople in order (gen2 numbers their events 500,
520, ... as the original lists them), other objects and the arrival points by place.

    python ps2cs/tools/gen_gen2_fields.py
"""
import json
import os
import re
import sys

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

# Motavia's towns and dungeons: the original's map -> the gen2 map the same place is (checked floor
# for floor for the dungeons that match; the redesigned ones by their place on the map)
MOTA_PLACES = {4: 81, 5: 87, 6: 92, 7: 97, 8: 102, 9: 107, 13: 132, 64: 176, 14: 171, 15: 173, 23: 138,
               27: 145, 18: 170, 35: 166, 51: 156, 36: 213, 41: 207, 40: 207, 43: 221, 48: 230}

# the overworlds: the original's map -> (gen2 map, its picture)
OVERWORLDS = {0: (75, 'overworld/0075-motavia.png'), 3: (114, 'overworld/0114-dezolis.png')}

# the dungeons whose floors gen2 kept as they were (the same floors, the same stairs between each
# pair of them): the original's map -> gen2's. Where the original has pit tiles (asm: the ladder
# blocks, which drop the party a floor down) gen2 marks them with trigger boxes numbered 50: gen2
# draws a dungeon's floors over one another, so the way down is straight down. 'walls50': floors
# with boxes 50 where the original has no pits - not to be walked on.
# Left out: Uzo and
# Naval (check_gen2_dungeons.py cannot reach everything there: gen2's narrow ledges do not
# survive the engine's 16 x 16 walking); and the dungeons gen2 redesigned (Nido, Roron, Guaron, the Yellow dam, the Biosystems lab, the Crevice).
DUNGEONS = {
    'shure': {'maps': {23: 138, 24: 139, 25: 140, 26: 141}, 'pits': {25}},
    'tube by Paseo': {'maps': {13: 132}},
    'Darum tube': {'maps': {14: 171}},
    'tube by Zema': {'maps': {64: 176}},
    'Green dam': {'maps': {48: 230, 49: 231}},
    'Blue dam': {'maps': {43: 221, 44: 222, 45: 223, 46: 224, 47: 225}, 'pits': {46, 47}},
    # (floor 1's one pit block of the original is solid wall in gen2: no pit there)
    'Red dam': {'maps': {40: 206, 41: 207, 42: 208}, 'pits': {42}},
    'Yellow dam': {'maps': {36: 213, 37: 214, 38: 215, 39: 216}, 'pits': 'auto'},
    'Biosystems lab': {'maps': {51: 156, 50: 155, 52: 157, 53: 158}, 'pits': 'auto'},
    # the Underwater Passage is entered by the Maruera Gum (Ps2.Field.cs: a warp to 0x170, 0x700)
    'tube with the locked door': {'maps': {15: 173}},
    # the Crevice's holes (asm: its hole tiles drop to the floor below) are gen2's one-way exits
    'Crevice': {'maps': {22: 246, 21: 245, 20: 244}},
    'Climatrol': {'maps': {19: 183, 54: 184, 55: 185, 56: 186, 57: 187, 58: 188, 59: 189, 60: 190, 61: 191},
                  'pits': 'auto', 'warps': {19: [(0x170, 0x700)]}},
    # the Prism's chest is put there by the code (Ps2.Map.cs), after the map's own things
    # 'keep': things that stay as the original arranges them around another (the cryogenic
    # chamber's five parts by the esper beside it: their boxes overlap where one talks to him)
    # 'place': things put by hand (engine pixels: y, x), where the pairing by place cannot know.
    # The hall (map 17): the two espers at the door stand in gen2's doorway (four cells wide, as
    # the original's) the way the original has them, half a cell in from where gen2 draws them,
    # so they bar it until they step aside to gen2's places; the six in the hall where gen2 has
    # its six; Lutz and his chair on gen2's throne.
    'Esper Mansion': {'maps': {17: 251, 16: 250}, 'pits': 'auto', 'extra': {17: [(0x39, 0x200, 0xF8, 0xD8)]},
                      'keep': {16: (5, [0, 1, 2, 3, 4])},
                      'place': {17: {0: (824, 464), 1: (824, 496), 2: (424, 408), 3: (424, 456), 4: (424, 504),
                                     5: (424, 552), 6: (488, 440), 7: (488, 520), 8: (351, 480), 9: (351, 480)}}},
    'Naval': {'maps': {67: 264, 68: 265, 69: 266, 70: 267, 71: 268}, 'pits': 'auto', 'void': True},
    'Ikuto': {'maps': {76: 294, 77: 295, 78: 296, 79: 297, 80: 298, 81: 299, 82: 300},
              'pits': {77, 78, 79, 80, 81, 82}},
    # gen2's three Dezolis towers: the boxes 50 there let one walk off into the solid void
    # ('void'; see Ps2.Gen2.cs). The original has no pits in Menobe, so there the void stays solid.
    'Menobe': {'maps': {72: 256, 73: 257, 74: 258, 75: 259}},
}
# gen2's map numbers for the original's overworlds
G2_OVERWORLD = {0: 75, 3: 114}
DOORS = {0x3B, 0x3C}               # Ids.OBJ_DOOR, OBJ_BREAKABLE_DOOR
CHESTS = {0x39, 0x3A}              # Ids.OBJ_DEZO_TREASURE_CHEST, OBJ_MOTA_TREASURE_CHEST


def gen2_exits():
    """gen2's exits, from the game program's table (assets/gen2/maps/exits.json,
    ps2cs/tools/gen2_map_exits.py): map -> {trigger id: gen2 map it leads to}."""
    raw = json.load(open(os.path.join(G2, 'exits.json'), encoding='utf-8'))
    return {int(m): {int(t): d[0] for t, d in v.items()} for m, v in raw.items()}


def gen2_arrivals():
    """map -> {trigger id: the trigger of the target map one arrives at}."""
    raw = json.load(open(os.path.join(G2, 'exits.json'), encoding='utf-8'))
    return {int(m): {int(t): d[1] for t, d in v.items()} for m, v in raw.items()}


def md_transitions(n):
    """((y, x) of the exit tile, destination map, (y, x) of the arrival)."""
    out, p = [], MAPS[n][7]
    while p < len(TRANS) and TRANS[p] != 0xFF:
        if TRANS[p + 2] == 0:
            out.append(((TRANS[p] * 16, TRANS[p + 1] * 16), TRANS[p + 3], (TRANS[p + 4] * 16, TRANS[p + 5] * 16)))
        p += 6
    return out


def mask_full(mask):
    """g2_regions takes the mask in engine pixels as it is."""
    return mask


def in_pit(t, y, x):
    """The engine cell with its corner at (y, x) has its middle in the pit box t (gen2 pixels)."""
    return t['x'] <= 2 * x + 16 < t['x'] + t['w'] and t['y'] <= 2 * y + 16 < t['y'] + t['h']


def next_to(mask, box, dy, dx, avoid):
    """The free cell (engine pixels, its corner) right against the trigger box (gen2 pixels) that
    lies most nearly the way (dy, dx) from it, where the original puts the party; clear of the
    boxes in `avoid`. Further rings only if the box has nothing free against it."""
    h, w = mask.shape
    cy, cx = (box['y'] + box['h'] / 2) / 2, (box['x'] + box['w'] / 2) / 2
    n = (dy * dy + dx * dx) ** 0.5 or 1
    lab = g2_regions(mask_full(mask), avoid)
    sizes = np.bincount(lab[lab >= 0]) if (lab >= 0).any() else np.zeros(1, int)
    best = None
    for gy in range(0, h - 15, 16):
        for gx in range(0, w - 15, 16):
            # how far the cell is from the box: 0 touching, in whole cells
            ay = max(box['y'] / 2 - (gy + 16), gy - (box['y'] + box['h']) / 2, 0)
            ax = max(box['x'] / 2 - (gx + 16), gx - (box['x'] + box['w']) / 2, 0)
            ring = int(max(ay, ax) // 16)
            if ring > 4 or mask[gy + 1:gy + 16:2, gx + 1:gx + 16:2].sum() * 10 > 64 * 4:
                continue
            if any(in_pit(t, gy, gx) if t['id'] == 50 else
                   t['x'] < 2 * gx + 32 and t['x'] + t['w'] > 2 * gx and t['y'] < 2 * gy + 32 and t['y'] + t['h'] > 2 * gy
                   for t in avoid):
                continue
            vy, vx = gy + 8 - cy, gx + 8 - cx
            d = (vy * vy + vx * vx) ** 0.5 or 1
            here = int(lab[gy // 16, gx // 16])
            pocket = here < 0 or sizes[here] < 12
            score = (pocket, ring, -(vy * dy + vx * dx) / (d * n), d)
            if best is None or score < best[0]:
                best = (score, gy, gx)
    return (best[1], best[2]) if best else snap_free(mask, int(cy), int(cx), avoid)


def _md_tables():
    """The original's layouts, layout data and collision tables (Core/Data.cs)."""
    if not _TABLES:
        st = _data.index('ps2_map_layouts = new')
        _TABLES['layouts'] = [[v.strip() for v in m.group(1).split(',')] for m in
                              re.finditer(r'new Ps2MapLayout\(([^)]*)\)', _data[st:_data.index('};', st)])]
        _TABLES['data'] = bytes(_arr('ps2_map_layout_data'))
        st = _data.index('ps2_map_collision = new')
        _TABLES['collision'] = [[int(v, 16) for v in re.findall(r'0x([0-9A-Fa-f]{2})', row)] for row in re.findall(
            r'new byte\[\d*\]\s*\{([^}]*)\}', _data[st:_data.index('public', st + 30)])]
    return _TABLES['layouts'], _TABLES['data'], _TABLES['collision']


_TABLES = {}
PIT_BLOCK = {5: 0x3A, 6: 0x04}      # by tileset: the blocks that drop the party a floor (asm: the ladders)


def regions(free):
    """Each free cell's walkable region (4-way), -1 elsewhere."""
    lab = np.full(free.shape, -1)
    n = 0
    for y, x in zip(*np.nonzero(free)):
        if lab[y, x] >= 0:
            continue
        lab[y, x] = n
        todo = [(y, x)]
        while todo:
            cy, cx = todo.pop()
            for ny, nx in ((cy + 1, cx), (cy - 1, cx), (cy, cx + 1), (cy, cx - 1)):
                if 0 <= ny < free.shape[0] and 0 <= nx < free.shape[1] and free[ny, nx] and lab[ny, nx] < 0:
                    lab[ny, nx] = n
                    todo.append((ny, nx))
        n += 1
    return lab


def has_pits(n):
    """The original's map n has ladder blocks that can be walked onto (they drop a floor)."""
    from ps2art import decomp
    layouts, layout_data, collision = _md_tables()
    ts, flags, table = MAPS[n][1] & 15, MAPS[n][5], int(layouts[n][2].rstrip('u'), 0)
    blk = PIT_BLOCK.get(ts)
    h, w = md_size(n)
    lay = list(decomp(layout_data[int(layouts[n][0 if flags & 0x70 else 1].rstrip('u'), 0):])[0])[:w // 32 * (h // 32)]
    return blk is not None and blk in lay and collision[table][blk] >> 4 != 0


def md_regions(n):
    """The walkable regions of the original's map n, in 16 x 16 cells (Ps2.Map.cs
    ps2_map_collision_at); exits and pits are not walked through."""
    sys.path.insert(0, os.path.join(repo, 'tools'))
    from ps2art import decomp
    layouts, layout_data, collision = _md_tables()
    h, w = md_size(n)
    ts, flags, table = MAPS[n][1] & 15, MAPS[n][5], int(layouts[n][2].rstrip('u'), 0)
    lay = list(decomp(layout_data[int(layouts[n][0 if flags & 0x70 else 1].rstrip('u'), 0):])[0])
    lay = (lay + [0] * (w // 32 * (h // 32)))[:w // 32 * (h // 32)]
    free = np.zeros((h // 16, w // 16), bool)
    for y in range(h // 16):
        for x in range(w // 16):
            blk = lay[(y // 2) * (w // 32) + x // 2]
            bit = (y & 1) * 2 + (x & 1)
            c = collision[table][blk]
            free[y, x] = not (c >> bit & 1 or c >> (bit + 4) & 1 and PIT_BLOCK.get(ts) == blk)
    for tile, _, _ in md_transitions(n):
        free[tile[0] // 16, tile[1] // 16] = False
    return regions(free)


def g2_regions(mask, boxes, void=False):
    """The same of a gen2 floor (its mask in engine pixels): triggers are not walked through.
    `void`: the boxes 50 are no pits in the floor (the floor under them is floor)."""
    h, w = mask.shape[0] // 16, mask.shape[1] // 16
    free = np.zeros((h, w), bool)
    for y in range(h):
        for x in range(w):
            free[y, x] = mask[y * 16 + 1:y * 16 + 16:2, x * 16 + 1:x * 16 + 16:2].sum() * 10 <= 64 * 4
    for t in boxes:
        if t['id'] == 50 and void:
            continue
        if t['id'] == 50:                       # a pit: the cells whose middle is in a box
            free[(t['y'] + 15) // 32:(t['y'] + t['h'] + 15) // 32, (t['x'] + 15) // 32:(t['x'] + t['w'] + 15) // 32] = False
        else:
            free[t['y'] // 32:(t['y'] + t['h'] - 1) // 32 + 1, t['x'] // 32:(t['x'] + t['w'] - 1) // 32 + 1] = False
    return regions(free)


def around(lab, y0, x0, y1, x1):
    """The regions against the cells [y0, y1) x [x0, x1) (4-way)."""
    out = set()
    for y in range(y0 - 1, y1 + 1):
        for x in range(x0 - 1, x1 + 1):
            if (y0 <= y < y1) != (x0 <= x < x1) and 0 <= y < lab.shape[0] and 0 <= x < lab.shape[1] and lab[y, x] >= 0:
                out.add(int(lab[y, x]))
    return out


def field_mask(m, walls):
    full = np.array(Image.open(os.path.join(G2, 'collision', f'{m:04d}.png')).convert('L')) > 127
    H, W = full.shape[0] // 2, full.shape[1] // 2
    mask = full.reshape(H, 2, W, 2).mean(axis=(1, 3)) >= 0.5
    for t in walls:
        mask[t['y'] // 2:(t['y'] + t['h'] + 1) // 2, t['x'] // 2:(t['x'] + t['w'] + 1) // 2] = True
    return mask


def dungeon(spec, objects):
    """The fields of one dungeon, all floors at once: a stair is paired at both its ends together
    (gen2 numbers it the same on both floors)."""
    exits = gen2_exits()
    maps = spec['maps']
    size = {n: md_size(n) for n in maps}
    gsize = {n: (objects[f'{m:04d}']['height'] * 32, objects[f'{m:04d}']['width'] * 32) for n, m in maps.items()}
    boxes = {n: {t['id']: t for t in objects[f'{m:04d}']['triggers'] if t['id'] != 50} for n, m in maps.items()}
    out = {n: {'gen2': m, 'picture': f'other/{m:04d}.png', 'steps': {}, 'exits': [], 'arrive': [], 'objects': {},
               'falls': [], 'jpeg': True} for n, m in maps.items()}

    links = []           # (floor a, floor b, [(there, back)], [gen2 ids])
    for a in maps:
        for b in maps:
            if b <= a:
                continue
            there = [t for t in md_transitions(a) if t[1] == b]
            back = [t for t in md_transitions(b) if t[1] == a]
            ids = [i for i, d in exits[maps[a]].items() if d == maps[b]]
            if not there and not ids:
                continue
            assert len(there) == len(back) == len(ids), (a, b, len(there), len(back), len(ids))
            # each stair's two ends: the way back that starts nearest where the way there arrives
            back_of = assign(there, back, lambda t, r: (r[0][0] - t[2][0]) ** 2 + (r[0][1] - t[2][1]) ** 2)
            links.append((a, b, list(zip(there, back_of)), ids))

    def far(n, md, t):
        """How far the original's (y, x) on floor n is from gen2's box t, both maps as one size."""
        return (((t['y'] + t['h'] / 2) / gsize[n][0] - md[0] / size[n][0]) ** 2 +
                ((t['x'] + t['w'] / 2) / gsize[n][1] - md[1] / size[n][1]) ** 2) ** 0.5

    all_pits = spec.get('pits', ())
    if all_pits == 'auto':
        all_pits = {k for k in maps if has_pits(k)}
    # Which stairs a floor's walls let one walk between must be the same in both games. In the
    # original a stair's region is where one arrives by it; in gen2 the ground against its box.
    mine, theirs = {}, {}
    for n, m in maps.items():
        walls = [t for t in objects[f'{m:04d}']['triggers'] if t['id'] == 50] if n in spec.get('walls50', ()) else []
        mine[n] = md_regions(n)
        theirs[n] = g2_regions(field_mask(m, walls), objects[f'{m:04d}']['triggers'],
                               spec.get('void') or n not in all_pits)
    ends = []            # (floor, link, stair in the link, the original's region)
    for k, (a, b, pairs, ids) in enumerate(links):
        for q, (t, r) in enumerate(pairs):
            for n, (ay, ax) in ((a, r[2]), (b, t[2])):
                lab = mine[n]
                here = int(lab[ay // 16, ax // 16])
                if here < 0:
                    near = around(lab, ay // 16, ax // 16, ay // 16 + 1, ax // 16 + 1)
                    here = min(near) if near else -1
                ends.append((n, k, q, here))
    touching = {(n, i): around(theirs[n], t['y'] // 32, t['x'] // 32, (t['y'] + t['h'] - 1) // 32 + 1,
                               (t['x'] + t['w'] - 1) // 32 + 1) for n in maps for i, t in boxes[n].items()}

    def score(chosen):
        wrong = 0
        for n in maps:
            here = [(e[3], touching[(n, chosen[e[1]][e[2]])]) for e in ends if e[0] == n]
            for x in range(len(here)):
                for y in range(x + 1, len(here)):
                    wrong += (here[x][0] == here[y][0]) != bool(here[x][1] & here[y][1])
        dist = sum(far(a, t[0], boxes[a][i]) + far(b, r[0], boxes[b][i])
                   for (a, b, pairs, ids), got in zip(links, chosen) for (t, r), i in zip(pairs, got))
        return wrong, dist

    def improve(chosen):
        """Swapping two stairs of one link while it fits better."""
        best = score(chosen)
        better = True
        while better:
            better = False
            for k, got in enumerate(chosen):
                for x in range(len(got)):
                    for y in range(x + 1, len(got)):
                        got[x], got[y] = got[y], got[x]
                        now = score(chosen)
                        if now < best:
                            best, better = now, True
                        else:
                            got[x], got[y] = got[y], got[x]
        return best, chosen

    rnd = np.random.default_rng(1)
    first = [assign(range(len(pairs)), ids, lambda k, i: far(a, pairs[k][0][0], boxes[a][i]) +
                    far(b, pairs[k][1][0], boxes[b][i])) for a, b, pairs, ids in links]
    best, chosen = improve([list(c) for c in first])
    tries = 0
    while best[0] and tries < 40:                         # shuffled starts, until the walls agree
        tries += 1
        start = [list(c) for c in (chosen if tries % 2 else first)]
        for _ in range(3):
            k = int(rnd.integers(len(start)))
            if len(start[k]) > 1:
                x, y = rnd.choice(len(start[k]), 2, replace=False)
                start[k][x], start[k][y] = start[k][y], start[k][x]
        got = improve(start)
        if got[0] < best:
            best, chosen = got
    stairs = sum(len(c) for c in chosen)
    if stairs:
        total = sum(sum(1 for e in ends if e[0] == n) * (sum(1 for e in ends if e[0] == n) - 1) // 2 for n in maps)
        moved = sum(x != y for c, d in zip(chosen, first) for x, y in zip(c, d))
        print(f'  {stairs} stairs: {best[0]} of {total} pairs on a floor walk differently from the original '
              f'({moved} stairs paired otherwise than by distance)')

    for (a, b, pairs, ids), got in zip(links, chosen):
        for (t, r), i in zip(pairs, got):
            out[a]['steps'][i] = t[0]
            out[b]['steps'][i] = r[0]
            # arriving: beside the stair, on the side the original puts the party
            out[b]['arrive'].append((t[2][0], t[2][1], boxes[b][i], t[2][0] - r[0][0], t[2][1] - r[0][1]))
            out[a]['arrive'].append((r[2][0], r[2][1], boxes[a][i], r[2][0] - t[0][0], r[2][1] - t[0][1]))
    for n, m in maps.items():
        # the ways out to the overworld
        outward = [i for i, d in exits[m].items() if d in G2_OVERWORLD.values()]
        named = [t for t in md_transitions(n) if t[1] in G2_OVERWORLD]
        door = {}                                        # each of the original's exit tiles -> gen2's box
        if named and len(named) <= len(outward):
            best = assign(named, outward, lambda t, i: far(n, t[0], boxes[n][i]))
            for t, i in zip(named, best):
                out[n]['steps'][i] = t[0]
                door[t[0]] = i
        elif named:                                      # more tiles than boxes: each box a way out
            for t in named:
                door[t[0]] = min(outward, key=lambda i: far(n, t[0], boxes[n][i]))
            for i in outward:
                mine = [tile for tile, k in door.items() if k == i]
                out[n]['steps'][i] = min(mine or [t[0] for t in named], key=lambda tile: far(n, tile, boxes[n][i]))
        else:
            out[n]['exits'] = outward                    # walking off the floor's edge
        # coming in from the overworld (and by the code's warps there, spec 'warps')
        comings = [(tile, to, a) for o in G2_OVERWORLD for tile, to, a in md_transitions(o)] +             [(None, n, a) for a in spec.get('warps', {}).get(n, [])]
        if True:
            for tile, to, (ay, ax) in comings:
                if to != n or not outward:
                    continue
                if door:                                 # beside the way out the original arrives by
                    dtile = min(door, key=lambda q: (q[0] - ay) ** 2 + (q[1] - ax) ** 2)
                    i = door[dtile]
                else:
                    i = min(outward, key=lambda i: far(n, (ay, ax), boxes[n][i]))
                t = boxes[n][i]
                gh, gw = gsize[n]
                # from the way out, towards the floor's middle
                out[n]['arrive'].append((ay, ax, t, gh / 2 - t['y'], gw / 2 - t['x']))
        # gen2's exits to another floor that are no stair of the original's: holes, one way down
        # (the engine's hole tiles drop to the floor below; gen2 says where one lands)
        lands = gen2_arrivals()[m]
        for i, d in exits[m].items():
            if d in maps.values() and d != m and i not in out[n]['steps']:
                below = next(k for k, v in maps.items() if v == d)
                assert below == n - 1, (n, i, below)
                t = next(u for u in objects[f'{d:04d}']['triggers'] if u['id'] == lands[i])
                out[n].setdefault('holes', {})[i] = ((t['y'] + t['h'] // 2) // 2, (t['x'] + t['w'] // 2) // 2)
        if n in spec.get('walls50', ()):
            out[n]['walls'] = [t for t in objects[f'{m:04d}']['triggers'] if t['id'] == 50]
        pits = spec.get('pits', ())
        if pits == 'auto':                              # the floors whose original has pit tiles
            pits = {k for k in maps if has_pits(k)}
        if n in pits and spec.get('void'):
            out[n]['void'] = True
        if n in pits:
            out[n]['falls'] = sorted({t['id'] for t in objects[f'{m:04d}']['triggers'] if t['id'] == 50})
        # chests with gen2's chests (type 8), the rest with its other things, by place
        npcs = objects[f'{m:04d}']['npcs']
        mine = md_objects(n)
        mine = mine + [(len(mine), *o) for o in spec.get('extra', {}).get(n, [])]
        for chest in (True, False):
            ours = [o for o in mine if (o[1] in CHESTS) == chest]
            theirs = [q for q in npcs if (q['type'] == 8) == chest]
            if ours and theirs:
                pa = [(o[3] / size[n][0], o[4] / size[n][1]) for o in ours]
                pb = [(q['y'] / gsize[n][0], q['x'] / gsize[n][1]) for q in theirs]
                for i, j in best_pairs(pa, pb):
                    out[n]['objects'][ours[i][0]] = (theirs[j]['y'] + 16, theirs[j]['x'])
            for o in ours:
                if o[0] not in out[n]['objects']:
                    print(f'  floor {n}: object {o[0]} (id {o[1]:#x}) has no gen2 counterpart')
                    paired = [q for q in mine if q[0] in out[n]['objects']]
                    if paired:
                        q = min(paired, key=lambda q: (q[3] - o[3]) ** 2 + (q[4] - o[4]) ** 2)
                        qy, qx = out[n]['objects'][q[0]]
                        out[n]['objects'][o[0]] = (qy + (o[3] - q[3]) * 2, qx + (o[4] - q[4]) * 2)
                    else:
                        out[n]['objects'][o[0]] = (o[3] / size[n][0] * gsize[n][0], o[4] / size[n][1] * gsize[n][1])
        # a door's gap in gen2's walls (its trigger 60, 61...) is shut while the door is
        for o in mine:
            if o[1] in DOORS and o[0] in out[n]['objects']:
                oy, ox = out[n]['objects'][o[0]]
                zones = [t for t in objects[f'{m:04d}']['triggers'] if 60 <= t['id'] < 70]
                if zones:
                    t = min(zones, key=lambda t: (t['y'] + t['h'] / 2 - oy) ** 2 + (t['x'] + t['w'] / 2 - ox) ** 2)
                    if abs(t['y'] + t['h'] / 2 - oy) < 160 and abs(t['x'] + t['w'] / 2 - ox) < 160:
                        out[n].setdefault('doorgaps', []).append((o[0], t))
                        # the door stands in the gap, at its edge on the side one comes to it from
                        # (gen2's trigger 70, 71... in front of it), where the original's box for
                        # it meets the party's when it faces the door (Ps2.Map.cs hitboxes)
                        fronts = [u for u in objects[f'{m:04d}']['triggers'] if u['id'] == t['id'] + 10]
                        above = bool(fronts) and min(fronts, key=lambda u: abs(u['x'] - t['x']))['y'] < t['y']
                        top, bottom = t['y'] // 2, (t['y'] + t['h']) // 2
                        out[n].setdefault('exact', {})[o[0]] = (top + 15 if above else bottom - 1, (t['x'] + t['w'] // 2) // 2)
                        continue
                print(f'  floor {n}: door {o[0]} has no gap of its own in gen2')
        for slot, at in spec.get('place', {}).get(n, {}).items():
            out[n].setdefault('exact', {})[slot] = at
            out[n]['objects'].setdefault(slot, (at[0] * 2, at[1] * 2))
        if n in spec.get('keep', {}):
            lead, rest = spec['keep'][n]
            by = {o[0]: o for o in mine}
            ly, lx = out[n]['objects'][lead]

            # written once the lead's own place is: the original's offsets from it, exactly
            out[n]['kept'] = (lead, {k: (by[k][3] - by[lead][3], by[k][4] - by[lead][4]) for k in rest})
            for k in rest:
                out[n]['objects'].pop(k, None)
    return out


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


def assign(rows, cols, cost):
    """For each of `rows` its own one of `cols` (len(rows) <= len(cols)), the total cost(row, col)
    least (the Hungarian algorithm). Returns the cols in the rows' order."""
    rows, cols = list(rows), list(cols)
    n, m = len(rows), len(cols)
    assert n <= m
    inf = float('inf')
    u, v, match, way = [0.0] * (n + 1), [0.0] * (m + 1), [0] * (m + 1), [0] * (m + 1)
    c = [[cost(r, k) for k in cols] for r in rows]
    for i in range(1, n + 1):
        match[0] = i
        j0 = 0
        low, used = [inf] * (m + 1), [False] * (m + 1)
        while True:
            used[j0] = True
            i0, delta, j1 = match[j0], inf, 0
            for j in range(1, m + 1):
                if not used[j]:
                    cur = c[i0 - 1][j - 1] - u[i0] - v[j]
                    if cur < low[j]:
                        low[j], way[j] = cur, j0
                    if low[j] < delta:
                        delta, j1 = low[j], j
            for j in range(m + 1):
                if used[j]:
                    u[match[j]] += delta
                    v[j] -= delta
                else:
                    low[j] -= delta
            j0 = j1
            if match[j0] == 0:
                break
        while j0:
            j1 = way[j0]
            match[j0] = match[j1]
            j0 = j1
    out = [None] * n
    for j in range(1, m + 1):
        if match[j]:
            out[match[j] - 1] = cols[j - 1]
    return out


def best_pairs(a, b):
    """Pairs (i, j) of points a[i] ~ b[j] (normalised) with the least total distance."""
    def d(i, j):
        return (a[i][0] - b[j][0]) ** 2 + (a[i][1] - b[j][1]) ** 2
    if len(a) <= len(b):
        return list(enumerate(assign(range(len(a)), range(len(b)), d)))
    return [(i, j) for j, i in enumerate(assign(range(len(b)), range(len(a)), lambda j, i: d(i, j)))]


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
    trans, goes, p = [], {}, MAPS[n][7]
    while TRANS[p] != 0xFF:
        trans.append((TRANS[p] * 16, TRANS[p + 1] * 16))
        goes[trans[-1]] = TRANS[p + 3] if TRANS[p + 2] == 0 else -TRANS[p + 3]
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
    if n == 0:
        leads = gen2_exits()[m]
        by_id = {t['id']: t for t in cands}
        for ty, tx in list(trans):
            want = MOTA_PLACES.get(goes[(ty, tx)])
            mine = [by_id[i] for i, d in leads.items() if d == want and i in by_id]
            if not mine:
                continue                                  # gen2 has no entrance for it: by place, below
            t = min(mine, key=lambda t: dist([t], ty, tx))
            paired[(ty, tx)] = t
            trans.remove((ty, tx))
        for i, d in leads.items():                        # every side of every entrance
            places = [tile for tile in paired if MOTA_PLACES.get(goes[tile]) == d]
            if places and i in by_id:
                f['steps'][i] = min(places, key=lambda q: dist([by_id[i]], *q))
        taken = {id(by_id[i]) for i in f['steps']}
        groups = [g for g in groups if not any(id(u) in taken for u in g)]
    limit = 420 if n == 0 else 900          # gen2 moved some of Dezolis's entrances further than Motavia's
    # the closest pairs first; a group already taken only by the same entrance (a neighbouring tile)
    for ty, tx in sorted(trans, key=lambda q: min((dist(g, *q) for g in groups), default=0)):
        free = [g for g in groups if id(g) not in owner or goes[owner[id(g)]] == goes[(ty, tx)] and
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
    for name, spec in DUNGEONS.items():
        print(f'{name}:')
        fields.update(dungeon(spec, objects))
    for n, f in fields.items():
        m = f['gen2']
        info = objects[f'{m:04d}']
        full = np.array(Image.open(os.path.join(G2, 'collision', f'{m:04d}.png')).convert('L')) > 127
        H, W = full.shape[0] // 2, full.shape[1] // 2
        mask = full.reshape(H, 2, W, 2).mean(axis=(1, 3)) >= 0.5
        for t in f.get('walls', []):
            mask[t['y'] // 2:(t['y'] + t['h'] + 1) // 2, t['x'] // 2:(t['x'] + t['w'] + 1) // 2] = True
        Image.fromarray((mask * 255).astype(np.uint8)).save(os.path.join(OUT, f'field_{n:02d}_mask.png.bytes'), 'PNG', optimize=True)
        picture = Image.open(os.path.join(G2, f['picture'])).convert('RGB')
        if f.get('jpeg'):       # the dungeons as JPEG, a fifth of the size (Unity reads either)
            picture.save(os.path.join(OUT, f'field_{n:02d}.png.bytes'), 'JPEG', quality=92)
        else:
            picture.save(os.path.join(OUT, f'field_{n:02d}.png.bytes'), 'PNG', optimize=True)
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
        for tid in f.get('falls', []):
            lines.append(f'fall {tid}')
        if f.get('void'):
            lines.append('void 1')
        for tid, (y, x) in f.get('holes', {}).items():
            lines.append(f'hole {tid} {y} {x}')
        for slot, t in f.get('doorgaps', []):
            lines.append(f"gate {slot} {t['y'] // 2} {t['x'] // 2} {(t['h'] + 1) // 2} {(t['w'] + 1) // 2}")
        steps = [trig[t] for t in f.get('steps', {})] + \
            [t for t in info['triggers'] if t['id'] in f.get('falls', []) and not f.get('void') or t['id'] in f.get('holes', {}) or
             f.get('jpeg') and t['id'] in f.get('exits', [])]
        for ay, ax, *spot in f.get('arrive', []):
            if f.get('jpeg'):
                y, x = next_to(mask, *spot, steps)
            else:
                y, x = snap_free(mask, int(spot[0]) // 2, int(spot[1]) // 2, steps)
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
            if slot in f.get('exact', {}):
                lines.append('object %d %d %d' % (slot, *f['exact'][slot]))
                continue
            if f.get('jpeg'):     # a dungeon's things stand where gen2 draws them
                y, x = (int(y) // 2) // 16 * 16, (int(x) // 2) // 16 * 16
            else:
                y, x = snap_free(mask, int(y) // 2, int(x) // 2)
            lines.append(f'object {slot} {y + 8} {x + 8}')
            if 'kept' in f and slot == f['kept'][0]:
                for k, (dy, dx) in f['kept'][1].items():
                    lines.append(f'object {k} {y + 8 + dy} {x + 8 + dx}')
        with open(os.path.join(OUT, f'field_{n:02d}.txt'), 'w', encoding='utf-8', newline='\n') as fo:
            fo.write('\n'.join(lines) + '\n')
        print(f'field {n}: gen2 {m}, {W}x{H}, {len(f.get("doors", {}))} doors, {len(f.get("steps", {}))} entrances, '
              f'{len(f.get("arrive", []))} arrivals, {len(people) + len(f.get("objects", {}))} objects')


if __name__ == '__main__':
    main()
