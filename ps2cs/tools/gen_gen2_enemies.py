"""gen_gen2_enemies.py - the enemies of the Gen 2 graphics mode's battles, built from generation:2's
own monster data (MONDAT.DAT on the disc; see assets/gen2/HANDOFF.md for getting it).

How gen2 keeps its monsters (worked out from MONDAT.DAT):
  - the archive (u32 count, offsets in 2048-byte sectors, "CM" compression: tools/gen2_maps.py)
    holds 334 SGGG pictures (assets/gen2/MONDAT/NNNN.png, NNNN the entry) and, in front of each
    family, a data entry: u32 0x400, then (offset, size) pairs of its blocks, each an "ALFAR EXA"
    animation. Block 0 is the monster standing (a loop), 1 and 2 its two attacks; the small ones
    after them are not used here.
  - the family's variants (fire ant, armour ant, pinch ant) follow its data entry, each its own
    run of sheets (2 or 3); an animation's parts name a sheet by its number in that run (1, 2...).
  - ALFAR: "ALFAR EXA" + 7 bytes, then u32 steps, poses, parts, ?, ?, and the offsets of its
    tables: (+0x14) ?, steps (20 bytes: pose, frames to show it, ?, ?, events: 2 = the hit, a
    sound in the high half), poses (8 bytes: parts, first part), parts (64 bytes: x, y of the
    pivot from the monster's middle, sheet, u, v, w, h, pivot x, y in the piece, flags (blend
    << 16 | opacity, 256 = opaque; blend 1 normal, 2 adding light), x scale, y scale (256 = 1,
    minus = mirrored), rotation in degrees, 3 unused).

This pairs each original enemy with its gen2 family and variant (assets/gen2/mapping.csv: the
MONDAT pictures it names for the original's art file), renders every pose the standing and attack
animations show, and writes to unity/Assets/PhantasyStar2/Resources/Ps2Gen2/:
    enemy_ID.png.bytes  the poses, each cut to what it draws, packed on one sheet (gen2 pixels)
    enemies.txt         'enemy ID FOOT CONFIDENCE' (FOOT: how far below its middle the standing
                        monster reaches), 'pose ID K X Y W H DX DY' (pose K at X, Y on the sheet,
                        W x H, its corner DX, DY from the monster's middle), then its animations:
                        'anim ID KIND CELL:FRAMES ... [hit STEP] [snd STEP:SAMPLE ...]' (KIND 0 standing, 1 attack,
                        2 the other attack)

    python ps2cs/tools/gen_gen2_enemies.py MONDAT.DAT
"""
import csv
import math
import os
import re
import struct
import sys

import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
sys.path.insert(0, os.path.join(repo, 'tools'))
import gen2_maps as G      # noqa: E402

ASSETS = os.path.join(repo, 'assets')
GEN2 = os.path.join(ASSETS, 'gen2')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')
# Editor/Ps2ArtImport.cs EnemyFiles: the enemies whose file is not found by name
FIXED = {40: 'a-unnamed-s', 41: 'a-unnamed-k', 42: 'a-unnamed-h', 55: 'a-unnamed-s2', 56: 'a-unnamed-s3',
         57: 'a-unnamed-s4', 97: 'd-owl-ozed-owl', 124: 'n-n-first', 125: 'd-force-dark-force',
         126: 'm-brain-mother-brain'}
SKIP = {126}                          # Mother Brain: her own picture and code (Ps2MotherBrain)
RANK = {'high': 0, 'medium': 1, 'low': 2}
MAX_W = 4096                          # the sheet's width at most (cells in rows)
# families picked by hand where mapping.csv's pairing (low confidence) shows another monster:
# enemy ids -> gen2 family (its data entry); the variant of each by colour (closest_variant)
FAMILY = {(25, 26, 27): 235,          # Whistle, Informer, Tracer: the walking gun platform
          (34, 35, 36): 174,          # the Polezi: the robot with the shield
          (61, 62, 63): 137,          # Terakite, Reptile, Kite Drgn: the winged demon
          (100, 101, 102): 279}       # Rabbit, Rabitta, Rabitgut: the rabbit


def letters(s):
    return ''.join(c for c in s.lower() if c.isalnum())


