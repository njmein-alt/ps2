"""gen_enemy_frames.py - where each enemy's battle frames sit, for the battle screen.

    python -I ps2cs/tools/gen_enemy_frames.py <repo> <disassembly folder>

The repo's enemy PNGs (tools/enemies.py, imported as Ps2Art "ebody_N" / "efx_N") lose where
the frames sit: body frames share one box (the union of their pixels, 4 px of padding), effect
frames are each centred in their own cell, empty frames are left out, and small frames (under
40% of the biggest) go to the effects sheet.

The enemy art itself is not needed: the sprite pieces of every mapping frame are in ps2.asm,
each frame's pixels must lie inside its pieces, and the PNG cells give the pixels' boxes. For
the body (one offset shared by all frames) every frame narrows where the box can be; the
middle of what is left is used (exact when a frame's pixels fill its pieces' edges).

Writes unity/Assets/PhantasyStar2/EnemyFrames.cs: per enemy, the body cell's top-left relative
to the enemy's position, per mapping frame the cell it became, and per effect cell where the
cell's middle sits relative to the enemy.
"""
import os
import re
import struct
import sys
import zlib

sys.dont_write_bytecode = True
repo, disasm = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
sys.path.insert(0, os.path.join(repo, 'tools'))
from ps2lib import Asm  # noqa: E402

ART = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Art')
A = Asm(os.path.join(disasm, 'ps2.asm'))
L = A.lines
i0 = A.idx['EnemyData']
names = [l.split(':')[0] for l in L[i0:] if re.match(r'^Enemy_\w+:', l)]
manifest = {}
for l in open(os.path.join(ART, 'manifest.txt')):
    p = l.split()
    if p and p[0] == 'sheet':
        manifest[p[1]] = tuple(map(int, p[3:8]))      # cols rows cellW cellH frames


