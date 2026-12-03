# gen_3d_grass.py - the 3D mode's meadow: one seamless 512 px picture of grass (8 blocks a side)
# in the Gen 2 grass block's own colours, in place of that block repeated (which puts the same
# bush on every square).
#
#   python -I tools/gen_3d_grass.py <repo root>
#
# Writes unity/Assets/PhantasyStar2/Resources/Ps23D/grass.png.bytes. Not in the original.
import os
import sys

import numpy as np
from PIL import Image

root = sys.argv[1]
N = 512
rng = np.random.default_rng(2)

src = Image.open(os.path.join(root, 'unity/Assets/PhantasyStar2/Resources/Ps2Gen2/blocks_2_5.png.bytes')).convert('RGB')
plain = np.asarray(src.crop((2 * 64, 5 * 64 + 26, 3 * 64, 6 * 64)), dtype=np.float32)   # the block's part without the bush
mean = plain.reshape(-1, 3).mean(0)
std = plain.reshape(-1, 3).std(0).mean()


def noise(sigma):
    """Seamless noise, values about -1..1, blurred to `sigma` pixels."""
    f = np.fft.fft2(rng.standard_normal((N, N)))
    k = np.fft.fftfreq(N)
    g = np.exp(-2 * (np.pi * sigma) ** 2 * (k[:, None] ** 2 + k[None, :] ** 2))
    a = np.fft.ifft2(f * g).real
    return a / (a.std() * 2.5)


# brightness: the block's own fine grain, soft mottling, and broad light and dark patches
light = noise(0.8) * std * 2.2 + noise(5) * 9 + noise(24) * 9 + noise(70) * 7
warm = noise(40)                                   # some patches a little yellower, some bluer
img = mean[None, None, :] + light[:, :, None]
img[:, :, 0] += warm * 7
img[:, :, 2] -= warm * 3


def dab(x, y, colour, alpha):
    x %= N; y %= N
    img[y, x] = img[y, x] * (1 - alpha) + np.asarray(colour, dtype=np.float32) * alpha


# blades: short strokes leaning a little, dark at the foot and light at the tip
for _ in range(5200):
    x, y = rng.integers(0, N, 2)
    lean = rng.choice((-1, 0, 0, 1))
    high = int(rng.integers(3, 7))
    shade = rng.uniform(0.55, 0.8)
    for i in range(high):
        t = i / (high - 1)
        c = mean * (shade + t * (1.22 - shade))
        dab(x + (lean * i) // 2, y - i, c, 0.55)

# tufts: a few thicker clumps, never on a grid
for _ in range(46):
    cx, cy = rng.integers(0, N, 2)
    for _ in range(int(rng.integers(9, 16))):
        x = cx + int(rng.normal(0, 3.2)); y = cy + int(rng.normal(0, 1.6))
        lean = rng.choice((-1, 0, 1))
        high = int(rng.integers(5, 10))
        for i in range(high):
            t = i / (high - 1)
            dab(x + (lean * i) // 2, y - i, mean * (0.42 + t * 0.78), 0.8)
    for dx in range(-7, 8):                           # its shadow on the ground
        for dy in range(0, 4):
            if dx * dx / 49.0 + dy * dy / 9.0 < 1: dab(cx + dx + 2, cy + dy + 1, mean * 0.55, 0.22)

# flowers: small and rare
for _ in range(34):
    x, y = rng.integers(0, N, 2)
    colour = ((250, 246, 225), (252, 226, 96), (236, 170, 196))[int(rng.integers(0, 3))]
    for dx, dy in ((0, 0), (1, 0), (0, 1), (-1, 0), (0, -1)): dab(x + dx, y + dy, colour, 0.9 if dx == dy else 0.6)
    dab(x, y, (238, 170, 40), 0.9)

out = os.path.join(root, 'unity/Assets/PhantasyStar2/Resources/Ps23D/grass.png.bytes')
Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(out, 'PNG', optimize=True)
print(out, os.path.getsize(out) // 1024, 'KB')
