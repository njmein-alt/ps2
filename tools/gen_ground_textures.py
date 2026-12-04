"""The 3D mode's ground textures (original graphics): the owner's seamless tiles in
tripo/textures packed into two 4 x 4 grids of 1024 px squares, which Unity imports as
texture arrays (Resources/Ps23D/ground_c.jpg: colour, ground_n.jpg: normal map, OpenGL
convention, linear). Slot order is Ps2World3D's Ground* constants; slot 6 is the walkway
turned a quarter (the original's up-and-down walkway block), slots 13-15 are spare.

    python tools/gen_ground_textures.py            (from the repo root)
"""
import os
import sys
from PIL import Image

SLOTS = ["t_grass", "t_drygrass", "t_paving", "t_ruinpaving", "t_snow", "t_walkway", "t_walkway@90",
         "t_river", "o_grass", "o_grassdirt", "o_desert", "o_sea", "o_deepwater"]
SIZE = 1024


def turned_normal(im):
    """A normal map turned a quarter clockwise: the picture and its vectors (right <- up, up <- -right)."""
    r, g, b = im.rotate(-90, expand=True).split()
    return Image.merge("RGB", (g, r.point(lambda v: 255 - v), b))


def main(root):
    src = os.path.join(root, "tripo", "textures")
    out = os.path.join(root, "unity", "Assets", "PhantasyStar2", "Resources", "Ps23D")
    colour = Image.new("RGB", (SIZE * 4, SIZE * 4), (0, 0, 0))
    normal = Image.new("RGB", (SIZE * 4, SIZE * 4), (128, 128, 255))
    for k, slot in enumerate(SLOTS):
        name, turn = (slot.split("@") + [None])[:2]
        c = Image.open(os.path.join(src, name + ".png")).convert("RGB")
        n = Image.open(os.path.join(src, name + "_normal.png")).convert("RGB")
        if turn:
            c = c.rotate(-90, expand=True)
            n = turned_normal(n)
        at = ((k % 4) * SIZE, (k // 4) * SIZE)     # Unity's flipbook order: left to right, top to bottom
        colour.paste(c.resize((SIZE, SIZE), Image.LANCZOS), at)
        normal.paste(n.resize((SIZE, SIZE), Image.LANCZOS), at)
    colour.save(os.path.join(out, "ground_c.jpg"), quality=86)
    normal.save(os.path.join(out, "ground_n.jpg"), quality=86)
    print("ground_c.jpg, ground_n.jpg:", len(SLOTS), "slots")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