def read_png(path):
    """RGBA rows of an 8-bit RGBA PNG."""
    blob = open(path, 'rb').read()
    p, idat = 8, b''
    while p < len(blob):
        n = struct.unpack('>I', blob[p:p + 4])[0]
        tag, body = blob[p + 4:p + 8], blob[p + 8:p + 8 + n]
        if tag == b'IHDR':
            w, h, depth, kind = struct.unpack('>IIBB', body[:10])
            bpp = {2: 3, 6: 4}[kind]
        elif tag == b'IDAT':
            idat += body
        p += 12 + n
    raw, stride = zlib.decompress(idat), w * bpp
    prev, rows = bytearray(stride), []
    for y in range(h):
        f = raw[y * (stride + 1)]
        row = bytearray(raw[y * (stride + 1) + 1:(y + 1) * (stride + 1)])
        for i in range(stride):
            a = row[i - bpp] if i >= bpp else 0
            b = prev[i]
            c = prev[i - bpp] if i >= bpp else 0
            if f == 1:
                row[i] = (row[i] + a) & 255
            elif f == 2:
                row[i] = (row[i] + b) & 255
            elif f == 3:
                row[i] = (row[i] + (a + b) // 2) & 255
            elif f == 4:
                pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                row[i] = (row[i] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 255
        rows.append(row)
        prev = row
    return w, h, bpp, rows


def cell_boxes(key):
    """Inked box (x0, y0, x1, y1) of each cell of a sheet, relative to the cell."""
    if key not in manifest:
        return None
    cols, _, cw, ch, frames = manifest[key]
    w, h, bpp, rows = read_png(os.path.join(ART, key + '.png.bytes'))
    out = []
    for k in range(frames):
        ox, oy = (k % cols) * cw, (k // cols) * ch
        xs, ys = [], []
        for y in range(ch):
            r = rows[oy + y]
            for x in range(cw):
                if bpp == 4 and r[(ox + x) * 4 + 3]:
                    xs.append(x)
                    ys.append(y)
        out.append((min(xs), min(ys), max(xs) + 1, max(ys) + 1) if xs else None)
    return out


def pieces(label):
    """The box of a mapping frame's sprite pieces (x0, y0, x1, y1), or None."""
    d = A.data(label) if label in A.idx else b''
    if not d or d[0] == 0:
        return None
    if d[0] & 0x80:                 # plane grid: word x, word y, w-1, h-1
        x, y = struct.unpack('>hh', d[0:4])
        return x, y, x + (d[4] + 1) * 8, y + (d[5] + 1) * 8
    box = None
    for k in range(d[0]):
        p = d[1 + k * 5:6 + k * 5]
        if len(p) < 5:
            break
        y, sz, _, _, x = p
        y = y - 256 if y > 127 else y
        x = x - 256 if x > 127 else x
        w, h = ((sz >> 2) & 3) + 1, (sz & 3) + 1
        b = (x, y, x + w * 8, y + h * 8)
        box = b if box is None else (min(box[0], b[0]), min(box[1], b[1]), max(box[2], b[2]), max(box[3], b[3]))
    return box


rows, report = [], []
for k, name in enumerate(names, 1):
    i = A.idx[name]
    mp = None
    for l in L[i + 1:i + 30]:
        m = re.search(r'dc\.l\s+(Mapping_\w+|Map_\w+|\w+)\s*;\s*Sprite mappings', l)
        mp = mp or (m and m.group(1))
        if re.match(r'^Enemy_\w+:', l):
            break
    body_cells = cell_boxes('ebody_%d' % k)
    fx_cells = cell_boxes('efx_%d' % k) or []
    if not mp or not body_cells:
        rows.append(None)
        continue
    frames = [pieces(f) for f in A.table(mp)]
    area = lambda b: (b[2] - b[0]) * (b[3] - b[1])
    full = [b for b in frames if b]
    big = max(area(b) for b in full)
    kinds = ['-' if b is None else 'b' if area(b) >= 0.4 * big else 'f' for b in frames]
    nb, nf = kinds.count('b'), kinds.count('f')
    if nb != len(body_cells) or nf != len(fx_cells):
        # the pieces' areas do not split the frames the way the pixels did: try each split point
        order = sorted(range(len(frames)), key=lambda j: -area(frames[j]) if frames[j] else 1)
        kinds = ['-'] * len(frames)
        for n, j in enumerate(order):
            if frames[j]:
                kinds[j] = 'b' if n < len(body_cells) else 'f'
        report.append('enemy %d (%s): split by area rank (%d body, %d fx)' % (k, name, len(body_cells), len(fx_cells)))
    # body: the shared offset (pixel coords + off = object coords) - every frame's pixels lie in its pieces
    lo_x = lo_y = -10 ** 6
    hi_x = hi_y = 10 ** 6
    cells, n = [], 0
    for j, b in enumerate(frames):
        if kinds[j] != 'b':
            continue
        c = body_cells[n] if n < len(body_cells) else None
        cells.append((j, n))
        n += 1
        if c is None:
            continue
        lo_x, hi_x = max(lo_x, b[0] - c[0]), min(hi_x, b[2] - c[2])
        lo_y, hi_y = max(lo_y, b[1] - c[1]), min(hi_y, b[3] - c[3])
    fits = lo_x <= hi_x and lo_y <= hi_y
    if not fits:
        report.append('enemy %d (%s): no body offset fits (x %d..%d, y %d..%d)' % (k, name, lo_x, hi_x, lo_y, hi_y))
    ox, oy = (lo_x + hi_x) // 2, (lo_y + hi_y) // 2
    if hi_x - lo_x > 0 or hi_y - lo_y > 0:
        report.append('enemy %d (%s): body offset within x %d..%d, y %d..%d' % (k, name, lo_x, hi_x, lo_y, hi_y))
    cell_of = ['-1'] * len(frames)
    for j, n in cells:
        cell_of[j] = str(n)
    mids, n = [], 0
    for j, b in enumerate(frames):
        if kinds[j] != 'f':
            continue
        c = fx_cells[n] if n < len(fx_cells) else None
        cell_of[j] = str(-(n + 2))
        n += 1
        # the cell is centred on the frame's pixels; their middle: centred in the pieces as far as known
        if c is None:
            mids += [(b[0] + b[2]) // 2, (b[1] + b[3]) // 2]
        else:
            w, h = c[2] - c[0], c[3] - c[1]
            mids += [(b[0] + b[2]) // 2 if w >= b[2] - b[0] else (b[0] + b[2]) // 2,
                     (b[1] + b[3]) // 2 if h >= b[3] - b[1] else (b[1] + b[3]) // 2]
    rows.append((ox, oy, cell_of, mids, fits))

out = ['// EnemyFrames.cs - where each enemy\'s battle frames sit, worked out from ps2.asm\'s sprite',
       '// pieces and the repo\'s enemy PNGs. Generated by ps2cs/tools/gen_enemy_frames.py.',
       'namespace PhantasyStar2', '{', '    public static class EnemyFrames', '    {',
       '        public struct Info { public bool known; public int boxX, boxY; public int[] cells, fxMiddles; }', '',
       '        /// <summary>By enemy number (the PNG\'s, 1 on): boxX/boxY added to a body cell\'s pixel',
       '        /// gives its place relative to the enemy; per mapping frame its cell (n: body cell n,',
       '        /// -(n+2): effect cell n, -1: nothing); per effect cell the middle x, y relative to the',
       '        /// enemy.</summary>',
       '        public static readonly Info[] ById = {', '            default,']
for r in rows:
    if r is None:
        out.append('            default,')
        continue
    ox, oy, cells, mids, fits = r
    out.append('            new Info { known = %s, boxX = %d, boxY = %d, cells = new[] { %s }, fxMiddles = new int[] { %s } },'
               % ('true' if fits else 'false', ox, oy, ', '.join(cells), ', '.join(map(str, mids))))
out += ['        };', '    }', '}']
dst = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'EnemyFrames.cs')
open(dst, 'w', encoding='utf-8', newline='\n').write('\n'.join(out) + '\n')
print(len([r for r in rows if r]), 'of', len(rows), 'enemies ->', dst)
print('\n'.join(report))
