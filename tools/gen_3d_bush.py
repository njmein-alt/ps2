# gen_3d_bush.py - the 3D mode's bush leaves: one seamless 512 px picture of small leaves, in the
# colours of the Gen 2 bush block (0x7D). The game wraps it round the 3D bushes it builds in
# Ps2World3D (Bush), from three sides at once, so it needs no seams. Not in the original.
#
#   python -I tools/gen_3d_bush.py <repo root>
#
# Writes unity/Assets/PhantasyStar2/Resources/Ps23D/bush.jpg.bytes.
import os
import sys

import numpy as np
from PIL import Image

root = sys.argv[1]
N = 512
PAD = 24
rng = np.random.default_rng(11)

# the bush block's own bush pixels (not its grass, not its grey edge): their colour and spread
src = np.asarray(Image.open(os.path.join(root, 'unity/Assets/PhantasyStar2/Resources/Ps2Gen2/blocks_2_5.png.bytes')).convert('RGBA')).astype(np.float32)
b = 0x7D
blk = src[1024 + (b >> 4) * 64:1024 + (b >> 4) * 64 + 64, (b & 15) * 64:(b & 15) * 64 + 64]
r, g, bl, a = (blk[..., i] for i in range(4))
grass = (abs(r - 120) < 42) & (abs(g - 176) < 40) & (abs(bl - 58) < 30) & (g > r * 1.25)
ledge = (bl > r * 0.72) & (bl > 60)
leafy = (a > 0) & ~grass & ~ledge
leafy[:, :18] = False                                   # the dark line down the block's left
px = blk[leafy][:, :3]
target, spread = px.mean(0), px.std(0)
print('bush colour', target.round(), 'spread', spread.round())


def noise(n, sigma):
    f = np.fft.fft2(rng.standard_normal((n, n)))
    k = np.fft.fftfreq(n)
    gk = np.exp(-2 * (np.pi * sigma) ** 2 * (k[:, None] ** 2 + k[None, :] ** 2))
    out = np.fft.ifft2(f * gk).real
    return out / (out.std() * 2.5)


# ---- leaves: drawn 4x over and shrunk ----------------------------------------------------------
S, SS = 20, 4
yy, xx = np.mgrid[0:S * SS, 0:S * SS].astype(np.float32) / SS - S / 2


def leaf():
    ang = rng.uniform(0, np.pi)
    length, width = rng.uniform(5.5, 8.5), rng.uniform(2.4, 3.4)
    u = xx * np.cos(ang) + yy * np.sin(ang)             # along the leaf
    v = -xx * np.sin(ang) + yy * np.cos(ang)
    t = np.clip(u / length + 0.5, 0, 1)
    half = width * np.sin(np.pi * t) ** 0.8 / 2         # pointed at both ends
    m = np.clip((half - np.abs(v)) * 1.5 + 0.5, 0, 1) * (np.abs(u) < length / 2)
    tone = rng.uniform(0.75, 1.25)
    light = 0.85 + 0.35 * (-(xx + yy) / S)               # lit from the top left
    light = light - 0.25 * np.exp(-(v / 0.35) ** 2) * (np.abs(u) < length * 0.4)   # the middle vein
    light = light + 0.15 * np.clip(v / max(width, 1), -1, 1) * np.sign(np.cos(ang))
    c = np.array([70, 112, 34], np.float32) * tone
    colour = c[None, None, :] * light[..., None]
    pc = (colour * m[..., None]).reshape(S, SS, S, SS, 3).mean((1, 3))
    pa = m.reshape(S, SS, S, SS).mean((1, 3))
    return np.where(pa[..., None] > 0, pc / np.maximum(pa[..., None], 1e-6), 0), pa


sprites = [leaf() for _ in range(60)]

M = N + 2 * PAD
img = np.array([20, 38, 10], np.float32) + noise(N, 2)[..., None] * np.array([8, 12, 4], np.float32)
img = np.pad(img, ((PAD, PAD), (PAD, PAD), (0, 0)), mode='wrap').astype(np.float32)
depth = noise(N, 30)                                    # clumps: some leaves nearer the light
stamps = []
for _ in range(16000):
    x, y = (int(v) for v in rng.integers(0, N, 2))
    k = int(rng.integers(0, len(sprites)))
    for ox in (-N, 0, N):
        for oy in (-N, 0, N):
            X, Y = x + ox, y + oy
            if -S < X < N + S and -S < Y < N + S:
                stamps.append((depth[y, x] + rng.normal(0, 0.15), Y, X, k))
stamps.sort()                                           # the deeper leaves first, the shade between
for d, Y, X, k in stamps:
    x0, y0 = X - S // 2 + PAD, Y - S // 2 + PAD
    a0, a1, b0, b1 = max(0, y0), min(M, y0 + S), max(0, x0), min(M, x0 + S)
    if a0 >= a1 or b0 >= b1:
        continue
    c, al = sprites[k]
    c, al = c[a0 - y0:a1 - y0, b0 - x0:b1 - x0], al[a0 - y0:a1 - y0, b0 - x0:b1 - x0, None]
    shade = 0.75 + 0.35 * np.clip(d, -1, 1)
    img[a0:a1, b0:b1] *= 1 - 0.35 * np.roll(np.roll(al, 2, axis=0), 1, axis=1)   # each leaf's shadow
    img[a0:a1, b0:b1] = img[a0:a1, b0:b1] * (1 - al) + c * shade * al
img = img[PAD:PAD + N, PAD:PAD + N]
img *= (1 + noise(N, 60) * 0.12)[..., None]

# the Gen 2 bush's own colour and contrast
mean, std = img.reshape(-1, 3).mean(0), img.reshape(-1, 3).std(0)
img = (img - mean) * np.minimum(1.8, spread * 1.1 / std) + target

out = os.path.join(root, 'unity/Assets/PhantasyStar2/Resources/Ps23D/bush.jpg.bytes')
Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(out, 'JPEG', quality=92, subsampling=0)
print(out, os.path.getsize(out) // 1024, 'KB')
