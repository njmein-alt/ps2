"""The Dezolis overworld's skins for the overland models: the Motavia peak and pines recoloured
for the snow (unity/.../Resources/Ps23D/o_mountain_snow_c.jpg, o_pines_snow_c.jpg). The models
and their normal maps are shared.

    python tools/gen_snow_skins.py
"""
import os
import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "PhantasyStar2", "Resources", "Ps23D")


def ramp(lum, stops):
    """lum (0..1) through colour stops [(at, (r, g, b)), ...]."""
    out = np.zeros(lum.shape + (3,), np.float32)
    xs = [s[0] for s in stops]
    for i in range(3):
        out[..., i] = np.interp(lum, xs, [s[1][i] for s in stops])
    return out


def lum_of(a):
    l = a[..., 0] * 0.3 + a[..., 1] * 0.59 + a[..., 2] * 0.11
    lo, hi = np.percentile(l, 2), np.percentile(l, 98)
    return np.clip((l - lo) / max(1e-4, hi - lo), 0, 1)


def mountain():
    a = np.asarray(Image.open(os.path.join(ROOT, "o_mountain_c.jpg")).convert("RGB"), np.float32) / 255
    l = lum_of(a)
    # the original's snow peaks: blue-grey rock in the shade, white snow in the light
    c = ramp(l, [(0, (52, 78, 112)), (0.35, (98, 130, 168)), (0.6, (176, 200, 226)), (0.8, (232, 242, 252)), (1, (255, 255, 255))])
    Image.fromarray(c.astype(np.uint8)).save(os.path.join(ROOT, "o_mountain_snow_c.jpg"), quality=88)


def pines():
    a = np.asarray(Image.open(os.path.join(ROOT, "o_pines_c.jpg")).convert("RGB"), np.float32) / 255
    l = lum_of(a)
    # dark firs, their lightest needles under snow
    c = ramp(l, [(0, (6, 40, 30)), (0.45, (10, 96, 52)), (0.7, (40, 140, 84)), (0.84, (190, 222, 226)), (1, (250, 253, 255))])
    Image.fromarray(c.astype(np.uint8)).save(os.path.join(ROOT, "o_pines_snow_c.jpg"), quality=88)


if __name__ == "__main__":
    mountain()
    pines()
    print("wrote the snow skins")
