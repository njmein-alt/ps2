"""gen_title_hi.py - the title screens at high resolution, for both graphics modes.

The two titles (the original's, Resources/Ps2Art/screen_title_full, and generation:2's,
assets/gen2/MAPDATA/0037) were enlarged by Tripo Studio's image upscaler to 4096 x 2880
(assets/upscaled/title-original-4096.jpg, title-gen2-4096.jpg). This makes what the game draws over
the low-resolution picture (Ps2Art.TitleHi, Ps2TestScene):

    unity/.../Resources/Ps2Hi/title_full.jpg.bytes      the original's, 2048 x 1440
    unity/.../Resources/Ps2Hi/g2_title_full.jpg.bytes   generation:2's, 2048 x 1440
    unity/.../Resources/Ps2Hi/push.png.bytes, g2_push.png.bytes
                                                        PUSH START BUTTON, laid over it while it blinks
                                                        on (gen_title.py's places, in the original's
                                                        8 x 8 letters, enlarged pixel for pixel)

The upscaler blurs the original's small letters ((C)SEGA 1989): they are painted over with the
starfield under them, mirrored, and drawn again from the letters themselves.

    python ps2cs/tools/gen_title_hi.py
"""
import os
import sys

from PIL import Image, ImageOps

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
sys.path.insert(0, os.path.dirname(__file__))
import gen_title as T       # noqa: E402  (the letters and the words' places)

OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Hi')
SIZE = (2048, 1440)


def letters(img, g, x, y, text, k, white=False):
    """The title's letters, each 8 x 8 enlarged k times (whole pixels), at (x, y) in img's pixels."""
    n = int(round(8 * k))
    for i, ch in enumerate(['(C)'] if text == '(C)' else text):
        if ch == ' ':
            continue
        t = g[ch].resize((n, n), Image.NEAREST)
        px = int(round(x + i * 8 * k))
        if white:
            mask = t.split()[3]
            e = max(1, n // 8)
            for dy in (-e, 0, e):
                for dx in (-e, 0, e):
                    img.paste((20, 24, 48, 255), (px + dx, y + dy), mask)
            img.paste((255, 255, 255, 255), (px, y), mask)
        else:
            img.alpha_composite(t, (px, int(round(y))))


def main():
    os.makedirs(OUT, exist_ok=True)
    g = T.glyphs()
    # the original's: 320 x 224 -> 4096 x 2880 (12.8 times)
    big = Image.open(os.path.join(repo, 'assets', 'upscaled', 'title-original-4096.jpg')).convert('RGBA')
    k = big.width / 320
    # (C)SEGA 1989 at (224, 208), 88 x 8: covered with the starfield just under it (y 216-224), mirrored
    x0, y0, x1, y1 = int(222 * k), int(206 * k), int(314 * k), int(216 * k)
    band = big.crop((x0, int(216 * k), x1, int(224 * k)))
    cover = Image.new('RGBA', (x1 - x0, y1 - y0))
    for y in range(0, y1 - y0, band.height):
        part = band if (y // band.height) % 2 else ImageOps.flip(band)
        cover.paste(part, (0, y))
    big.paste(cover, (x0, y0))
    letters(big, g, 224 * k, 208 * k, '(C)', k)
    letters(big, g, 240 * k, 208 * k, 'SEGA', k)
    letters(big, g, 280 * k, 208 * k, '1989', k)
    big.convert('RGB').resize(SIZE, Image.LANCZOS).save(os.path.join(OUT, 'title_full.jpg.bytes'), 'JPEG', quality=92)
    # generation:2's (its own copyright line is part of the picture)
    g2 = Image.open(os.path.join(repo, 'assets', 'upscaled', 'title-gen2-4096.jpg')).convert('RGB')
    g2.resize(SIZE, Image.LANCZOS).save(os.path.join(OUT, 'g2_title_full.jpg.bytes'), 'JPEG', quality=92)
    # PUSH START BUTTON: the original's at (157 - 68, 192), 136 x 8 in 320 x 224, here 8 times larger;
    # gen2's at (16, 272) of 640 x 448, its letters 16 x 16 with a dark edge, here 4 times larger
    n = len(T.PUSH)
    push = Image.new('RGBA', (n * 64, 64))
    letters(push, g, 0, 0, T.PUSH, 8)
    push.save(os.path.join(OUT, 'push.png.bytes'), 'PNG')
    e = 8                                           # the edge, around the letters
    gp = Image.new('RGBA', (n * 64 + 2 * e, 64 + 2 * e))
    letters(gp, g, e, e, T.PUSH, 8, white=True)
    gp.save(os.path.join(OUT, 'g2_push.png.bytes'), 'PNG')
    print('done')


if __name__ == '__main__':
    main()
