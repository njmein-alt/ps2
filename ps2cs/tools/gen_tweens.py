"""gen_tweens.py - in-between sprite frames, made with RIFE v4.25 (frame interpolation).

    python -I ps2cs/tools/gen_tweens.py <repo> <RIFE train_log folder> <jobs file> <cache folder>

The jobs file comes from Unity (PS2 editor tool Ps2TweenJobs.Run): one line per pair of frames
that can follow each other, "sheet cellA cellB dx dy" (where B's cell goes, from A's). For each
pair this makes the pictures 1/8 .. 7/8 of the way from A to B:

 - both frames are put on one canvas, blown up 4x and given to RIFE (Practical-RIFE v4.25, from
   github.com/hzwer/Practical-RIFE; its IFNet_HDv3.py and flownet.pkl are NOT kept in this repo:
   get RIFEv4.25_0919.zip from that page and pass its train_log folder);
 - colour and coverage go through separately (colour over grey, coverage as a grey picture);
 - the result is made pixel art again: shrunk back, a pixel shown where coverage is over half,
   every colour moved to the nearest colour of the two frames.

Writes unity/Assets/PhantasyStar2/Resources/Ps2Tween/tw_SHEET.png.bytes (each sheet's pictures,
packed) and index.txt: "sheet a b k x y w h ox oy" - picture k of pair a->b is at (x, y, w, h) in
the sheet's atlas and goes at (ox, oy) from frame a's top-left. Each pair's result is kept in the
cache folder, so the run can be stopped and started again.
"""
import io
import os
import sys

import numpy as np
import torch
import torch.nn.functional as F
from PIL import Image

STEPS = 8           # pictures k = 1..STEPS-1
UP = 4              # how much the pixels are blown up for the network
torch.set_grad_enabled(False)


def warp(x, flo):
    """Backward warp by a flow field (as Practical-RIFE's model/warplayer.py)."""
    n, _, h, w = flo.shape
    gx = torch.linspace(-1.0, 1.0, w).view(1, 1, 1, w).expand(n, -1, h, -1)
    gy = torch.linspace(-1.0, 1.0, h).view(1, 1, h, 1).expand(n, -1, -1, w)
    grid = torch.cat([gx, gy], 1)
    f = torch.cat([flo[:, 0:1] / ((x.shape[3] - 1.0) / 2.0), flo[:, 1:2] / ((x.shape[2] - 1.0) / 2.0)], 1)
    return F.grid_sample(x, (grid + f).permute(0, 2, 3, 1), mode='bilinear', padding_mode='border', align_corners=True)


def load_net(model_dir):
    # the network is the model's own IFNet_HDv3.py (plain layer definitions), its one import of
    # Practical-RIFE's warp pointed at the copy above; the weights load in weights-only mode
    src = open(os.path.join(model_dir, 'IFNet_HDv3.py'), encoding='utf-8').read()
    src = src.replace('from model.warplayer import warp', '')
    ns = {'warp': warp, '__name__': 'ifnet'}
    exec(compile(src, 'IFNet_HDv3.py', 'exec'), ns)
    net = ns['IFNet']()
    state = torch.load(os.path.join(model_dir, 'flownet.pkl'), map_location='cpu', weights_only=True)
    net.load_state_dict({k.replace('module.', ''): v for k, v in state.items()}, strict=False)
    net.eval()
    return net


def run(net, pics0, pics1, times):
    """pics0/pics1: lists of HxWx3 float arrays; every picture at every time, in one batch.
    Returns out[p][t] as HxWx3 arrays."""
    h, w = pics0[0].shape[:2]
    H, W = h * UP, w * UP
    ph, pw = (H + 63) // 64 * 64, (W + 63) // 64 * 64

    def tens(x):
        t = torch.from_numpy(np.ascontiguousarray(x.transpose(2, 0, 1))).float()[None]
        t = F.interpolate(t, scale_factor=UP, mode='nearest')
        return F.pad(t, (0, pw - W, 0, ph - H), mode='replicate')
    a = torch.cat([tens(p) for p in pics0 for _ in times])
    b = torch.cat([tens(p) for p in pics1 for _ in times])
    ts = torch.tensor([t for _ in pics0 for t in times], dtype=torch.float32).view(-1, 1, 1, 1)
    _, _, merged = net(torch.cat((a, b), 1), ts, [16, 8, 4, 2, 1])
    m = F.avg_pool2d(merged[-1][:, :, :H, :W], UP).clamp(0, 1).permute(0, 2, 3, 1).numpy()
    n = len(times)
    return [[m[p * n + i] for i in range(n)] for p in range(len(pics0))]


def tween(net, a, b, times):
    """a, b: RGBA uint8 canvases. Returns RGBA uint8 pictures, one per time."""
    a = a.astype(np.float32) / 255
    b = b.astype(np.float32) / 255
    grey = np.float32(0.5)
    ca = a[..., :3] * a[..., 3:] + grey * (1 - a[..., 3:])
    cb = b[..., :3] * b[..., 3:] + grey * (1 - b[..., 3:])
    colours, alphas = run(net, [ca, np.repeat(a[..., 3:], 3, 2)], [cb, np.repeat(b[..., 3:], 3, 2)], times)
    pal = np.unique(np.concatenate([a[..., :3][a[..., 3] > 0.5], b[..., :3][b[..., 3] > 0.5]]), axis=0)
    res = []
    for c, al in zip(colours, alphas):
        on = al.mean(2) > 0.5
        o = np.zeros(c.shape[:2] + (4,), np.uint8)
        if len(pal) and on.any():
            d = ((c[on][:, None, :] - pal[None, :, :]) ** 2).sum(2)
            o[on, :3] = np.round(pal[d.argmin(1)] * 255).astype(np.uint8)
            o[on, 3] = 255
        res.append(o)
    return res


