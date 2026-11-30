"""check_gen2_dungeons.py - walks each gen2 dungeon (gen_gen2_fields.py DUNGEONS) by the engine's
rules (Core/Ps2.Gen2.cs): from where the overworld puts the party, on 16 x 16 cells that are not
mostly solid, through the stairs and down the pits; every stair, way out and object must be
reachable, here and in the original's own terms. The dungeons gen2 rebuilt (NATIVE) the same, by
gen2's own stairs (links); a floor's key is the original's map, or (map, which of its gen2 floors).

    python ps2cs/tools/check_gen2_dungeons.py
"""
import os
import sys

import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
import gen_gen2_fields as F      # noqa: E402


def load(n):
    f = {'triggers': [], 'steps': {}, 'exits': set(), 'falls': set(), 'anchors': [], 'objects': {}, 'gates': [], 'holes': {}, 'void': False,
         'links': {}, 'below': None}
    name = F.field_name(n)
    for line in open(os.path.join(F.OUT, f'field_{name}.txt'), encoding='utf-8'):
        p = line.split()
        v = [int(x) for x in p[1:]]
        if p[0] == 'trigger':
            f['triggers'].append(v)
        elif p[0] == 'step':
            f['steps'][v[0]] = (v[1], v[2])
        elif p[0] == 'exit':
            f['exits'].add(v[0])
        elif p[0] == 'void':
            f['void'] = bool(v[0])
        elif p[0] == 'hole':
            f['holes'][v[0]] = (v[1], v[2])
        elif p[0] == 'gate':
            f['gates'].append(v)
        elif p[0] == 'fall':
            f['falls'].add(v[0])
        elif p[0] == 'anchor':
            f['anchors'].append(v)
        elif p[0] == 'object':
            f['objects'][v[0]] = (v[1], v[2])
        elif p[0] == 'thing':
            f['objects'][v[0]] = (v[3], v[4])
        elif p[0] == 'link':
            f['links'][v[0]] = ((v[1], v[2]), v[3], v[4])
        elif p[0] == 'below':
            f['below'] = (v[0], v[1])
    m = np.array(Image.open(os.path.join(F.OUT, f'field_{name}_mask.png.bytes'))) > 127
    h, w = m.shape
    f['free'] = np.zeros((h // 16, w // 16), bool)
    for y in range(h // 16):
        for x in range(w // 16):
            f['free'][y, x] = m[y * 16 + 1:y * 16 + 16:2, x * 16 + 1:x * 16 + 16:2].sum() * 10 <= 64 * 4
    f['mask_free'] = f['free'].copy()
    if f['void']:                       # the towers: the solid void under the boxes 50 can be walked into
        for y in range(h // 16):
            for x in range(w // 16):
                if not f['free'][y, x] and in_fall(f, y, x):
                    f['free'][y, x] = True
    return f


def in_fall(f, cy, cx):
    y, x = cy * 16 + 8, cx * 16 + 8
    return any(i in f['falls'] and bx <= x < bx + w and by <= y < by + h for i, by, bx, h, w in f['triggers'])


def trigger_at(f, cy, cx, ids):
    y0, x0 = cy * 16, cx * 16
    for i, y, x, h, w in f['triggers']:
        if i in ids and x < x0 + 16 and x + w > x0 and y < y0 + 16 and y + h > y0:
            return i
    return None


def pit(f, cy, cx):
    """The cell's middle is in a pit box (Ps2Gen2Field.CellPit)."""
    if not (0 <= cy < f['free'].shape[0] and 0 <= cx < f['free'].shape[1]):
        return False
    return in_fall(f, cy, cx) and (not f['void'] or not f['mask_free'][cy, cx])


def nearest_free(f, cy, cx):
    for r in range(20):
        for dy in range(-r, r + 1):
            for dx in range(-r, r + 1):
                if max(abs(dy), abs(dx)) != r:
                    continue
                y, x = cy + dy, cx + dx
                if 0 <= y < f['free'].shape[0] and 0 <= x < f['free'].shape[1] and f['free'][y, x] and \
                        not pit(f, y, x) and trigger_at(f, y, x, set(f['steps']) | set(f['holes']) | set(f['links'])) is None:
                    return y, x
    return cy, cx


def arrive(f, ay, ax):
    a = min(f['anchors'], key=lambda a: (a[0] - ay) ** 2 + (a[1] - ax) ** 2)
    return a[2] // 16, a[3] // 16


def below(fields, n):
    """The floor under floor n: as the field says, else the map before."""
    return fields[n]['below'] or (n - 1 if isinstance(n, int) else None)


def check(name, spec):
    if 'floors' in spec:                # one gen2 rebuilt: its floors' keys, entered at the first
        keys, count = [], {}
        for m, host in spec['floors']:
            keys.append((host, count.get(host, 0)))
            count[host] = count.get(host, 0) + 1
        fields = {k: load(k) for k in keys}
        for (m, host), k in zip(spec['floors'], keys):          # the stairs known to be walled off
            for i in spec.get('dead', {}).get(m, []):
                del fields[k]['links'][i]
        first = keys[0]
        hosts = set(count)
        came = [(to, ay, ax) for o in range(len(F.MAPS)) if o not in hosts
                for _, to, (ay, ax) in F.md_transitions(o) if to in hosts]
        came += [(host, ay, ax) for (m, host) in spec['floors'] for ay, ax, _ in spec.get('warps', {}).get(m, [])]
        # as the engine: the floor of the map whose known point is nearest
        starts = [(min((k for k in keys if k[0] == to), key=lambda k: min(
            (a[0] - ay) ** 2 + (a[1] - ax) ** 2 for a in fields[k]['anchors'])), ay, ax) for to, ay, ax in came]
    else:
        fields = {n: load(n) for n in spec['maps']}
        first = min(spec['maps'])
        starts = [(to, ay, ax) for o in F.G2_OVERWORLD for _, to, (ay, ax) in F.md_transitions(o) if to in fields]
        starts += [(n, ay, ax) for n, warps in spec.get('warps', {}).items() for ay, ax in warps]
    problems = []
    for n, f in fields.items():
        for a in f['anchors']:
            cy, cx = a[2] // 16, a[3] // 16
            if not f['free'][cy, cx]:
                problems.append(f'map {n}: arrival {a[:2]} is on a wall')
            if pit(f, cy, cx) or trigger_at(f, cy, cx, set(f['steps']) | f['exits'] | set(f['links'])) is not None:
                problems.append(f'map {n}: arrival {a[:2]} is on a stair, pit or way out')
    opened = set()           # (floor, slot): doors reached, so opened (the card or dynamite is taken as had)
    while True:
        reached = walk(fields, starts, first, opened)
        new = {(n, slot) for n, f in fields.items() for slot, *_ in f['gates'] if (n, 'object', slot) in reached} - opened
        if not new:
            break
        opened |= new
    total = 0
    for n, f in fields.items():
        want = [(n, 'stair', s) for s in f['steps']] + [(n, 'object', s) for s in f['objects']] + \
               [(n, 'exit', e) for e in f['exits']] + ([(n, 'pit', 0)] if f['falls'] else []) + \
               [(n, 'hole', e) for e in f['holes']] + [(n, 'stair', e) for e in f['links']]
        total += len(want)
        for w in want:
            if w not in reached:
                problems.append(f'map {n}: {w[1]} {w[2]} cannot be reached')
    doors = sum(len(f['gates']) for f in fields.values())
    print(f'{name}: {total - sum("cannot be reached" in p for p in problems)} of {total} stairs, objects, '
          f'exits and pits reached on {len(fields)} floors' + (f', {len(opened)} of {doors} doors opened' if doors else ''))
    for p in problems:
        print('  ' + p)
    return not problems


def walk(fields, starts, first, opened):
    """Everything reached with the doors in `opened` open and the others shut."""
    seen, used, reached = set(), set(), set()
    queue = [(to, *arrive(fields[to], ay, ax)) for to, ay, ax in starts[:1]] or [(first, 0, 0)]
    while queue:
        n, y, x = queue.pop()
        if (n, y, x) in seen:
            continue
        seen.add((n, y, x))
        f = fields[n]
        blocked = {(oy // 16, ox // 16) for slot, (oy, ox) in f['objects'].items() if (n, slot) not in opened}
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ny, nx = y + dy, x + dx
            if not (0 <= ny < f['free'].shape[0] and 0 <= nx < f['free'].shape[1]):
                continue
            for slot, (oy, ox) in f['objects'].items():
                if (oy // 16, ox // 16) == (ny, nx):
                    reached.add((n, 'object', slot))
            out = trigger_at(f, ny, nx, f['exits'])
            if out is not None:
                reached.add((n, 'exit', out))
            s = trigger_at(f, ny, nx, set(f['steps']))
            if s is not None:                                   # walking into a stair takes it
                reached.add((n, 'stair', s))
                if (n, s) not in used:
                    used.add((n, s))
                    ty, tx = f['steps'][s]
                    for (tile, to, (ay, ax)) in F.md_transitions(n if isinstance(n, int) else n[0]):
                        if tile == (ty, tx) and to in fields:
                            queue.append((to, *arrive(fields[to], ay, ax)))
                continue
            s = trigger_at(f, ny, nx, set(f['links']))
            if s is not None:                                   # one of gen2's own stairs
                reached.add((n, 'stair', s))
                to, ty, tx = f['links'][s]
                queue.append((to, ty // 16, tx // 16))
                continue
            if not f['free'][ny, nx] or (ny, nx) in blocked:
                continue
            if any((n, slot) not in opened and gx < nx * 16 + 16 and gx + gw > nx * 16 and gy < ny * 16 + 16 and gy + gh > ny * 16
                   for slot, gy, gx, gh, gw in f['gates']):
                continue                                        # a shut door's gap
            hole = trigger_at(f, ny, nx, set(f['holes']))
            if hole is not None:                                # down a hole, where gen2 lands one
                reached.add((n, 'hole', hole))
                hy, hx = f['holes'][hole]
                queue.append((below(fields, n), *nearest_free(fields[below(fields, n)], hy // 16, hx // 16)))
                continue
            if pit(f, ny, nx):                                  # down the pit
                k = n
                while below(fields, k) in fields:               # down, and on down through pits below
                    reached.add((k, 'pit', 0))
                    k = below(fields, k)
                    if not pit(fields[k], ny, nx):
                        queue.append((k, *nearest_free(fields[k], ny, nx)))
                        break
                continue
            queue.append((n, ny, nx))
    return reached


if __name__ == '__main__':
    ok = all([check(k, v) for k, v in list(F.DUNGEONS.items()) + list(F.NATIVE.items())
              if not sys.argv[1:] or k in sys.argv[1:]])
    sys.exit(0 if ok else 1)
