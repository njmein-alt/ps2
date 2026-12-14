"""gen_3d_textures.py - the 3D mode's colour textures at phone size.

    python -I tools/gen_3d_textures.py <repo root> <work folder>

<work folder> holds the full-size textures tools/gen_3d_models.cjs took out of the Tripo models
(NAME_c.jpg or .png) and their normal maps (NAME_n). Each is written to
unity/Assets/PhantasyStar2/Resources/Ps23D/NAME_c.jpg (NAME_n.jpg) at 1024 x 1024 (the shop
signs at 256, the dungeons' wall-block models at 512); the normal maps are imported linear (their .meta: sRGBTexture 0).
"""
import os
import sys
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
root, work = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
out = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps23D')
for f in sorted(os.listdir(work)):
    name, ext = os.path.splitext(f)
    if not name.endswith(('_c', '_n', '_o')) or ext not in ('.jpg', '.png'):
        continue
    size = 256 if name.startswith('s_') else 512 if name.startswith(('w_', 'e_')) else 1024   # (w_: one a dungeon block; e_: an enemy in a fight)
    im = Image.open(os.path.join(work, f)).convert('RGB')
    im = im.resize((size, size), Image.LANCZOS)
    if name == 'b_dome_orig_c':
        # Tripo's delighting took the domes' white highlights: their cyan came out flat at full
        # brightness, where the light's shading cannot show; a quarter darker
        px = im.load()
        for y in range(size):
            for x in range(size):
                r, g, b = px[x, y]
                if g > 180 and b > 180 and r < 140:
                    px[x, y] = (int(r * 0.72), int(g * 0.74), int(b * 0.76))
    if name == 'g2o_rc_reactor_c':
        # (2026-12-14: Tripo made map 61's reactor warm grey; Gen 2 draws it green-grey, its median
        # (115, 124, 119) against the texture's (121, 119, 111))
        r, g, b = im.split()
        im = Image.merge('RGB', (r.point(lambda v: int(v * 0.95)), g.point(lambda v: min(255, int(v * 1.04))), b.point(lambda v: min(255, int(v * 1.07)))))
    im.save(os.path.join(out, name + '.jpg'), quality=90)
    print(name, im.size)
