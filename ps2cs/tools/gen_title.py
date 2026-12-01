"""gen_title.py - the full title screen for both graphics modes.

The original's title (asm GameMode_Title): the two women and the PHANTASY STAR II logo
(assets/screens/title/t-title-screen.png, the planes drawn by tools/screens.py), "(C)SEGA 1989"
at the bottom right (Obj_CopyrightText, sprite at (224, 208)) and the blinking "PUSH START
BUTTON" (Obj_PushStartButton, centred under the logo at y 192), both in the title's own letters
(assets/fonts/f-title-copyright.png, Art_TitleCopyright drawn at 4x). The Gen 2 mode uses
generation:2's title (assets/gen2/MAPDATA/0037.png, which carries its own copyright line) with the
same words, larger, in white, under its logo.

Writes the pictures with and without the words (the game swaps them to blink):
    assets/screens/title/t-title.png, t-title-push.png    (3x, for PS2 > Import Art)
    unity/.../Resources/Ps2Art/screen_title_full.png.bytes, screen_title_full_push.png.bytes
    unity/.../Resources/Ps2Gen2/title_full.png.bytes, title_full_push.png.bytes

    python ps2cs/tools/gen_title.py
"""
import os

from PIL import Image

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
ART = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Art')
GEN2 = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')

# the letters of Art_TitleCopyright, in the order of the sheet's 8 x 8 tiles
LETTERS = ['(C)', 'S', 'E', 'G', 'A', '1', '9', '8', '9', 'P', 'U', 'S', 'H', 'T', 'A', 'R', 'B', 'O', 'N']
PUSH = 'PUSH START BUTTON'


def glyphs():
    sheet = Image.open(os.path.join(repo, 'assets', 'fonts', 'f-title-copyright.png')).convert('RGB')
    bg = sheet.getpixel((0, 0))
    out = {}
    for i, ch in enumerate(LETTERS):
        g = Image.new('RGBA', (8, 8), (0, 0, 0, 0))
        for y in range(8):
            for x in range(8):
                c = sheet.getpixel(((i % 16) * 32 + x * 4 + 1, (i // 16) * 32 + y * 4 + 1))
                if c != bg:
                    g.putpixel((x, y), c + (255,))
        out.setdefault(ch, g)
    return out


def write(img, x, y, text, g, scale=1, white=False):
    for k, ch in enumerate(['(C)'] if text == '(C)' else text):
        if ch == ' ':
            continue
        t = g[ch]
        if white:       # white letters with a dark edge, for gen2's bright picture
            mask = t.split()[3].resize((8 * scale, 8 * scale), Image.NEAREST)
            px = x + k * 8 * scale
            for dy in (-scale, 0, scale):
                for dx in (-scale, 0, scale):
                    img.paste((20, 24, 48, 255), (px + dx, y + dy), mask)
            img.paste((255, 255, 255, 255), (px, y), mask)
        else:
            img.alpha_composite(t.resize((8 * scale, 8 * scale), Image.NEAREST), (x + k * 8 * scale, y))


def main():
    g = glyphs()
    # the original, at the Mega Drive's size
    base = Image.open(os.path.join(repo, 'assets', 'screens', 'title', 't-title-screen.png')).convert('RGBA')
    base = base.resize((320, 224), Image.NEAREST)
    write(base, 224, 208, '(C)', g)
    write(base, 240, 208, 'SEGA', g)
    write(base, 280, 208, '1989', g)
    push = base.copy()
    write(push, 157 - len(PUSH) * 4, 192, PUSH, g)
    for img, name in ((base, 'title'), (push, 'title-push')):
        img.convert('RGB').resize((960, 672), Image.NEAREST).save(os.path.join(repo, 'assets', 'screens', 'title', f't-{name}.png'))
    for img, name in ((base, 'title_full'), (push, 'title_full_push')):
        img.save(os.path.join(ART, f'screen_{name}.png.bytes'), 'PNG')
    manifest = os.path.join(ART, 'manifest.txt')
    lines = open(manifest, encoding='utf-8').read().splitlines()
    for name in ('title_full', 'title_full_push'):
        line = f'screen {name} screen_{name} 1 1 320 224 1 0'
        if line not in lines:
            lines.insert(lines.index('screen title screen_title 1 1 320 224 1 0') + 1 + (name == 'title_full_push'), line)
    open(manifest, 'w', encoding='utf-8', newline='\n').write('\n'.join(lines) + '\n')
    # generation:2's, at its own size (640 x 448)
    gen2 = Image.open(os.path.join(repo, 'assets', 'gen2', 'MAPDATA', '0037.png')).convert('RGBA')
    gen2.convert('RGB').save(os.path.join(GEN2, 'title_full.png.bytes'), 'PNG')
    gpush = gen2.copy()
    write(gpush, 16, 272, PUSH, g, scale=2, white=True)      # under 'generation:2', clear of the people
    gpush.convert('RGB').save(os.path.join(GEN2, 'title_full_push.png.bytes'), 'PNG')
    print('done')


if __name__ == '__main__':
    main()
