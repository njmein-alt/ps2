"""gen_gen2_art.py - the "Gen 2" graphics mode's pictures, from assets/gen2 (Sega Ages 2500
Vol. 17: Phantasy Star generation:2), picked by assets/gen2/mapping.csv.

For each picture key the game draws (the tables in unity/Assets/Editor/Ps2ArtImport.cs: the
full-screen pictures, the shop people's portraits and the party's faces) this takes the gen2
image mapping.csv pairs with the same original file, best confidence first (high, then
medium; low and loose rows are not used), cuts the picture out of its sheet and writes it at
twice the Mega Drive size: unity/Assets/PhantasyStar2/Resources/Ps2Gen2/KEY.png.bytes, listed
in index.txt there. Keys with no good match keep their original picture in the game.

    python ps2cs/tools/gen_gen2_art.py
"""
import csv
import os
import re

from PIL import Image, ImageFilter

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
ASSETS = os.path.join(repo, 'assets')
GEN2 = os.path.join(ASSETS, 'gen2')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')
IMPORT = os.path.join(repo, 'unity', 'Assets', 'Editor', 'Ps2ArtImport.cs')

RANK = {'high': 0, 'medium': 1}

# how a key's picture is cut from its gen2 image (default: 'full' for screens, 'portrait' for
# portraits); 'left' / 'right': which of two people side by side on the sheet
CUT = {
    'portrait_8': 'right',      # MAPDATA/0030: the governor (left) and the librarian (right)
    'portrait_23': 'left',
    # the ending's pictures: on the left when the text is at x 176, on the right when at 16
    # (Ps2FrontEnd.Ending, asm: GameMode_Ending)
    'ending_0': 'half_left', 'ending_2': 'half_left', 'ending_3': 'half_right', 'ending_4': 'half_right',
    'ending_5': 'half_left', 'ending_6': 'half_left', 'ending_7': 'half_left',
}
# a gen2 image chosen by hand among a key's matches: the battle background is the forest (the
# original's one background is green; the gen2 matches are by place)
PICK = {'battle': 'BTLSYS/0001.png'}
# pictures the game draws that Ps2ArtImport does not list (made by their own tools), with the gen2
# picture of the same thing: the hero's dream before a new game (gen_dream_pictures.py) - the
# girl fighting the demon, and the hero waking in his room (EVENT/0050 and 0051 are the
# original's own two, kept in gen2's files)
EXTRA = {'dream_1': 'EVENT/0054.png', 'dream_2': 'EVENT/0056.png'}
# keys whose gen2 match is not a picture of the same thing in the same role
SKIP = {
    'gameover',                 # BTLSYS/0027 is a sheet of small parts with the GAME OVER letters
}


def keys_from_importer():
    """(key, original path under assets/) for the screens and portraits Ps2ArtImport uses."""
    src = open(IMPORT, encoding='utf-8').read()
    out = []
    for table, base in (('Screens', 'screens'), ('Portraits', 'portraits')):
        body = src[src.index(f'[] {table} ='):]
        body = body[:body.index('};')]
        for key, f in re.findall(r'\("(\w+)", "([\w/\-]+)"\)', body):
            out.append((key, f'{base}/{f}.png', base))
    return out


def pick(rows, original, key):
    """The best gen2 row for an original file: high before medium; a face portrait or a portrait
    before other pictures; a whole 640x448 picture with no see-through parts for screens; not
    the legs half of a figure
    or a battle figure seen from behind."""
    cands = [r for r in rows if r['original'] == original and r['confidence'] in RANK
             and 'legs' not in r['note'] and 'back view' not in r['note']]
    if not cands:
        return None

    def score(r):
        note = r['note'].lower()
        im = Image.open(os.path.join(GEN2, r['gen2'])).convert('RGBA')
        size = im.size
        return (RANK[r['confidence']],
                0 if size == (640, 448) else 1,
                0 if key.startswith('face_') and note.endswith(' portrait') and 'face' not in note else
                1 if 'portrait' in note else 2,
                0 if size == (640, 448) else 1)
    return min(cands, key=score)


