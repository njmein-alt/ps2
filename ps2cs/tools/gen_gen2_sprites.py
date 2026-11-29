"""gen_gen2_sprites.py - the party's walking sprites for the Gen 2 graphics mode, from
generation:2's MAPDATA entry 35 (assets/gen2/MAPDATA/0035.png).

That sheet holds the eight party members in the original's order (Rolf, Nei, Rudo, Amy, Hugh,
Anna, Kain, Shir), 9 frames each - facing down, to the right, up; three steps each - in cells of
40 x 72 px, 12 to a row; the last member's three frames facing up sit on the seventh row
(door pictures fill the end of the sixth). Kain's facing-down slot holds an old man in a green
robe instead, so Kain shows his side view walking down.

Writes unity/Assets/PhantasyStar2/Resources/Ps2Gen2/party.png.bytes: 8 rows (one per member)
of 12 cells of 40 x 72, in the columns of the engine's party sheet (Ps2Art.Sprite): down, up,
left, right, three steps each; left is right mirrored.

    python ps2cs/tools/gen_gen2_sprites.py
"""
import os

from PIL import Image, ImageOps

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SRC = os.path.join(repo, 'assets', 'gen2', 'MAPDATA', '0035.png')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2', 'party.png.bytes')
CW, CH = 40, 72


def frame(sheet, member, k):
    """Member's frame k (0-2 down, 3-5 right, 6-8 up) cut from the gen2 sheet."""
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
            right = up = down
        else:
            right = [cell(src, first + 3 + s) for s in range(3)]
            up = [cell(src, first + 6 + s) for s in range(3)]
        cells = up + down + [ImageOps.mirror(c) for c in right] + right
        out = Image.new('RGBA', (12 * CW, CH), (0, 0, 0, 0))
        for c, img in enumerate(cells):
            out.paste(img, (c * CW, 0))
        out.save(os.path.join(os.path.dirname(OUT), f'people_{key}.png.bytes'), 'PNG', optimize=True)
        print(key, out.size)


def main():
    people()
    sheet = Image.open(SRC).convert('RGBA')
    out = Image.new('RGBA', (12 * CW, 8 * CH), (0, 0, 0, 0))
    for member in range(8):
        cells = [frame(sheet, member, s) for s in range(3)]                      # down
        cells += [frame(sheet, member, 6 + s) for s in range(3)]                 # up
        cells += [ImageOps.mirror(frame(sheet, member, 3 + s)) for s in range(3)]  # left
        cells += [frame(sheet, member, 3 + s) for s in range(3)]                 # right
        for c, img in enumerate(cells):
            out.paste(img, (c * CW, member * CH))
    out.save(OUT, 'PNG', optimize=True)
    print('party:', out.size)


if __name__ == '__main__':
    main()
