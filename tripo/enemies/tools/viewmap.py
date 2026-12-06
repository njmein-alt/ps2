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
