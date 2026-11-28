"""gen_dream_pictures.py - the two pictures of the hero's dream, before a new game.

    python -I ps2cs/tools/gen_dream_pictures.py <repo> <disassembly folder>

asm: Intro_EventStartGame. With script $1502 the girl fighting the demon is drawn (art
loc_6D7BA, tile map loc_70A32, 28 x 14 tiles at plane A $C10C = x 48, y 16, palette line 3 of
PalID_Title); with $1504 the hero's room at dawn (art loc_6FF22, map loc_71052, the same place,
PalID_GameStart). Both art blocks are in ps2.asm itself; the palettes are general/palettes.

Writes unity/Assets/PhantasyStar2/Resources/Ps2Art/dream_1.png.bytes and dream_2.png.bytes:
320 x 224, black round the picture.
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
from ps2art import decomp, pal  # noqa: E402

A = Asm(os.path.join(disasm, 'ps2.asm'))
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Art')


def dc(label, size):
    """The dc.b / dc.w values after a label, through blank lines, up to the next label."""
    out = []
    for line in A.lines[A.idx[label] + 1:]:
        if re.match(r'^[A-Za-z_]\w*:', line):
            break
        m = re.match(r'\s*dc\.' + size + r'\s+(.*)', line.split(';')[0])
        if m:
            out += [int(v.strip()[1:], 16) for v in m.group(1).split(',') if v.strip()]
        elif line.split(';')[0].strip() not in ('', 'even'):
            break
    return out


def picture(art_label, map_label, colours, name):
    tiles = bytes(32) + decomp(bytes(dc(art_label, 'b')))[0]       # loaded at tile 1 ($40200000)
    words = dc(map_label, 'w')
    W, H = 320, 224
    img = [[(0, 0, 0)] * W for _ in range(H)]
    for k in range(28 * 14):
        w = words[k]
        t, hf, vf, line = w & 0x7FF, w & 0x800, w & 0x1000, (w >> 13) & 3
        bx, by = 48 + (k % 28) * 8, 16 + (k // 28) * 8
        for y in range(8):
            for x in range(8):
                o = t * 32 + y * 4 + x // 2
                c = 0 if o >= len(tiles) else (tiles[o] >> 4 if x % 2 == 0 else tiles[o] & 15)
                if c:
                    img[by + (7 - y if vf else y)][bx + (7 - x if hf else x)] = tuple(colours[line * 16 + c])
    raw = b''.join(b'\x00' + b''.join(bytes(p) for p in row) for row in img)
    chunk = lambda tag, body: struct.pack('>I', len(body)) + tag + body + struct.pack('>I', zlib.crc32(tag + body))
    path = os.path.join(OUT, name + '.png.bytes')
    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', W, H, 8, 2, 0, 0, 0))
                           + chunk(b'IDAT', zlib.compress(raw, 9)) + chunk(b'IEND', b''))
    print(name, '->', path, '(%d tiles)' % (len(tiles) // 32))


def palette(name):
    return pal(open(os.path.join(disasm, 'general', 'palettes', name), 'rb').read())


title = palette('title.bin')
start = palette('game_start.bin')                 # loaded as line 4 (palette line 3)
picture('loc_6D7BA', 'loc_70A32', title, 'dream_1')
picture('loc_6FF22', 'loc_71052', [(0, 0, 0)] * 48 + start[:16], 'dream_2')
