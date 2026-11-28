"""gen_map_art.py - draws the map building blocks the Unity game assembles maps from.

Source: map/art/nemesis/, general/palettes/ and the tables in ps2.asm and ps2.constants.asm of
github.com/sung3r/ps2disasm (not kept in this repo).

    python -I ps2cs/tools/gen_map_art.py <repo root> <disassembly folder>

Do not run it from inside the disassembly folder.

For every tileset + palette a map uses, one sheet of 512 x 2048: four 512 x 512 bands, each the
256 blocks (32 x 32 px, 16 per row):
    band 0  the block drawn as the back layer (opaque; colour 0 = the backdrop)
    band 1  drawn as the front layer (colour 0 transparent)
    band 2  only the back-layer tiles that cover sprites (the tile word's priority bit)
    band 3  only the front-layer tiles that cover sprites
Which block goes where comes from the engine's own layouts (Core/Data.cs), so the picture
matches the collision map. The result is checked against assets/maps/towns (drawn separately).
"""
import os
import re
import struct
import sys
import zlib

sys.dont_write_bytecode = True      # leave no cache folder in the repo

root, disasm = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
sys.path.insert(0, os.path.join(root, 'tools'))
from ps2art import decomp, pal          # noqa: E402  (the repo's own decoders)
from ps2lib import Asm, tile_px         # noqa: E402
from nemesis import nemesis             # noqa: E402

OUT = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Art')


def inside(rel):
    path = os.path.abspath(os.path.join(disasm, rel))
    if not path.startswith(disasm + os.sep):
        raise SystemExit('path outside the disassembly folder: ' + rel)
    return path


def read(rel):
    return open(inside(rel), 'rb').read()


A = Asm(inside('ps2.asm'))
constants = open(inside('ps2.constants.asm'), encoding='latin-1').read()
# palette number -> pointer label: the PalID_ constants are listed in order, from 0
pal_ptrs = re.findall(r'^PalID_\w+\s*=\s*id\((\w+)\)', constants, re.M)
tilesets = []
for line in A.lines[A.idx['MapArtChunkPtrs'] + 1:A.idx['MapArtChunkPtrs'] + 8]:
    m = re.search(r'dc\.l\s+(\w+),\s*(\w+)', line)
    tilesets.append((m.group(1), m.group(2)))


def tile_art(label):
    for line in A.lines[A.idx[label]:A.idx[label] + 20]:
        m = re.search(r'binclude\s+"(map/art/nemesis/[^"]+)"', line)
        if m and 'no_cross' not in m.group(1):
            return nemesis(read(m.group(1)))
    return None


def palette(number):
    ptr = pal_ptrs[number]
    label = re.search(r'dc\.l\s+(Pal_\w+)', A.lines[A.idx[ptr] + 1]).group(1)
    return pal(read(A.bin[label]))


party = pal(read('general/palettes/party.bin'))


def colours(number):
    area = palette(number)
    return party[:32] + (area + area)[:32]


# ---- the engine's map records and layouts -------------------------------------------------

data = open(os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Core', 'Data.cs'), encoding='utf-8').read()
start = data.index('ps2_maps = new')
maps = []                       # (tileset, camera_max, palette)
for m in re.finditer(r'new Ps2MapInfo\(([^)]*)\)', data[start:data.index('};', start)]):
    v = [int(x.strip(), 0) for x in m.group(1).split(',')]
    maps.append((v[1] & 0x0F, v[2], v[6]))
start = data.index('ps2_map_layouts = new')
layouts = [(int(a), int(b)) for a, b in re.findall(r'new Ps2MapLayout\((\d+)u, (\d+)u,', data[start:data.index('};', start)])]
start = data.index('ps2_map_layout_data = new')
layout_data = bytes(int(x, 16) for x in re.findall(r'0x([0-9A-F]{2}),', data[start:data.index('};', start)]))

# ---- drawing --------------------------------------------------------------------------------


def longs(label):
    """The bytes of the dc.l lines right after a label."""
    out = bytearray()
    for line in A.lines[A.idx[label] + 1:]:
        m = re.match(r'\s*dc\.l\s+(.*)', line.split(';')[0])
        if not m:
            break
        for v in m.group(1).split(','):
            out += int(v.strip()[1:], 16).to_bytes(4, 'big')
    return bytes(out)


def put(tiles, at, art):
    """Tiles loaded into VRAM after the tileset's own art, from tile number `at`."""
    tiles = bytearray(tiles)
    end = at * 32 + len(art)
    if len(tiles) < end:
        tiles += bytes(end - len(tiles))
    tiles[at * 32:end] = art
    return bytes(tiles)


# More tiles the map loader puts in VRAM (asm: loc_91DA): on Dezolis, the island passages and
# the Dezolis dungeons ($F710 = 1, 3, 6), tiles $181 on; from Noah on, Noah's backdrop at $F1.
EXTRA_181 = (1, 3, 6)
NOAH_FIRST = 0x63

# Tiles swapped in every 32 frames (asm: loc_118F4): Motavia's water (map 0, tiles 1-8, two
# sets from loc_760D8) and map $13's (tiles $10E-$11D, three sets from loc_762D8 played
# 0, 1, 2, 1). One sheet per set: blocks_<tileset>_<palette>_a<set>.
ANIMATED = {0: (1, 8, 'loc_760D8', 2), 0x13: (0x10E, 16, 'loc_762D8', 3)}


def sheet(ts, pal_no, first_map=0, anim=None):
    art_label, chunk_label = tilesets[ts]
    tiles = tile_art(art_label)
    if tiles is None:
        return None
    if ts in EXTRA_181:
        tiles = put(tiles, 0x181, decomp(A.data('loc_412F8'))[0])
    if first_map >= NOAH_FIRST:
        tiles = put(tiles, 0xF1, decomp(A.data('loc_39E9C'))[0])
    if anim is not None:
        at, count, label, k = anim
        tiles = put(tiles, at, longs(label)[k * count * 32:(k + 1) * count * 32])
    chunks = decomp(A.data(chunk_label))[0]
    colour = colours(pal_no)
    clear = (0, 0, 0, 0)
    bands = [[[clear] * 512 for _ in range(512)] for _ in range(4)]
    backdrop = tuple(colour[32]) + (255,)
    for block in range(256):
        bx, by = (block % 16) * 32, (block // 16) * 32
        for y in range(32):
            bands[0][by + y][bx:bx + 32] = [backdrop] * 32
        for ty in range(4):
            for tx in range(4):
                o = block * 32 + (ty * 4 + tx) * 2
                if o + 2 > len(chunks):
                    continue
                word = struct.unpack('>H', chunks[o:o + 2])[0]
                t, hf, vf = word & 0x7FF, word & 0x800, word & 0x1000
                line, over = (word >> 13) & 3, word & 0x8000
                if t * 32 >= len(tiles):
                    continue
                for py in range(8):
                    for px in range(8):
                        c = tile_px(tiles, t, px, py)
                        if not c:
                            continue
                        rgba = tuple(colour[line * 16 + c]) + (255,)
                        X = bx + tx * 8 + (7 - px if hf else px)
                        Y = by + ty * 8 + (7 - py if vf else py)
                        bands[0][Y][X] = rgba
                        bands[1][Y][X] = rgba
                        if over:
                            bands[2][Y][X] = rgba
                            bands[3][Y][X] = rgba
    return bands


def write_png(path, rows):
    h, w = len(rows), len(rows[0])
    raw = b''.join(b'\x00' + b''.join(bytes(p) for p in r) for r in rows)
    chunk = lambda tag, body: struct.pack('>I', len(body)) + tag + body + struct.pack('>I', zlib.crc32(tag + body))
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 6, 0, 0, 0))
                           + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))


