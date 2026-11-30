"""gen_gen2_sprites.py - the party's walking sprites for the Gen 2 graphics mode, from
generation:2's MAPDATA entry 35 (assets/gen2/MAPDATA/0035.png).

That sheet holds the eight party members in the original's order (Rolf, Nei, Rudo, Amy, Hugh,
Anna, Kain, Shir), 9 frames each - facing down, to the left, up; three steps each - in cells of
40 x 72 px, 12 to a row; the last member's three frames facing up sit on the seventh row
(door pictures fill the end of the sixth). Kain's facing-down slot holds an old man in a green
robe instead, so Kain shows his side view walking down.

Writes unity/Assets/PhantasyStar2/Resources/Ps2Gen2/party.png.bytes: 8 rows (one per member)
of 12 cells of 40 x 72, in the columns of the engine's party sheet (Ps2Art.Sprite): down, up,
left, right, three steps each; right is left mirrored.

Also the townspeople (PEOPLE) and other things drawn on gen2's maps (THINGS: chests, doors, the
musk cats, the espers, the Earthmen, the fallen man), each as people_KEY.png.bytes: one row of
cells, as many as the original's sheet for KEY has frames and in its order, so the engine draws
cell k of the one where it would draw frame k of the other (Ps2TestScene, at half size).

    python ps2cs/tools/gen_gen2_sprites.py
"""
import os

import numpy as np
from PIL import Image, ImageOps

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SRC = os.path.join(repo, 'assets', 'gen2', 'MAPDATA', '0035.png')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2', 'party.png.bytes')
CW, CH = 40, 72


def frame(sheet, member, k):
    """Member's frame k (0-2 down, 3-5 left, 6-8 up) cut from the gen2 sheet."""
    if member == 6 and k < 3:                   # Kain's facing-down slot holds an old man: his side view
        k += 3
    n = member * 9 + k
    if member == 7 and k >= 6:                  # Shir facing up: on the seventh row
        row, col = 6, 3 + (k - 6)
        y0 = 434
    else:
        row, col = n // 12, n % 12
        y0 = row * 72
    x0 = col * CW + 3
    return sheet.crop((x0, y0, x0 + CW, y0 + CH))


# townspeople: the original's sheet key -> (gen2 MAPDATA entry, first cell of the figure, cells
# for down/right/up or None for 'down only'). Gen2 lays them out as the party: 9 cells a figure,
# 40 x 72, 12 to a row.
PEOPLE = {
    'young_man': (39, 0, None),
    'young_woman': (39, 9, None),
    'child': (39, 63, None),
    'old_man': (35, 54, 'down'),          # the old man in Kain's slot: only facing down
    'dezolian': (44, 0, None),
    'motavian': (47, 0, None),
}


