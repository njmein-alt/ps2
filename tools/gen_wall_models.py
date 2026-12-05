"""gen_wall_models.py - the Blender wall-block models into the game (tripo/textures/wall_models).

    python -I tools/gen_wall_models.py <repo root>

They are small enough as they are: each .glb is copied to
unity/Assets/PhantasyStar2/Resources/Ps23D as w_pipe<block>_<palette>.glb (set 5 blocks 73 and
74, the big pipes) or w_skure_<block>.glb (set 1, the Skure hatch and grating plates), with its
tile (tripo/textures/walls/tiles) beside it as NAME_c.png, the texture the game puts on it.
The six Tripo ones (statues, machinery) go through tools/gen_3d_models.cjs instead.
"""
import csv
import os
import shutil
import sys

root = os.path.abspath(sys.argv[1])
src = os.path.join(root, 'tripo', 'textures', 'wall_models')
tiles = os.path.join(root, 'tripo', 'textures', 'walls', 'tiles')
out = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps23D')
rows = {r['file']: r for r in csv.DictReader(open(os.path.join(root, 'tripo', 'textures', 'walls', 'tiles.csv'), encoding='utf-8'))}
for f in sorted(os.listdir(src)):
    name, ext = os.path.splitext(f)
    if ext != '.glb':
        continue
    r = rows[name]
    to = 'w_pipe%s_%s' % (r['block'], r['palette']) if r['set'] == '5' else 'w_skure_%s' % r['block']
    shutil.copyfile(os.path.join(src, f), os.path.join(out, to + '.glb'))
    shutil.copyfile(os.path.join(tiles, name + '.png'), os.path.join(out, to + '_c.png'))
    print(f, '->', to)
