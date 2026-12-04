"""gen_3d_people.py - the 3D mode's townspeople and party textures from the owner's repainted sheet.

    python -I tools/gen_3d_people.py <repo root> <repainted sheet>

The repainted sheet (kept outside git: 15360 x 8640, about 36 MB) is the 4K people sheet made
for the owner (every map sprite of the 3D mode, the original's at 3 times and Gen 2's at 2 times,
party on the left, townspeople on the right; see LAYOUT below), repainted at 4 times its size.
Ps2World3D shapes each round figure from its map sprite's front and back pictures; this writes,
for every such figure, the texture it wraps round that shape:
unity/Assets/PhantasyStar2/Resources/Ps23D/People/<key>.jpg, the front and back pictures (and,
where the sheet turns, the middle frames facing left and right, for its sides) side by side at
8 times the sprite's pixels, each repainted figure stretched onto its sprite's outline
(head to the top, feet to the bottom), its dark rim taken off and its colour spread past its edge
(as Ps2World3D.Kind does for the sprites themselves).
"""
import os
import sys
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
root, src = os.path.abspath(sys.argv[1]), sys.argv[2]
R = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources')
out = os.path.join(R, 'Ps23D', 'People')
os.makedirs(out, exist_ok=True)

# LAYOUT (the 4K sheet, before the repaint's 4 times): rows of 252 px from y 130, each half 1920
# wide from x 36; a character's original frames at 3 times, 40 px, then its Gen 2 frames at 2 times,
# all standing on the row's line 10 px above its bottom.
UP, TOP, ROW, HALF, LEFT = 4, 130, 252, 1920, 36
K = 8                                                  # the textures: 8 px a sprite pixel
BACKS = [(24, 26, 34), (32, 35, 46)]                   # the sheet's two row colours

sheet = np.asarray(Image.open(src).convert('RGB')).astype(np.int16)


def cells(path, cols, rows, row):
    s = Image.open(os.path.join(R, path)).convert('RGBA')
    cw, ch = s.width // cols, s.height // rows
    return [s.crop((c * cw, row * ch, (c + 1) * cw, (row + 1) * ch)) for c in range(cols)]


def solid(img):
    return np.asarray(img)[:, :, 3] > 128


def bbox(mask):
    ys, xs = np.nonzero(mask)
    return (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1) if len(xs) else None


def background(px):
    d = np.full(px.shape[:2], 1 << 20)
    for c in BACKS:
        d = np.minimum(d, ((px - np.array(c)) ** 2).sum(axis=2))
    return d < 22 ** 2


def repainted(side, row, x, w, h, scale):
    """The repainted figure over the frame drawn at sheet (x, line - h*scale) w x h sprite px."""
    line = TOP + row * ROW + ROW - 10
    x0, x1 = (x - 4) * UP, (x + w * scale + 4) * UP           # (a little past the frame each side)
    y0, y1 = (line - h * scale - 12) * UP, (line + 4) * UP
    x0 += side * HALF * UP; x1 += side * HALF * UP
    return sheet[y0:y1, x0:x1]


def picture(sprite, paint):
    """The sprite's frame at K times, painted with the repainted figure fitted onto its outline;
    (colours, figure mask)."""
    m = solid(sprite)
    ow, oh = sprite.size
    pic = np.zeros((oh * K, ow * K, 3), np.uint8)
    fig = np.zeros((oh * K, ow * K), bool)
    sb, pb = bbox(m), bbox(~background(paint))
    if sb is None or pb is None:
        return pic, fig
    crop = Image.fromarray(paint[pb[1]:pb[3], pb[0]:pb[2]].astype(np.uint8))
    tw, th = (sb[2] - sb[0]) * K, (sb[3] - sb[1]) * K
    crop = np.asarray(crop.resize((tw, th), Image.LANCZOS)).astype(np.int16)
    pic[sb[1] * K:sb[1] * K + th, sb[0] * K:sb[0] * K + tw] = np.clip(crop, 0, 255)
    fig[sb[1] * K:sb[1] * K + th, sb[0] * K:sb[0] * K + tw] = ~background(crop)
    return pic, fig


def shrink(mask, n):
    for _ in range(n):
        m = mask.copy()
        m[1:, :] &= mask[:-1, :]; m[:-1, :] &= mask[1:, :]; m[:, 1:] &= mask[:, :-1]; m[:, :-1] &= mask[:, 1:]
        mask = m
    return mask


def spread(px, on, passes=64):
    """Colour spread from the figure into the rest, a pixel a pass (then its mean)."""
    px = px.astype(np.float32); on = on.copy()
    for _ in range(passes):
        if on.all():
            break
        acc = np.zeros_like(px); n = np.zeros(on.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            s_on = np.roll(on, (dy, dx), axis=(0, 1)); s_px = np.roll(px, (dy, dx), axis=(0, 1))
            acc += s_px * s_on[..., None]; n += s_on
        new = (~on) & (n > 0)
        px[new] = acc[new] / n[new][:, None]
        on |= new
    if not on.all():
        px[~on] = px[on].mean(axis=0) if on.any() else 0
    return np.clip(px, 0, 255).astype(np.uint8)


def figure(key, sprites, paints, front, back):
    """One figure's texture: front, back and (where the sheet turns) the left and right pictures
    side by side, as Ps2World3D.Kind lays them out."""
    fs, bs = solid(sprites[front]).sum(), solid(sprites[back]).sum()
    if bs < fs * 0.6:                                       # no back picture (the child): the front again
        back = front
    order = [front, back]
    if len(sprites) >= 12 and solid(sprites[7]).any() and solid(sprites[10]).any():
        order += [7, 10]                                    # the middle frames facing left and right
    halves = []
    for c in order:
        pic, fig = picture(sprites[c], paints[c])
        halves.append((pic, shrink(fig, K // 2)))            # (the painted dark rim off)
    pic = np.concatenate([h[0] for h in halves], axis=1)
    on = np.concatenate([h[1] for h in halves], axis=1)
    Image.fromarray(spread(pic, on)).save(os.path.join(out, key.replace(' ', '_') + '.jpg'), quality=90)
    return key


heroes = 8
people = ['young_man', 'young_woman', 'old_man', 'child', 'motavian', 'dezolian', 'esper', 'earthman']
done = []
for side, names in ((0, list(range(heroes))), (1, people)):
    for row, who in enumerate(names):
        if side == 0:
            orig = cells('Ps2Art/party.png.bytes', 12, 8, who)
            g2 = cells('Ps2Gen2/party.png.bytes', 12, 8, who)
            keys, front, back = (f'hero {who}', f'gen2 hero {who}'), 1, 4
        else:
            n = 3 if who == 'earthman' else 12
            orig = cells(f'Ps2Art/sheet_{who}.png.bytes', n, 1, 0)
            g2 = cells(f'Ps2Gen2/people_{who}.png.bytes', n, 1, 0)
            keys = (who, f'gen2 {who}')
            front, back = (4, 1) if n >= 12 else (0, 0)
        x = LEFT
        paints = []
        for c in orig:
            paints.append(repainted(side, row, x, c.width, c.height, 3)); x += c.width * 3
        x += 40
        gpaints = []
        for c in g2:
            gpaints.append(repainted(side, row, x, c.width, c.height, 2)); x += c.width * 2
        done.append(figure(keys[0], orig, paints, front, back))
        done.append(figure(keys[1], g2, gpaints, front, back))
print(len(done), 'figures ->', out)