def read_png_rgb(path):
    """The 8-bit RGB pictures this repo's tools write (any row filter)."""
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
        rows.append([tuple(row[x * bpp:x * bpp + 3]) for x in range(w)])
        prev = row
    return rows


def assemble(bands, map_no):
    """The whole map the way the game assembles it."""
    camera_max = maps[map_no][1]
    height, width = (camera_max << 4) & 0xF00, (camera_max << 8) & 0xF00
    bg = decomp(layout_data[layouts[map_no][0]:])[0]
    fg = decomp(layout_data[layouts[map_no][1]:])[0]
    across = width >> 5
    img = [[None] * width for _ in range(height)]
    for y in range(height):
        for x in range(width):
            k = (y >> 5) * across + (x >> 5)
            for layer, lay in ((0, bg), (1, fg)):
                if k >= len(lay):
                    continue
                b = lay[k]
                c = bands[layer][(b // 16) * 32 + (y & 31)][(b % 16) * 32 + (x & 31)]
                if c[3]:
                    img[y][x] = c[:3]
    return img


TOWNS = {0x04: 't-m-p', 0x05: 't-m-a', 0x06: 't-m-o', 0x07: 't-m-z', 0x08: 't-m-k', 0x09: 't-m-p-2',
         0x0A: 't-d-a', 0x0B: 't-d-z', 0x0C: 't-d-r'}


def main():
    os.makedirs(OUT, exist_ok=True)
    wanted = sorted({(ts, p) for ts, _, p in maps})
    done = {}
    for ts, p in wanted:
        first = min(n for n, (t, _, q) in enumerate(maps) if (t, q) == (ts, p))
        bands = sheet(ts, p, first)
        if bands is None:
            print(f'tileset {ts} palette {p}: no tile art')
            continue
        done[ts, p] = bands
        write_png(os.path.join(OUT, f'blocks_{ts}_{p}.png.bytes'), [row for band in bands for row in band])
    for n, (at, count, label, sets) in ANIMATED.items():
        ts, _, p = maps[n]
        for k in range(sets):
            bands = sheet(ts, p, n, (at, count, label, k))
            write_png(os.path.join(OUT, f'blocks_{ts}_{p}_a{k}.png.bytes'), [row for band in bands for row in band])
        print(f'map {n:02X}: {sets} animation sheets')
    print(len(done), 'of', len(wanted), 'block sheets for', len(maps), 'maps')
    uncovered = [n for n, (ts, _, p) in enumerate(maps) if (ts, p) not in done]
    print('maps without a sheet:', uncovered)

    # check: the towns assembled this way against the repo's own town pictures
    worst = 0
    for n, name in TOWNS.items():
        mine = assemble(done[maps[n][0], maps[n][2]], n)
        theirs = read_png_rgb(os.path.join(root, 'assets', 'maps', 'towns', name + '.png'))
        if len(theirs) != len(mine) * 2 or len(theirs[0]) != len(mine[0]) * 2:
            print(f'{name}: size {len(theirs[0])}x{len(theirs)} against {len(mine[0])}x{len(mine)}')
            worst = 1
            continue
        wrong = sum(mine[y][x] != theirs[y * 2][x * 2] for y in range(len(mine)) for x in range(len(mine[0])))
        total = len(mine) * len(mine[0])
        print(f'{name} (map {n}): {wrong} of {total} pixels differ')
        worst = max(worst, wrong / total)
    if worst:
        raise SystemExit('the towns do not match')
    print('all nine towns match the repo pictures pixel for pixel')


main()
