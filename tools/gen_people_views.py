"""gen_people_views.py - the Tripo views (front/back/left/right, 1024 px, see-through) of the townspeople for
the t_<key> map models, cut from the right half of the owner's repaint of the original sprites
(Documents/Codex/2026-12-03/create-high-quality-renders-of-each/ps2-3d-people-rerendered-4x.png, not in git).
Standing frames: back 0, front 3, facing left 6 (Tripo "right"), facing right 9 (Tripo "left"); g2* are gen2's.
    python -I tools/gen_people_views.py <repo> <that png> <out dir>
"""
import os, sys
import numpy as np
from PIL import Image, ImageFilter
Image.MAX_IMAGE_PIXELS = None
root, src, out = sys.argv[1], sys.argv[2], sys.argv[3]
os.makedirs(out, exist_ok=True)
R = os.path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources')
UP, TOP, ROW, HALF, LEFT = 4, 130, 252, 1920, 36
sheet = np.asarray(Image.open(src).convert('RGB')).astype(np.int16)
people = ['young_man', 'young_woman', 'old_man', 'child', 'motavian', 'dezolian', 'esper', 'earthman']
def cells(path, n):
    s = Image.open(os.path.join(R, path)).convert('RGBA'); cw = s.width // n
    return [s.crop((c * cw, 0, (c + 1) * cw, s.height)) for c in range(n)]
def paint(row, x, w, h, sc=3):
    line = TOP + row * ROW + ROW - 10
    x0, x1 = (x - 4) * UP + HALF * UP, (x + w * sc + 4) * UP + HALF * UP
    y0, y1 = (line - h * sc - 12) * UP, (line + 4) * UP
    return sheet[y0:y1, x0:x1]
def cut(a):
    bg = np.median(np.concatenate([a[:3].reshape(-1,3), a[:, :3].reshape(-1,3)]), 0)
    near = np.abs(a - bg).sum(2) < 45
    b = np.zeros_like(near); b[0]=near[0]; b[-1]=near[-1]; b[:,0]=near[:,0]; b[:,-1]=near[:,-1]
    while True:
        g = b.copy(); g[1:]|=b[:-1]; g[:-1]|=b[1:]; g[:,1:]|=b[:,:-1]; g[:,:-1]|=b[:,1:]; g &= near
        if (g == b).all(): break
        b = g
    fg = ~b; ys, xs = np.nonzero(fg)
    al = np.asarray(Image.fromarray((fg*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7)))
    im = Image.fromarray(np.dstack([np.clip(a,0,255), al]).astype(np.uint8), 'RGBA')
    return im.crop((xs.min(), ys.min(), xs.max()+1, ys.max()+1))
sheetimg = []
for row, who in enumerate(people):
    n = 3 if who == 'earthman' else 12
    orig = cells(f'Ps2Art/sheet_{who}.png.bytes', n)
    x = LEFT; ps = []
    for c in orig:
        ps.append(paint(row, x, c.width, c.height)); x += c.width * 3
    x += 40
    for c in cells(f'Ps2Gen2/people_{who}.png.bytes', n):
        ps.append(paint(row, x, c.width, c.height, 2)); x += c.width * 2
    views = {'front': 3, 'back': 0, 'right': 6, 'left': 9, 'g2front': 15, 'g2back': 12, 'g2right': 18, 'g2left': 21} if n >= 12 else {'front': 0, 'g2front': 3}
    ims = {}
    for v, i in views.items():
        try: ims[v] = cut(ps[i])
        except ValueError: pass            # (gen2's child has no back picture)
    H = max(im.height for im in ims.values()); s = 900 / H
    row_imgs = []
    for v, im in ims.items():
        im = im.resize((round(im.width*s), round(im.height*s)), Image.LANCZOS)
        can = Image.new('RGBA', (1024, 1024)); can.paste(im, ((1024-im.width)//2, 962-im.height), im)
        can.save(f'{out}/{who}_{v}.png'); row_imgs.append(can)
    sheetimg.append(row_imgs)
S = Image.new('RGB', (8*200, len(people)*200), (255,255,255))
for r, imgs in enumerate(sheetimg):
    for c, im in enumerate(imgs):
        c = c if len(imgs) > 2 else c * 4
        t = im.resize((200,200)); S.paste(t, (c*200, r*200), t)
S.save(f'{out}/sheet.png')
