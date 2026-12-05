"""The 3D mode's models brought nearer the original's pictures, after tools/gen_3d_textures.py:
the flower bed's leaves lighter and half its flowers white (the original's bed is light green
with white and pink flowers).

    python tools/match_2d_colours.py            (from the repo root)
"""
import os
import sys
from PIL import Image


def flower_pot(path):
    im = Image.open(path).convert("RGB")
    px = im.load()
    w, h = im.size
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y]
            if g > r * 1.15 and g > b * 1.3:                      # a leaf: lighter, a little yellower
                px[x, y] = (min(255, round(r * 1.5 + 12)), min(255, round(g * 1.45 + 18)), min(255, round(b * 1.3 + 8)))
            elif r > 150 and r > g * 1.6 and (x // 40 + y // 40) % 2 == 0:   # a flower: every other patch white
                px[x, y] = (250, 246, 246)
            elif r > 150 and r > g * 1.6:                         # the rest pink, as the original's
                px[x, y] = (255, min(255, g + 70), min(255, b + 90))
    im.save(path, quality=90)


if __name__ == "__main__":
    root = sys.argv[1] if len(sys.argv) > 1 else "."
    flower_pot(os.path.join(root, "unity", "Assets", "PhantasyStar2", "Resources", "Ps23D", "b_flower_pot_c.jpg"))
    print("b_flower_pot_c.jpg")
