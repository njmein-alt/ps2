# gen_3d_grass.py - the 3D mode's meadow: one seamless 2048 px picture of grass, 16 blocks a side
# (128 px a block, four times the original's detail), in the Gen 2 grass block's own colours. The
# game lays it under each 3D town and over the land around it, in place of the grass block over and
# over (which puts the same bush on every square). Not in the original.
#
#   python -I tools/gen_3d_grass.py <repo root>
#
# Writes unity/Assets/PhantasyStar2/Resources/Ps23D/grass.jpg.bytes.
import os
import sys

import numpy as np
from PIL import Image

root = sys.argv[1]
N = 2048                    # the picture, pixels a side
PAD = 40                    # room for tufts across the edges (they are drawn again on the far side)
rng = np.random.default_rng(7)

src = Image.open(os.path.join(root, 'unity/Assets/PhantasyStar2/Resources/Ps2Gen2/blocks_2_5.png.bytes')).convert('RGB')
plain = np.asarray(src.crop((2 * 64, 5 * 64 + 26, 3 * 64, 6 * 64)), dtype=np.float32)   # the grass block without its bush
target = plain.reshape(-1, 3).mean(0)
spread = plain.reshape(-1, 3).std(0)


def noise(n, sigma):
    """Seamless noise n x n, about -1..1, blurred to `sigma` pixels."""
    f = np.fft.fft2(rng.standard_normal((n, n)))
    k = np.fft.fftfreq(n)
    g = np.exp(-2 * (np.pi * sigma) ** 2 * (k[:, None] ** 2 + k[None, :] ** 2))
    a = np.fft.ifft2(f * g).real
    return a / (a.std() * 2.5)


# ---- tufts: a few blades each, drawn 4x over and shrunk, so their edges are smooth -------------
S, SS = 48, 4
yy, xx = np.mgrid[0:S * SS, 0:S * SS].astype(np.float32) / SS


def tuft(blades, tall, yellow):
    colour = np.zeros((S * SS, S * SS, 3), np.float32)
    alpha = np.zeros((S * SS, S * SS), np.float32)
    for _ in range(blades):
        bx, by = S / 2 + rng.normal(0, 3.5), S - 8 + rng.normal(0, 1.2)
        length = tall * rng.uniform(0.6, 1.0)
        angle = rng.normal(0, 0.42)                     # from upright
        bend = rng.normal(0, 0.25)
        width = rng.uniform(1.1, 1.8)
        hue = rng.uniform(-1, 1) * 0.5 + yellow
        root_c = np.array([40, 74, 22]) * rng.uniform(0.85, 1.1)
        tip_c = np.array([168 + 30 * hue, 214 + 6 * hue, 78 - 10 * hue]) * rng.uniform(0.85, 1.05)
        for t in np.linspace(0, 1, 36):
            a = angle + bend * t
            px = bx + np.sin(a) * length * t
            py = by - np.cos(a) * length * t
            r = width * (1 - t) ** 0.7 + 0.15
            d = np.sqrt((xx - px) ** 2 + (yy - py) ** 2)
            m = np.clip(r - d + 0.5, 0, 1)
            if not m.any():
                continue
            c = root_c + (tip_c - root_c) * min(1.0, t * 1.25)
            side = 1 + 0.18 * np.clip((xx - px) / max(r, 0.3), -1, 1)   # a lit edge and a dark edge
            colour = colour * (1 - m[..., None]) + (c[None, None, :] * side[..., None]) * m[..., None]
            alpha = np.maximum(alpha, m)
    # shrink 4x (colour premultiplied by alpha)
    pc = (colour * alpha[..., None]).reshape(S, SS, S, SS, 3).mean((1, 3))
    pa = alpha.reshape(S, SS, S, SS).mean((1, 3))
    return np.where(pa[..., None] > 0, pc / np.maximum(pa[..., None], 1e-6), 0), pa


sprites = [tuft(int(rng.integers(4, 9)), rng.uniform(14, 30), rng.uniform(-0.6, 0.6)) for _ in range(40)]
print('tufts made')

# ---- the ground under the tufts: dark green with grain --------------------------------------
M = N + 2 * PAD
base = np.array([58, 98, 30], np.float32)
grain = noise(N, 0.7) * 18 + noise(N, 3) * 14 + noise(N, 12) * 10
img = base + grain[..., None] * np.array([0.8, 1.0, 0.5], np.float32)
img = np.pad(img, ((PAD, PAD), (PAD, PAD), (0, 0)), mode='wrap').astype(np.float32)

# ---- tufts, back to front, each again across the edges ---------------------------------------
dense = noise(N, 90)                                   # some places thicker than others
stamps = []
for _ in range(24000):
    x, y = (int(v) for v in rng.integers(0, N, 2))
    if rng.random() > 0.72 + 0.28 * dense[y, x]:
        continue
    k = int(rng.integers(0, len(sprites)))
    for ox in (-N, 0, N):
        for oy in (-N, 0, N):
            X, Y = x + ox, y + oy
            if -S < X < N + S and -S < Y < N + S:
                stamps.append((Y, X, k))
stamps.sort()
for Y, X, k in stamps:
    x0, y0 = X - S // 2 + PAD, Y - S + 8 + PAD
    a0, a1, b0, b1 = max(0, y0), min(M, y0 + S), max(0, x0), min(M, x0 + S)
    if a0 >= a1 or b0 >= b1:
        continue
    c, a = sprites[k]
    c, a = c[a0 - y0:a1 - y0, b0 - x0:b1 - x0], a[a0 - y0:a1 - y0, b0 - x0:b1 - x0, None]
    img[a0:a1, b0:b1] *= 1 - 0.25 * np.roll(a, 3, axis=0)          # a soft shade at the tuft's foot
    img[a0:a1, b0:b1] = img[a0:a1, b0:b1] * (1 - a) + c * a
print(len(stamps), 'tufts drawn')
img = img[PAD:PAD + N, PAD:PAD + N]

# ---- broad light and dark patches, a little yellower or bluer here and there ------------------
light = 1 + noise(N, 160) * 0.10 + noise(N, 40) * 0.05
warm = noise(N, 120)
img *= light[..., None]
img[..., 0] += warm * 9
img[..., 2] -= warm * 4

# ---- the Gen 2 grass's own colour and contrast, so it sits beside the town's tiles ------------
mean = img.reshape(-1, 3).mean(0)
std = img.reshape(-1, 3).std(0)
img = (img - mean) * np.minimum(1.6, spread * 1.5 / std) + target


# ---- flowers: small and rare -----------------------------------------------------------------
def dab(x, y, colour, alpha):
    img[y % N, x % N] = img[y % N, x % N] * (1 - alpha) + np.asarray(colour, np.float32) * alpha


for _ in range(70):
    x, y = (int(v) for v in rng.integers(0, N, 2))
    colour = ((250, 246, 228), (252, 224, 92), (238, 168, 200))[int(rng.integers(0, 3))]
    for ang in np.linspace(0, 2 * np.pi, 6)[:-1] + rng.random():
        px, py = x + round(np.cos(ang) * 2.5), y + round(np.sin(ang) * 2)
        for dx in (0, 1):
            for dy in (0, 1):
                dab(px + dx, py + dy, colour, 0.85)
    for dx in (0, 1):
        for dy in (0, 1):
            dab(x + dx, y + dy, (232, 160, 40), 0.95)

out = os.path.join(root, 'unity/Assets/PhantasyStar2/Resources/Ps23D/grass.jpg.bytes')
Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(out, 'JPEG', quality=92, subsampling=0)
print(out, os.path.getsize(out) // 1024, 'KB')