def enemy_files():
    """The original's art file of each enemy id (relative to assets/, '/'-separated), as
    Editor/Ps2ArtImport.cs EnemyFile finds it."""
    data = open(os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Core', 'Data.cs'), encoding='utf-8').read()
    st = data.index('ps2_enemies = new')
    names = re.findall(r'new Ps2EnemyData\("([^"]*)"', data[st:data.index('};', st)])
    files = []
    for d, _, fs in os.walk(os.path.join(ASSETS, 'enemies')):
        for f in fs:
            if f.endswith('.png') and not f[:-4].endswith('effects'):
                files.append(os.path.relpath(os.path.join(d, f), ASSETS).replace(os.sep, '/'))
    out = {}
    for i, name in enumerate(names):
        if i == 0:
            continue
        if i in FIXED:
            found = next((f for f in files if os.path.basename(f)[:-4] == FIXED[i]), None)
        else:
            want, found = letters(name), None
            for f in files:
                have = letters(os.path.basename(f)[:-4])
                if want and have.endswith(want) and (found is None or len(have) < len(letters(os.path.basename(found)[:-4]))):
                    found = f
        if found:
            out[i] = found
    return out


def blocks(d):
    """A family data entry's blocks: (offset, size) each."""
    out = [(struct.unpack_from('<I', d, 0)[0], struct.unpack_from('<I', d, 4)[0])]
    k = 0
    while True:
        o, s = struct.unpack_from('<II', d, 8 + 8 * k)
        if o == 0:
            break
        out.append((o, s))
        k += 1
    return out


def alfar(d, at):
    """One animation: (steps [(pose, frames, event)], poses [(parts, first)], parts [...])."""
    assert d[at:at + 9] == b'ALFAR EXA'
    h = struct.unpack_from('<12I', d, at + 16)
    nsteps, nposes, nparts = h[0], h[1], h[2]
    o_steps, o_poses, o_parts = h[6], h[7], h[8]
    steps = [struct.unpack_from('<5i', d, at + o_steps + 20 * k) for k in range(nsteps)]
    poses = [struct.unpack_from('<2I', d, at + o_poses + 8 * k) for k in range(nposes)]
    parts = [struct.unpack_from('<16i', d, at + o_parts + 64 * k) for k in range(nparts)]
    return [(s[0], s[1], s[4]) for s in steps], poses, parts


def piece_image(sheets, p):
    """A part as drawn: its piece of the sheet scaled, mirrored, turned, with its opacity, and
    where its pivot ends up in the result."""
    dx, dy, tex, u, v, w, h, px, py, fl, sx, sy, rot = p[:13]
    src = sheets.get(tex)
    if src is None or w <= 0 or h <= 0:
        return None
    piece = src.crop((u, v, u + w, v + h))
    if sx < 0:
        piece = piece.transpose(Image.FLIP_LEFT_RIGHT)
        px = w - px
    if sy < 0:
        piece = piece.transpose(Image.FLIP_TOP_BOTTOM)
        py = h - py
    fx, fy = abs(sx) / 256, abs(sy) / 256
    if fx == 0 or fy == 0:
        return None
    if (fx, fy) != (1, 1):
        nw, nh = max(1, round(w * fx)), max(1, round(h * fy))
        piece = piece.resize((nw, nh), Image.BICUBIC)
        px, py = px * nw / w, py * nh / h
    if rot % 360:
        # turned about its pivot (clockwise for positive degrees, as screen y goes down)
        cw, ch = piece.size
        pad = int(math.hypot(cw, ch)) + 2
        big = Image.new('RGBA', (2 * pad, 2 * pad), (0, 0, 0, 0))
        big.paste(piece, (int(pad - px), int(pad - py)))
        piece = big.rotate(-rot, resample=Image.BICUBIC, center=(pad, pad))
        px, py = pad, pad
    a = np.array(piece).astype(np.float32)
    alpha, blend = (fl & 0xFFFF) / 256, (fl >> 16) & 0xFF
    a[..., 3] *= min(alpha, 1.0)
    if blend == 2:        # adding light: as see-through as it is dark
        a[..., 3] *= a[..., :3].max(axis=2) / 255
    return a, dx - px, dy - py


def render(pose, parts, sheets):
    """A pose's parts drawn in order onto a canvas: (image array, x, y of its corner from the middle)."""
    n, first = pose
    drawn = [piece_image(sheets, parts[k]) for k in range(first, first + n)]
    drawn = [x for x in drawn if x is not None]
    if not drawn:
        return None
    x0 = min(math.floor(ox) for a, ox, oy in drawn)
    y0 = min(math.floor(oy) for a, ox, oy in drawn)
    x1 = max(math.ceil(ox) + a.shape[1] for a, ox, oy in drawn)
    y1 = max(math.ceil(oy) + a.shape[0] for a, ox, oy in drawn)
    can = np.zeros((y1 - y0, x1 - x0, 4), np.float32)
    for a, ox, oy in drawn:
        x, y = int(round(ox)) - x0, int(round(oy)) - y0
        h, w = a.shape[:2]
        dst = can[y:y + h, x:x + w]
        sa = a[..., 3:4] / 255
        da = dst[..., 3:4] / 255
        oa = sa + da * (1 - sa)
        rgb = np.where(oa > 0, (a[..., :3] * sa + dst[..., :3] * da * (1 - sa)) / np.maximum(oa, 1e-6), 0)
        dst[..., :3] = rgb
        dst[..., 3:4] = oa * 255
    return can, x0, y0


def trim(got):
    """A rendered pose cut to its ink (all of it see-through: one pixel)."""
    c, x0, y0 = got
    ys, xs = np.nonzero(c[..., 3] > 2)
    if len(ys) == 0:
        return c[:1, :1] * 0, x0, y0
    return c[ys.min():ys.max() + 1, xs.min():xs.max() + 1], x0 + xs.min(), y0 + ys.min()


def pack(cells):
    """Places for the poses on one sheet: shelves, tallest first, MAX_W wide at most, 1 pixel
    apart. Returns ([(x, y)] in the poses' order, (width, height))."""
    order = sorted(range(len(cells)), key=lambda k: -cells[k][0].shape[0])
    at, x, y, shelf, width = [None] * len(cells), 0, 0, 0, 0
    for k in order:
        h, w = cells[k][0].shape[:2]
        if x + w > MAX_W:
            x, y, shelf = 0, y + shelf + 1, 0
        at[k] = (x, y)
        x += w + 1
        shelf = max(shelf, h)
        width = max(width, x)
    width += width % 4 and 4 - width % 4
    height = y + shelf
    return at, (width, height + (height % 4 and 4 - height % 4))


def families(ents):
    """data entry -> (sheets per variant, first sheet)."""
    data = [i for i, d in enumerate(ents) if d[:4] != b'SGGG']
    out = {}
    for k, e in enumerate(data):
        end = data[k + 1] if k + 1 < len(data) else len(ents)
        n = end - e - 1
        out[e] = (n // 3 if n % 3 == 0 else n, e + 1)      # three variants, or one with all the sheets
    return out


def pairing(ents):
    """original art file -> (confidence, data entry, variant) from mapping.csv."""
    fam = families(ents)
    best = {}
    with open(os.path.join(GEN2, 'mapping.csv'), encoding='utf-8') as f:
        for r in csv.DictReader(f):
            m = re.match(r'MONDAT/(\d+)\.png$', r['gen2'])
            if not m or r['confidence'] not in RANK or 'effects' in r['note'].split(';')[0]:
                continue
            n = int(m.group(1))
            e = max(x for x in fam if x < n)
            per = fam[e][0]
            got = (RANK[r['confidence']], e, (n - e - 1) // per)
            if r['original'] not in best or got < best[r['original']]:
                best[r['original']] = got
    return best


def mean_colour(a):
    """The average colour of what a picture draws (RGB, alpha-weighted)."""
    a = np.asarray(a, np.float32)
    w = a[..., 3:4] / 255
    return (a[..., :3] * w).sum(axis=(0, 1)) / max(1e-6, w.sum())


def original_colour(i):
    """The average colour of the original's first frame of enemy i (Resources/Ps2Art)."""
    res = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Art')
    for line in open(os.path.join(res, 'manifest.txt'), encoding='utf-8'):
        p = line.split()
        if len(p) > 6 and p[0] == 'sheet' and p[1] == f'ebody_{i}':
            w, h = int(p[5]), int(p[6])
            return mean_colour(Image.open(os.path.join(res, f'ebody_{i}.png.bytes')).convert('RGBA').crop((0, 0, w, h)))
    return None


def variants_by_colour(ents, fam, e, ids):
    """Family e's variants for the enemies `ids`, each its own, the colours nearest in all."""
    import itertools
    per, first = fam[e]
    count = 3 if per * 3 == fam_size(fam, e) else 1
    steps, poses, parts = alfar(ents[e], blocks(ents[e])[0][0])
    colours = []
    for var in range(count):
        base = first + per * var
        sheets = {t: Image.open(os.path.join(GEN2, 'MONDAT', f'{base + t - 1:04d}.png')).convert('RGBA') for t in range(1, per + 1)}
        got = render(poses[steps[0][0]], parts, sheets)
        colours.append(mean_colour(got[0]) if got else np.zeros(3))
    want = [original_colour(i) for i in ids]
    best = None
    for perm in itertools.permutations(range(count), min(count, len(ids))):
        perm = list(perm) + [perm[-1]] * (len(ids) - len(perm))
        d = sum(float(((colours[v] - w) ** 2).sum()) for v, w in zip(perm, want) if w is not None)
        if best is None or d < best[0]:
            best = (d, perm)
    return dict(zip(ids, best[1]))


def fam_size(fam, e):
    keys = sorted(fam)
    k = keys.index(e)
    return (keys[k + 1] if k + 1 < len(keys) else 379) - e - 1


def main():
    ents = G.archive(sys.argv[1])
    fam = families(ents)
    pairs = pairing(ents)
    names = {v: k for k, v in RANK.items()}
    lines, missing = [], []
    for i, orig in sorted(enemy_files().items()):
        if i in SKIP:
            continue
        if orig not in pairs:
            missing.append((i, orig))
            continue
        rank, e, var = pairs[orig]
        for ids, f in FAMILY.items():
            if i in ids:
                rank, e = RANK['medium'], f
                var = variants_by_colour(ents, fam, e, ids)[i]
        per, first = fam[e]
        base = first + per * var
        sheets = {t: Image.open(os.path.join(GEN2, 'MONDAT', f'{base + t - 1:04d}.png')).convert('RGBA')
                  for t in range(1, per + 1) if os.path.exists(os.path.join(GEN2, 'MONDAT', f'{base + t - 1:04d}.png'))}
        d = ents[e]
        bl = blocks(d)
        cells, anims, seen = [], [], {}
        for kind, (off, _) in enumerate(bl[:3]):
            steps, poses, parts = alfar(d, off)
            index = {}
            seq, hit, snd, due = [], None, [], []
            for s, (pose, frames, event) in enumerate(steps):
                if event >> 16:                     # a sound starts on this step (gen2's sample number)
                    due.append(event >> 16)
                if pose >= len(poses):
                    continue
                if pose not in index:
                    got = render(poses[pose], parts, sheets)
                    if got is None:
                        continue
                    got = trim(got)
                    key = (got[1], got[2], got[0].shape, got[0].tobytes())
                    if key not in seen:
                        seen[key] = len(cells)
                        cells.append(got)
                    index[pose] = seen[key]
                seq.append((index[pose], max(1, frames)))
                snd += [(len(seq) - 1, c) for c in due]
                due = []
                if event & 0xFFFF == 2 and hit is None:
                    hit = len(seq) - 1
            if seq:
                anims.append((kind, seq, hit, snd))
        if not cells:
            missing.append((i, orig))
            continue
        # each pose cut to what it draws, packed in shelves on a sheet MAX_W wide at most
        packed, pos = pack(cells)
        sheet = np.zeros((pos[1], pos[0], 4), np.float32)
        for (c, x0, y0), (x, y) in zip(cells, packed):
            sheet[y:y + c.shape[0], x:x + c.shape[1]] = c
        # in 256 colours (as gen2's own sheets are), a fifth of the size
        Image.fromarray(np.clip(sheet, 0, 255).astype(np.uint8)).quantize(256, method=Image.Quantize.FASTOCTREE).save(
            os.path.join(OUT, f'enemy_{i}.png.bytes'), 'PNG', optimize=True)
        stand = [k for kind, seq, hit, snd in anims if kind == 0 for k, _ in seq] or [0]
        foot = max(cells[k][2] + cells[k][0].shape[0] for k in stand)
        lines.append(f'enemy {i} {foot} {names[rank]}')
        for k, ((c, x0, y0), (x, y)) in enumerate(zip(cells, packed)):
            lines.append(f'pose {i} {k} {x} {y} {c.shape[1]} {c.shape[0]} {x0} {y0}')
        for kind, seq, hit, snd in anims:
            lines.append(f'anim {i} {kind} ' + ' '.join(f'{c}:{f}' for c, f in seq) + (f' hit {hit}' if hit is not None else '')
                         + (' snd ' + ' '.join(f'{k}:{c}' for k, c in snd) if snd else ''))
        print(f'{i:3d} {os.path.basename(orig)[:-4]:26s} family {e} variant {var}: {len(cells)} poses, '
              f'sheet {pos[0]}x{pos[1]}, {names[rank]}')
    with open(os.path.join(OUT, 'enemies.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')
    print(f'{sum(l.startswith("enemy") for l in lines)} enemies; none for {len(missing)}:',
          ', '.join(f'{i} {os.path.basename(o)[:-4]}' for i, o in missing))


if __name__ == '__main__':
    main()
