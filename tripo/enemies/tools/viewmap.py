"""View-based colour map: base HD views -> twin HD views (same shape, other colours).
viewmap(base_dir, twin_dir, k) -> src Lab centroids, dst Lab, report."""
import numpy as np
from PIL import Image
from recolour_enemy import to_lab

N = 384

def load(p):
    a = np.asarray(Image.open(p).convert("RGB")).astype(np.int16)
    m = (np.abs(a - 255).max(-1) > 18)
    ys, xs = np.where(m)
    box = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
    im = Image.open(p).convert("RGB").crop(box).resize((N, N), Image.BILINEAR)
    mk = Image.fromarray(m.astype(np.uint8) * 255).crop(box).resize((N, N), Image.NEAREST)
    return to_lab(np.asarray(im)), np.asarray(mk) > 0

def kmeans(x, k, it=25, seed=0):
    rng = np.random.default_rng(seed)
    c = x[rng.choice(len(x), k, replace=False)]
    for _ in range(it):
        lab = ((x[:, None] - c[None]) ** 2).sum(-1).argmin(1)
        for j in range(k):
            if (lab == j).any(): c[j] = x[lab == j].mean(0)
    return c, lab

def viewmap(bd, td, k=8):
    B, T, ious = [], [], []
    for v in ("front", "left", "right", "back"):
        bl, bm = load(f"{bd}/{v}.png"); tl, tm = load(f"{td}/{v}.png")
        both = bm & tm
        ious.append(both.sum() / (bm | tm).sum())
        B.append(bl[both]); T.append(tl[both])
    B = np.concatenate(B); T = np.concatenate(T)
    c, lab = kmeans(B[::7].copy(), k)
    lab = ((B[:, None] - c[None]) ** 2).sum(-1).argmin(1)
    dst = np.stack([np.median(T[lab == j], 0) if (lab == j).any() else c[j] for j in range(k)])
    share = np.bincount(lab, minlength=k) / len(lab)
    return c, dst, ious, share


def load_sprite(p):
    a = np.asarray(Image.open(p).convert("RGB")).astype(np.int16)
    m = np.abs(a - np.array([214, 214, 220])).max(-1) > 6
    ys, xs = np.where(m)
    box = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
    im = Image.open(p).convert("RGB").crop(box).resize((N, N), Image.NEAREST)
    mk = Image.fromarray(m.astype(np.uint8) * 255).crop(box).resize((N, N), Image.NEAREST)
    return to_lab(np.asarray(im)), np.asarray(mk) > 0


def spritemap(view_front, sprite, k=8):
    """Base HD front view -> original sprite colours (same shape, front pose)."""
    bl, bm = load(view_front); tl, tm = load_sprite(sprite)
    both = bm & tm
    iou = both.sum() / (bm | tm).sum()
    B, T = bl[both], tl[both]
    c, _ = kmeans(B[::5].copy(), k)
    lab = ((B[:, None] - c[None]) ** 2).sum(-1).argmin(1)
    dst = np.stack([np.median(T[lab == j], 0) if (lab == j).any() else c[j] for j in range(k)])
    share = np.bincount(lab, minlength=k) / len(lab)
    return c, dst, [iou], share


def load_sprite_fit(view_front, sprite):
    """Best placement of the sprite on the view's crop: flip, scale, shift (max mask IoU)."""
    bl, bm = load(view_front)
    a = np.asarray(Image.open(sprite).convert("RGB")).astype(np.int16)
    m = np.abs(a - np.array([214, 214, 220])).max(-1) > 6
    ys, xs = np.where(m)
    box = (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1)
    src = Image.open(sprite).convert("RGB").crop(box)
    msk = Image.fromarray(m.astype(np.uint8) * 255).crop(box)
    best = None
    n = 96
    vm_small = np.asarray(Image.fromarray(bm.astype(np.uint8) * 255).resize((n, n), Image.NEAREST)) > 0
    for flip in (False, True):
        mk = msk.transpose(Image.FLIP_LEFT_RIGHT) if flip else msk
        for sx in np.linspace(0.8, 1.1, 7):
            for sy in np.linspace(0.8, 1.1, 7):
                w, h = max(4, int(n * sx)), max(4, int(n * sy))
                sm = np.asarray(mk.resize((w, h), Image.NEAREST)) > 0
                for ox in range(-6, n - w + 7, 3):
                    for oy in range(-6, n - h + 7, 3):
                        can = np.zeros((n + 12, n + 12), bool)
                        x0, y0 = ox + 6, oy + 6
                        if x0 < 0 or y0 < 0 or x0 + w > n + 12 or y0 + h > n + 12: continue
                        can[y0:y0 + h, x0:x0 + w] = sm
                        c = can[6:6 + n, 6:6 + n]
                        iou = (c & vm_small).sum() / (c | vm_small).sum()
                        if best is None or iou > best[0]: best = (iou, flip, sx, sy, ox, oy)
    iou, flip, sx, sy, ox, oy = best
    k = N / n
    if flip: src, msk = src.transpose(Image.FLIP_LEFT_RIGHT), msk.transpose(Image.FLIP_LEFT_RIGHT)
    w, h = int(n * sx * k), int(n * sy * k)
    big = Image.new("RGB", (N, N), (214, 214, 220)); bigm = Image.new("L", (N, N), 0)
    big.paste(src.resize((w, h), Image.NEAREST), (int(ox * k), int(oy * k)))
    bigm.paste(msk.resize((w, h), Image.NEAREST), (int(ox * k), int(oy * k)))
    return bl, bm, to_lab(np.asarray(big)), np.asarray(bigm) > 0, float(iou), flip


def spritemap2(view_front, sprite, k=8):
    bl, bm, tl, tm, iou, flip = load_sprite_fit(view_front, sprite)
    both = bm & tm
    B, T = bl[both], tl[both]
    c, _ = kmeans(B[::5].copy(), k)
    lab = ((B[:, None] - c[None]) ** 2).sum(-1).argmin(1)
    dst = np.stack([np.median(T[lab == j], 0) if (lab == j).any() else c[j] for j in range(k)])
    share = np.bincount(lab, minlength=k) / len(lab)
    return c, dst, [iou, flip], share
