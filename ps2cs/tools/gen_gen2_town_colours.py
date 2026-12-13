"""gen_gen2_town_colours.py - the Gen 2 town models' colours matched to gen2's 2D pictures.

    python -I ps2cs/tools/gen_gen2_town_colours.py <repo root> [check folder] [strength]

Each g2_ building model's colour texture (Resources/Ps23D/<model>_c.jpg, written by
tools/gen_3d_textures.py) is moved towards the colours of the building in gen2's town picture it
stands for (the picture each kind is matched by, KINDS in gen_gen2_town3d.py; GrabCut keeps the
building's own pixels): in Lab, every channel's mean and spread made the picture's, by `strength`
(0.8: most of the way, the models' own shading kept a little). Run it again after gen_3d_textures.py
remakes the textures; on a texture already matched it changes next to nothing.
"""
import ast
import io
import os
import sys

import cv2
import numpy as np
from PIL import Image

root = os.path.abspath(sys.argv[1])
check = sys.argv[2] if len(sys.argv) > 2 and sys.argv[2] else None
strength = float(sys.argv[3]) if len(sys.argv) > 3 else 0.8
G = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Gen2')
M = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps23D')

# KINDS, as the town tool has it
src = open(os.path.join(root, 'ps2cs', 'tools', 'gen_gen2_town3d.py'), encoding='utf-8').read()
tree = ast.parse(src)
KINDS = next(ast.literal_eval(n.value) for n in tree.body
             if isinstance(n, ast.Assign) and getattr(n.targets[0], 'id', '') == 'KINDS')


def lab_stats(lab, mask):
    px = lab[mask > 0].reshape(-1, 3)
    return px.mean(0), px.std(0) + 1e-3


for k, ((field, x0, y0, x1, y1), model) in sorted(KINDS.items()):
    with open(os.path.join(G, f'field_{field}.png.bytes'), 'rb') as f:
        pic = np.array(Image.open(io.BytesIO(f.read())).convert('RGB'))[y0:y1, x0:x1]
    # the building's own pixels
    bgr = cv2.cvtColor(pic, cv2.COLOR_RGB2BGR)
    gm = np.zeros(pic.shape[:2], np.uint8)
    bm, fm = np.zeros((1, 65), np.float64), np.zeros((1, 65), np.float64)
    cv2.grabCut(bgr, gm, (3, 3, pic.shape[1] - 6, pic.shape[0] - 6), bm, fm, 5, cv2.GC_INIT_WITH_RECT)
    own = np.where((gm == cv2.GC_FGD) | (gm == cv2.GC_PR_FGD), 255, 0).astype(np.uint8)
    want_m, want_s = lab_stats(cv2.cvtColor(pic, cv2.COLOR_RGB2LAB).astype(np.float32), own)

    path = os.path.join(M, f'{model}_c.jpg')
    tex = np.array(Image.open(path).convert('RGB'))
    lab = cv2.cvtColor(tex, cv2.COLOR_RGB2LAB).astype(np.float32)
    used = (tex.max(axis=2) > 40).astype(np.uint8)          # (not the texture's empty gaps)
    have_m, have_s = lab_stats(lab, used)
    moved = (lab - have_m) / have_s * want_s + want_m
    out = lab + (moved - lab) * strength
    out = cv2.cvtColor(np.clip(out, 0, 255).astype(np.uint8), cv2.COLOR_LAB2RGB)
    out[used == 0] = tex[used == 0]
    Image.fromarray(out).save(path, quality=92)
    print(k, model, 'L/a/b mean', np.round(have_m, 1), '->', np.round(want_m, 1))
    if check:
        os.makedirs(check, exist_ok=True)
        a = Image.fromarray(tex).resize((256, 256))
        b = Image.fromarray(out).resize((256, 256))
        c = Image.fromarray(pic)
        c.thumbnail((256, 256))
        o = Image.new('RGB', (768, 256), (255, 255, 255))
        o.paste(a, (0, 0)); o.paste(b, (256, 0)); o.paste(c, (512, 0))
        o.save(os.path.join(check, f'colour_{k}.jpg'))
