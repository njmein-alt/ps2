"""gen_gen2_party.py - the party in the Gen 2 graphics mode's battles, built from generation:2's own
battle sprites (BTLDAT.DAT on the disc), as gen_gen2_enemies.py builds the enemies.

BTLDAT.DAT keeps each party member's battle animations in a data entry (118 Rolf ... 125 Shir),
twelve ALFAR animations each (the format: gen_gen2_enemies.py): 0 the small icon of the order
display, 1-3 casting a technique (three alike), the attacks with weapons among 4-8, 9-11 the
techniques' effects. Their parts come from sheet 1 (entry 53, the icons) and sheet 2, which the
game picks by code for each animation from the member's own run of sheets; which one each needs
was found by drawing every animation with each of them (SHEETS below).

The original's party animations (Ps2.Battle.cs act.anim): 0-7 each member's own attack, 8 a gun,
9 a slasher, 10 a technique, 11 a gun of several shots, 12 an item, 13 a lost turn. Each member
here gets: 0 standing (the last pose of the cast, seen from behind), 1 the attack (also the
slasher's), 2 casting (also an item), 3 a gun where gen2 has one (else the attack).

Writes unity/Assets/PhantasyStar2/Resources/Ps2Gen2/party_CH.png.bytes and party.txt, in the
format of enemies.txt (the id is the member, 0-7), with 'foot ID KIND F' lines: how far below
the middle each animation's first pose stands.

    python ps2cs/tools/gen_gen2_party.py BTLDAT.DAT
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
# member -> {kind: (animation block, sheet 2)}; kinds: 1 attack, 2 cast, 3 gun
ANIMS = {
    0: {1: (7, 59), 2: (1, 54), 3: (5, 58)},       # Rolf: sword, casting, gun
    1: {1: (6, 61), 2: (1, 62)},                   # Nei: claws
    2: {1: (4, 73), 2: (1, 70), 3: (6, 75)},       # Rudo: the gun at his side, the big gun
    3: {1: (6, 83), 2: (1, 78)},                   # Amy: the knife
    4: {1: (6, 91), 2: (1, 86)},                   # Hugh
    5: {1: (5, 98), 2: (1, 94)},                   # Anna: the slasher
    6: {1: (7, 108), 2: (1, 102)},                 # Kain: the sword
    7: {1: (4, 113), 2: (1, 110)},                 # Shir: the knife
}


def main():
    ents = G.archive(sys.argv[1])
    icons = Image.open(SHEETS % 53).convert('RGBA')
    lines = []
    for ch, anims in ANIMS.items():
        d = ents[118 + ch]
        bl = E.blocks(d)
        cells, seen, out, foot = [], {}, [], {}

        def add(got):
            got = E.trim(got)
            key = (got[1], got[2], got[0].shape, got[0].tobytes())
            if key not in seen:
                seen[key] = len(cells)
                cells.append(got)
            return seen[key]

        rendered = {}
        for kind, (bi, sheet) in sorted(anims.items()):
            steps, poses, parts = E.alfar(d, bl[bi][0])
            sheets = {1: icons, 2: Image.open(SHEETS % sheet).convert('RGBA')}
            index, seq, hit, snd, due = {}, [], None, [], []
            for pose, frames, event in steps:
                if event >> 16:                     # a sound starts on this step (gen2's sample number)
                    due.append(event >> 16)
                if pose >= len(poses):
                    continue
                if pose not in index:
                    got = E.render(poses[pose], parts, sheets)
                    if got is None:
                        continue
                    index[pose] = add(got)
                seq.append((index[pose], max(1, frames)))
                snd += [(len(seq) - 1, c) for c in due]
                due = []
                if event & 0xFFFF == 2 and hit is None:
                    hit = len(seq) - 1
            if seq:
                rendered[kind] = (seq, hit, snd)
        # standing: the cast's last pose (the member seen from behind, at rest)
        stand = rendered[2][0][-1][0]
        rendered[0] = ([(stand, 1)], None, [])
        if 3 not in rendered:
            rendered[3] = rendered[1]
        packed, size = E.pack(cells)
        sheet = np.zeros((size[1], size[0], 4), np.float32)
        for (c, x0, y0), (x, y) in zip(cells, packed):
            sheet[y:y + c.shape[0], x:x + c.shape[1]] = c
        Image.fromarray(np.clip(sheet, 0, 255).astype(np.uint8)).quantize(256, method=Image.Quantize.FASTOCTREE).save(
            os.path.join(OUT, f'party_{ch}.png.bytes'), 'PNG', optimize=True)
        lines.append(f'enemy {ch} {cells[stand][2] + cells[stand][0].shape[0]} high')
        for k, ((c, x0, y0), (x, y)) in enumerate(zip(cells, packed)):
            lines.append(f'pose {ch} {k} {x} {y} {c.shape[1]} {c.shape[0]} {x0} {y0}')
        for kind in sorted(rendered):
            seq, hit, snd = rendered[kind]
            first = cells[seq[0][0]]
            lines.append(f'foot {ch} {kind} {first[2] + first[0].shape[0]}')
            lines.append(f'anim {ch} {kind} ' + ' '.join(f'{c}:{f}' for c, f in seq) + (f' hit {hit}' if hit is not None else '')
                         + (' snd ' + ' '.join(f'{k}:{c}' for k, c in snd) if snd else ''))
        print(f'member {ch}: {len(cells)} poses, sheet {size[0]}x{size[1]}')
    with open(os.path.join(OUT, 'party.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(lines) + '\n')


if __name__ == '__main__':
    main()