def read_png_bytes(path):
    return np.array(Image.open(io.BytesIO(open(path, 'rb').read())).convert('RGBA'))


def main(repo, model_dir, jobs_file, cache):
    art = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Art')
    out_dir = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Tween')
    os.makedirs(out_dir, exist_ok=True)
    os.makedirs(cache, exist_ok=True)
    sheets = {}
    for line in open(os.path.join(art, 'manifest.txt'), encoding='utf-8'):
        f = line.split()
        if len(f) >= 9 and f[0] == 'sheet':
            sheets[f[1]] = (f[2], int(f[3]), int(f[5]), int(f[6]))
    jobs = []
    for line in open(jobs_file, encoding='utf-8'):
        f = line.split()
        if len(f) == 5 and not f[0].startswith('#') and f[0] in sheets:
            jobs.append((f[0], int(f[1]), int(f[2]), int(f[3]), int(f[4])))
    times = [k / STEPS for k in range(1, STEPS)]
    net = None
    pictures = {}                    # sheet -> list of (a, b, k, picture, ox, oy)
    loaded = {}
    for n, (key, ca, cb, dx, dy) in enumerate(jobs):
        cpath = os.path.join(cache, '%s_%d_%d_%d_%d.npz' % (key, ca, cb, dx, dy))
        if os.path.exists(cpath):
            z = np.load(cpath)
            pics, offs = [z['p%d' % i] for i in range(len(times))], z['offs']
        else:
            if net is None:
                net = load_net(model_dir)
            if key not in loaded:
                loaded[key] = read_png_bytes(os.path.join(art, sheets[key][0] + '.png.bytes'))
            img = loaded[key]
            cols, cw, ch = sheets[key][1], sheets[key][2], sheets[key][3]
            cell = lambda c: img[(c // cols) * ch:(c // cols) * ch + ch, (c % cols) * cw:(c % cols) * cw + cw]
            x0, y0 = min(0, dx), min(0, dy)
            W, H = max(cw, dx + cw) - x0, max(ch, dy + ch) - y0
            A = np.zeros((H, W, 4), np.uint8)
            B = np.zeros((H, W, 4), np.uint8)
            A[-y0:-y0 + ch, -x0:-x0 + cw] = cell(ca)
            B[dy - y0:dy - y0 + ch, dx - x0:dx - x0 + cw] = cell(cb)
            pics, offs = [], []
            for p in tween(net, A, B, times):
                ys, xs = np.nonzero(p[..., 3])
                if len(xs) == 0:
                    pics.append(np.zeros((0, 0, 4), np.uint8)); offs.append((0, 0)); continue
                pics.append(p[ys.min():ys.max() + 1, xs.min():xs.max() + 1])
                offs.append((xs.min() + x0, ys.min() + y0))
            offs = np.array(offs)
            np.savez_compressed(cpath, offs=offs, **{'p%d' % i: q for i, q in enumerate(pics)})
        for i, p in enumerate(pics):
            if p.size:
                pictures.setdefault(key, []).append((ca, cb, i + 1, p, int(offs[i][0]), int(offs[i][1])))
        if n % 50 == 0 or n == len(jobs) - 1:
            print('%d/%d %s %d->%d' % (n + 1, len(jobs), key, ca, cb), flush=True)

    # pack each sheet's pictures in rows (tallest first) into one atlas
    index = ['# sheet a b k x y w h ox oy (gen_tweens.py, RIFE v4.25)']
    for name in os.listdir(out_dir):
        if name.startswith('tw_') and name.endswith('.png.bytes'):
            os.remove(os.path.join(out_dir, name))
    total = 0
    for key in sorted(pictures):
        items = sorted(pictures[key], key=lambda it: -it[3].shape[0])
        width = max(256, max(it[3].shape[1] for it in items))
        area = sum(it[3].shape[0] * it[3].shape[1] for it in items)
        width = max(width, int((area ** 0.5) * 1.1))
        x = y = row = 0
        places = []
        for it in items:
            h, w = it[3].shape[:2]
            if x + w > width:
                x, y, row = 0, y + row, 0
            places.append((x, y))
            x += w
            row = max(row, h)
        atlas = np.zeros((y + row, width, 4), np.uint8)
        for it, (px, py) in zip(items, places):
            h, w = it[3].shape[:2]
            atlas[py:py + h, px:px + w] = it[3]
            index.append('%s %d %d %d %d %d %d %d %d %d' % (key, it[0], it[1], it[2], px, py, w, h, it[4], it[5]))
        buf = io.BytesIO()
        Image.fromarray(atlas).save(buf, 'PNG', optimize=True)
        open(os.path.join(out_dir, 'tw_%s.png.bytes' % key), 'wb').write(buf.getvalue())
        total += len(buf.getvalue())
    open(os.path.join(out_dir, 'index.txt'), 'w', encoding='utf-8', newline='\n').write('\n'.join(index) + '\n')
    print('%d pictures for %d sheets, %d KB' % (len(index) - 1, len(pictures), total // 1024))


if __name__ == '__main__':
    main(*sys.argv[1:5])
