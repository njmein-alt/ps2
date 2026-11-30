"""gen_gen2_backs.py - the battle backgrounds of the Gen 2 graphics mode: generation:2's battle
rooms, a different one for each place (the original has one background for every battle).

gen2 keeps each room as a pair of pictures in BTLDAT (assets/gen2/BTLDAT/NNNN.png, NNNN odd from
3 to 51, with NNNN+1): the room as seen, in the top 512 x 384 of the first, and the pieces it is
built from below. This cuts the view, at the screen's size (640 x 448), to
unity/Assets/PhantasyStar2/Resources/Ps2Gen2/bback_NNNN.png.bytes; the game picks the room by the
map the battle is on (Ps2Gen2Battle.Background).

    python ps2cs/tools/gen_gen2_backs.py
"""
import os

from PIL import Image

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SRC = os.path.join(repo, 'assets', 'gen2', 'BTLDAT', '%04d.png')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')


def main():
    for n in range(3, 53, 2):
        im = Image.open(SRC % n).convert('RGB').crop((0, 0, 512, 384)).resize((640, 448), Image.LANCZOS)
        im.save(os.path.join(OUT, f'bback_{n:04d}.png.bytes'), 'JPEG', quality=90)
    print('done')


if __name__ == '__main__':
    main()