def cell(sheet, n):
    x0, y0 = (n % 12) * CW + 3, (n // 12) * 72
    return sheet.crop((x0, y0, x0 + CW, y0 + CH))


def people():
    """One sheet per kind: 12 cells in the original's people order - up, down, left, right."""
    for key, (entry, first, only) in PEOPLE.items():
        src = Image.open(os.path.join(repo, 'assets', 'gen2', 'MAPDATA', f'{entry:04d}.png')).convert('RGBA')
        down = [cell(src, first + s) for s in range(3)]
        if only == 'down':
            side = up = down
        else:
            side = [cell(src, first + 3 + s) for s in range(3)]
            up = [cell(src, first + 6 + s) for s in range(3)]
        cells = up + down + side + [ImageOps.mirror(c) for c in side]
        out = Image.new('RGBA', (12 * CW, CH), (0, 0, 0, 0))
        for c, img in enumerate(cells):
            out.paste(img, (c * CW, 0))
        out.save(os.path.join(os.path.dirname(OUT), f'people_{key}.png.bytes'), 'PNG', optimize=True)
        print(key, out.size)


def figures(sheet, y0, y1, x0=0, x1=None):
    """The figures drawn in the band [y0, y1) of a gen2 sheet, left to right: (x0, x1) of each run
    of columns with ink in them."""
    a = np.array(sheet)[y0:y1, x0:x1, 3] > 0
    cols = a.any(axis=0)
    out, start = [], None
    for x, ink in enumerate(list(cols) + [False]):
        if ink and start is None:
            start = x
        elif not ink and start is not None:
            out.append((x0 + start, x0 + x))
            start = None
    return out


def cut(sheet, box):
    """A figure cut to what it draws (left, top, right, bottom in the sheet)."""
    im = sheet.crop(box)
    b = im.getbbox()
    return im.crop(b) if b else im


# things: the original's sheet key -> (gen2 file, how to cut it, the original's frames in order)
# Each frame is a figure number (in the band, left to right), 'm' + number for the figure
# mirrored, or None for nothing (an open door: gen2 draws the doorway in the map).
CHEST = ('MAPDATA/0061.png', (400, 512, 256, 512), [0, 3])        # closed, open (gen2's 4 steps)
THINGS = {
    'dezo_chest': CHEST,
    'mota_chest': CHEST,
    # the original's door: shut, opening, open, blown open
    'door': ('MAPDATA/0061.png', 'door', ['shut', 'half', None, None]),
    # musk cat (Motion.cs ai_muskcat): up 0-2, down 3-5, sitting sideways 6-11, left 12-15
    # (standing, then walking), right 16-19; gen2's: 4 facing down, 3 sideways (left), 3 up
    'musk_cat': ('MAPDATA/0051.png', (0, 48), [7, 8, 9, 0, 1, 2, 4, 5, 6, 'm4', 'm5', 'm6',
                                               4, 4, 5, 6, 'm4', 'm4', 'm5', 'm6']),
    # espers: up, down, left, right as the townspeople; gen2's: 3 down, 3 left, 3 up
    'esper': ('MAPDATA/0316.png', (0, 72), [6, 7, 8, 0, 1, 2, 3, 4, 5, 'm3', 'm4', 'm5']),
    'earthman': ('MAPDATA/0327.png', (0, 72), [0, 1, 2]),
    'corpse': ('MAPDATA/0059.png', (40, 80), [0]),
}


def things():
    for key, (src, how, frames) in THINGS.items():
        sheet = Image.open(os.path.join(repo, 'assets', 'gen2', src)).convert('RGBA')
        if how == 'door':
            # shut: the two leaves together (the bottom); half: the two leaves apart (above it)
            figs = {'shut': cut(sheet, (0, 416, 140, 512)),
                    'half': cut(sheet, (0, 320, 170, 410))}
        else:
            y0, y1 = how[0], how[1]
            x0, x1 = (how[2], how[3]) if len(how) > 2 else (0, None)
            figs = {k: cut(sheet, (a, y0, b, y1)) for k, (a, b) in enumerate(figures(sheet, y0, y1, x0, x1))}
        cells = []
        for f in frames:
            if f is None:
                cells.append(None)
            elif isinstance(f, str) and f[0] == 'm' and f[1:].isdigit():
                cells.append(ImageOps.mirror(figs[int(f[1:])]))
            else:
                cells.append(figs[f])
        w = max(c.width for c in cells if c) + 2
        h = max(c.height for c in cells if c)
        w += w % 2
        h += h % 2
        out = Image.new('RGBA', (w * len(cells), h), (0, 0, 0, 0))
        for k, c in enumerate(cells):
            if c:
                out.paste(c, (k * w + (w - c.width) // 2, h - c.height))     # bottom centre
        out.save(os.path.join(os.path.dirname(OUT), f'people_{key}.png.bytes'), 'PNG', optimize=True)
        print(key, len(figs), 'figures,', len(cells), 'cells of', w, 'x', h)


def ship():
    """The spaceship standing on Dezolis (gen_gen2_fields.py SHIP): gen2's medium ship
    (MAPDATA 0319, its upper picture), at the gen2 size of the place it stands on."""
    im = Image.open(os.path.join(repo, 'assets', 'gen2', 'MAPDATA', '0319.png')).convert('RGBA')
    im = im.crop((0, 0, 512, 240))
    im = im.crop(im.getbbox()).resize((320, 144), Image.LANCZOS)
    im.save(os.path.join(os.path.dirname(OUT), 'ship.png.bytes'), 'PNG', optimize=True)
    print('ship', im.size)


def main():
    people()
    things()
    ship()
    sheet = Image.open(SRC).convert('RGBA')
    out = Image.new('RGBA', (12 * CW, 8 * CH), (0, 0, 0, 0))
    for member in range(8):
        cells = [frame(sheet, member, s) for s in range(3)]                      # down
        cells += [frame(sheet, member, 6 + s) for s in range(3)]                 # up
        cells += [frame(sheet, member, 3 + s) for s in range(3)]                 # left
        cells += [ImageOps.mirror(frame(sheet, member, 3 + s)) for s in range(3)]  # right
        for c, img in enumerate(cells):
            out.paste(img, (c * CW, member * CH))
    out.save(OUT, 'PNG', optimize=True)
    print('party:', out.size)


if __name__ == '__main__':
    main()