def blobs(img):
    """Bounding boxes of the opaque areas (alpha > 0), merged when within 6 px, biggest first."""
    a = img.getchannel('A').point(lambda v: 255 if v > 16 else 0)
    small = a.resize((img.width // 4, img.height // 4), Image.BOX).point(lambda v: 255 if v > 0 else 0)
    w, h = small.size
    px = small.load()
    seen = [[False] * w for _ in range(h)]
    boxes = []
    for y in range(h):
        for x in range(w):
            if px[x, y] and not seen[y][x]:
                stack, b, n = [(x, y)], [x, y, x, y], 0
                seen[y][x] = True
                while stack:
                    cx, cy = stack.pop()
                    n += 1
                    b = [min(b[0], cx), min(b[1], cy), max(b[2], cx), max(b[3], cy)]
                    for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
                        if 0 <= nx < w and 0 <= ny < h and px[nx, ny] and not seen[ny][nx]:
                            seen[ny][nx] = True
                            stack.append((nx, ny))
                boxes.append([b[0] * 4, b[1] * 4, b[2] * 4 + 4, b[3] * 4 + 4, n])
    boxes.sort(key=lambda b: -b[4])
    return boxes


def portrait(img, side=None):
    """A square picture of the person on a sheet: the biggest opaque area (of the two biggest,
    the left or right one), cut square from its top."""
    bs = [b for b in blobs(img) if b[4] > 200]
    if side:
        bs = sorted(bs[:2], key=lambda b: b[0])
        b = bs[0] if side == 'left' else bs[-1]
    else:
        b = bs[0]
    x0, y0, x1, y1 = b[:4]
    s = min(x1 - x0, y1 - y0)
    cx = (x0 + x1) // 2
    return img.crop((cx - s // 2, y0, cx - s // 2 + s, y0 + s))


def fill_gaps(pic):
    import numpy as np
    a = np.asarray(pic, dtype=np.float64)
    alpha = a[..., 3:] / 255
    out = a[..., :3].copy()
    gap = alpha[..., 0] < 1
    for radius in (8, 24, 64, 160):
        if not gap.any():
            break
        w = Image.fromarray(np.clip(alpha[..., 0] * 255, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius))
        ws = np.asarray(w, dtype=np.float64) / 255
        chans = []
        for c in range(3):
            pm = Image.fromarray(np.clip(a[..., c] * alpha[..., 0], 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius))
            chans.append(np.asarray(pm, dtype=np.float64))
        got = ws > 0.02
        fillc = np.stack(chans, -1) / np.maximum(ws, 1e-6)[..., None]
        sel = gap & got
        k = alpha[..., 0][sel][:, None]
        out[sel] = a[..., :3][sel] * k + fillc[sel] * (1 - k)
        gap = gap & ~got
    res = np.dstack([np.clip(out, 0, 255), np.full(out.shape[:2], 255.0)]).astype(np.uint8)
    return Image.fromarray(res, 'RGBA')


def main():
    rows = list(csv.DictReader(open(os.path.join(GEN2, 'mapping.csv'), encoding='utf-8')))
    os.makedirs(OUT, exist_ok=True)
    index = ['# key gen2-file confidence (generated by ps2cs/tools/gen_gen2_art.py from assets/gen2/mapping.csv)']
    for key, f in EXTRA.items():
        out = fill_gaps(Image.open(os.path.join(GEN2, f)).convert('RGBA').resize((640, 448), Image.LANCZOS))
        back = Image.new('RGBA', (640, 448), (0, 0, 0, 255))
        back.alpha_composite(out)
        back.save(os.path.join(OUT, key + '.png.bytes'), 'PNG', optimize=True)
        index.append(f'{key} {f} hand')
        print(f'{key}: {f} (by hand)')
    for key, original, base in keys_from_importer():
        r = None if key in SKIP else next((x for x in rows if x['gen2'] == PICK[key]), None) if key in PICK else pick(rows, original, key)
        if r is None:
            print(f'{key}: no high or medium match for {original}, keeps the original')
            continue
        img = Image.open(os.path.join(GEN2, r['gen2'])).convert('RGBA')
        cut = CUT.get(key, 'portrait' if base == 'portraits' else 'full')
        if cut in ('portrait', 'left', 'right'):
            out = portrait(img, None if cut == 'portrait' else cut).resize((160, 160), Image.LANCZOS)
        elif cut.startswith('half'):
            # an ending picture beside its text: the middle of the gen2 picture, in the half of
            # the screen the original's picture takes (the other half stays black for the text)
            pic = img.resize((640, 448), Image.LANCZOS)
            strip = pic.crop((152, 0, 152 + 336, 448))
            out = Image.new('RGBA', (640, 448), (0, 0, 0, 255))
            out.paste(strip, (0 if cut == 'half_left' else 640 - 336, 0))
        else:
            # see-through gaps (left for a layer behind) filled from around them: blurred
            # with the colours weighted by how opaque they are, wider until nothing is left
            out = fill_gaps(img.resize((640, 448), Image.LANCZOS))
            back = Image.new('RGBA', (640, 448), (0, 0, 0, 255))
            back.alpha_composite(out)
            out = back
        out.save(os.path.join(OUT, key + '.png.bytes'), 'PNG', optimize=True)
        index.append(f'{key} {r["gen2"]} {r["confidence"]}')
        print(f'{key}: {r["gen2"]} ({r["confidence"]}, {cut}) {r["note"][:60]}')
    with open(os.path.join(OUT, 'index.txt'), 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(index) + '\n')


if __name__ == '__main__':
    main()
