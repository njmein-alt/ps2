"""gen_gen2_effects.py - the techniques' effects in the Gen 2 graphics mode's battles, from
generation:2's own effect animations (BTLDAT.DAT on the disc), as gen_gen2_enemies.py builds the
monsters.

BTLDAT.DAT entry 127 holds 82 ALFAR animations (the format: gen_gen2_enemies.py). Animation k
takes its parts from entry 128 + k (its sheet 9; sheets 8 and 10 are the entries either side,
sheet 1 the shared one, 126): the pairs of animations that are the same data take the pairs of
sheets that are the same pictures in other colours. They come in gen2's order of its techniques
(three of fire, of ice, of lightning, of wind, ...); which original technique each stands for is
chosen by what it looks like (TECH below; mapping.csv pairs gen2's ice with the original's Gaj).

Writes unity/Assets/PhantasyStar2/Resources/Ps2Gen2/fx_TECH.png.bytes and effects.txt (the
format of enemies.txt; the id is the original's technique, animation 0 the effect, its middle
where it strikes; 'scale ID 2': the sheet is at half gen2's size, to be drawn twice as big).

    python ps2cs/tools/gen_gen2_effects.py BTLDAT.DAT
"""
import os
import sys

import numpy as np
from PIL import Image

sys.dont_write_bytecode = True
repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
sys.path.insert(0, os.path.join(repo, 'tools'))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gen2_maps as G                # noqa: E402
import gen_gen2_enemies as E         # noqa: E402

SHEETS = os.path.join(repo, 'assets', 'gen2', 'BTLDAT', '%04d.png')
OUT = E.OUT
# the original's technique (Ids.TECH_*) -> gen2's effect animation
TECH = {
    0x01: 0, 0x02: 1, 0x03: 2,            # Foi, Gifoi, Nafoi: fire
    0x04: 9, 0x05: 10, 0x06: 11,          # Zan, Gizan, Nazan: wind
    0x07: 12, 0x08: 13, 0x09: 14,         # Gra, Gigra, Nagra: the orbs
    0x0A: 6, 0x0B: 7, 0x0C: 8,            # Tsu, Githu, Nathu: lightning
    0x0D: 69,                             # Shift: the shield and the swords
    0x0E: 22, 0x0F: 39, 0x10: 71, 0x11: 74,   # Fanbi, Eijia, Brose, Conte
    0x12: 3, 0x13: 4, 0x14: 5,            # Gaj, Gigaj, Nagaj: ice
    0x15: 24, 0x16: 25, 0x17: 26,         # Sag, Gisag, Nasag: the explosions
    0x18: 15, 0x19: 16,                   # Gen, Sagen: the bursts of light
    0x1A: 77, 0x1B: 70,                   # Vol, Savol: the dark
    0x1C: 36, 0x1D: 37, 0x1E: 40, 0x1F: 72, 0x20: 58, 0x21: 73,   # Shiza Doran Rimit Shinb Forsa Rimet
    0x22: 17, 0x23: 68, 0x24: 23,         # Shu, Sashu, Deban
    0x25: 65, 0x26: 66,                   # Ner, Saner
    0x27: 44, 0x28: 45, 0x29: 46,         # Res, Gires, Nares: healing
    0x2A: 59, 0x2B: 60, 0x2C: 61,         # Sar, Gisar, Nasar
    0x2D: 52, 0x2E: 41, 0x2F: 50, 0x30: 62,   # Sak, Nasak, Anti, Rever
    0x34: 75,                             # Megid: the great blast
}


def main():
    ents = G.archive(sys.argv[1])
    d = ents[127]
    bl = E.blocks(d)
    cache = {}

    def sheet(n):
        if n not in cache:
            cache[n] = Image.open(SHEETS % n).convert('RGBA') if os.path.exists(SHEETS % n) else None
        return cache[n]
    lines = []
    for tech, k in sorted(TECH.items()):
        steps, poses, parts = E.alfar(d, bl[k][0])
        texs = {p[2] for p in parts}
        sheets = {t: sheet(126 if t == 1 else 119 + k + t) for t in texs}
        sheets = {t: s for t, s in sheets.items() if s is not None}
        cells, seen, index, seq, hit, snd, due = [], {}, {}, [], None, [], []
        for pose, frames, event in steps:
            if event >> 16:                         # a sound starts on this step (gen2's sample number)
                due.append(event >> 16)
            if pose >= len(poses):
                continue
            if pose not in index:
                got = E.render(poses[pose], parts, sheets)
                if got is None:
                    continue
                got = E.trim(got)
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
        if not cells:
            continue
        scale = 1
        packed, size = E.pack(cells)
        if size[0] * size[1] > 4096 * 2048:      # a screenful of flash (Megid): kept at half the size
            scale = 2
            cells = [(np.asarray(Image.fromarray(np.clip(c, 0, 255).astype(np.uint8)).resize(
                (max(1, c.shape[1] // 2), max(1, c.shape[0] // 2)), Image.LANCZOS), np.float32), x0 // 2, y0 // 2)
                for c, x0, y0 in cells]
            packed, size = E.pack(cells)
        img = np.zeros((size[1], size[0], 4), np.float32)
        for (c, x0, y0), (x, y) in zip(cells, packed):
            img[y:y + c.shape[0], x:x + c.shape[1]] = c
        Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).quantize(256, method=Image.Quantize.FASTOCTREE).save(
            os.path.join(OUT, f'fx_{tech}.png.bytes'), 'PNG', optimize=True)
        lines.append(f'enemy {tech} 0 high')
        if scale != 1:
            lines.append(f'scale {tech} {scale}')
        for n, ((c, x0, y0), (x, y)) in enumerate(zip(cells, packed)):
            lines.append(f'pose {tech} {n} {x} {y} {c.shape[1]} {c.shape[0]} {x0} {y0}')
        for kind in (0, 1):                     # (1: played once, stretched to the original's time)
            lines.append(f'anim {tech} {kind} ' + ' '.join(f'{c}:{f}' for c, f in seq) + (f' hit {hit}' if hit is not None else '')
                         + (' snd ' + ' '.join(f'{k}:{c}' for k, c in snd) if snd else ''))
        print(f'technique {tech:#04x}: animation {k}, {len(cells)} poses, sheet {size[0]}x{size[1]}')
    with open(os.path.join(OUT, 'effects.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')


if __name__ == '__main__':
    main()
