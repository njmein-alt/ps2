"""Shift the team colour in a Tripo GLB's base-colour texture to the game's exact palette colour.

python -I hz_recolor.py <in.glb> <out.glb> red|blue [--measure]

Only strongly saturated pixels whose hue is close to the model's own main team hue are changed
(soft mask, so no hard edges): each is pulled to the nearest palette shade (main red #FF0000 or
orange highlight #FF6D00; main blue #0000FF or light-blue highlight #006DFF), saturation is pushed
towards full, and the main team colour is brightened towards 255. Shading, highlights of other hues, greys, yellows and cyans
stay as they are. The GLB is rewritten with the new JPEG; all other data is copied unchanged.
"""
import io, json, struct, sys
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
TARGET = {'red': 0.0, 'blue': 240.0}


def read_glb(p):
    d = open(p, 'rb').read()
    jl = struct.unpack('<I', d[12:16])[0]
    js = json.loads(d[20:20 + jl])
    b0 = 20 + jl
    bl = struct.unpack('<I', d[b0:b0 + 4])[0]
    return js, bytearray(d[b0 + 8:b0 + 8 + bl])


def write_glb(p, js, binb):
    j = json.dumps(js, separators=(',', ':')).encode()
    j += b' ' * (-len(j) % 4)
    binb = bytes(binb) + b'\0' * (-len(binb) % 4)
    total = 12 + 8 + len(j) + 8 + len(binb)
    with open(p, 'wb') as f:
        f.write(struct.pack('<III', 0x46546C67, 2, total))
        f.write(struct.pack('<II', len(j), 0x4E4F534A)); f.write(j)
        f.write(struct.pack('<II', len(binb), 0x004E4942)); f.write(binb)


def team_mask_stats(rgb, team):
    a = rgb.reshape(-1, 3).astype(np.float32)
    r, g, b = a[:, 0], a[:, 1], a[:, 2]
    mx = a.max(1); mn = a.min(1); sat = (mx - mn) / np.maximum(mx, 1)
    if team == 'red':
        m = (sat > 0.5) & (mx > 60) & (r > g * 1.6) & (r > b * 1.6) & (g < 0.45 * r)
    else:
        m = (sat > 0.5) & (mx > 60) & (b > r * 1.4) & (b > g * 1.2)
    s = a[m]; L = s.mean(1)
    return np.median(s[L >= np.percentile(L, 60)], 0)


def hsv(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx = a.max(-1); mn = a.min(-1); c = mx - mn
    h = np.zeros_like(mx)
    nz = c > 1e-6
    rm = nz & (mx == r); gm = nz & (mx == g) & ~rm; bm = nz & ~rm & ~gm
    h[rm] = ((g - b)[rm] / c[rm]) % 6
    h[gm] = (b - r)[gm] / c[gm] + 2
    h[bm] = (r - g)[bm] / c[bm] + 4
    return h * 60, np.where(mx > 0, c / np.maximum(mx, 1e-6), 0), mx


def rgb_from_hsv(h, s, v):
    h = (h % 360) / 60; i = np.floor(h); f = h - i
    p = v * (1 - s); q = v * (1 - s * f); t = v * (1 - s * (1 - f))
    i = i.astype(np.int32) % 6
    out = np.empty(h.shape + (3,), np.float32)
    for k, (R, G, B) in enumerate(((v, t, p), (q, v, p), (p, v, t), (p, q, v), (t, p, v), (v, p, q))):
        m = i == k
        out[..., 0][m] = R[m]; out[..., 1][m] = G[m]; out[..., 2][m] = B[m]
    return out


# Palette anchors per team: (hue from, hue to, palette hue, scale brightness?)
# red: main red #FF0000 (0) and the orange highlight #FF6D00 (26); blue: main blue #0000FF (240) and
# the light-blue highlight #006DFF (214). Pixels are pulled to the anchor whose band they are in.
ANCHORS = {'red': [(-25, 18, 0.0, True), (18, 40, 26.0, False)],
           'blue': [(225, 275, 240.0, True), (186, 225, 214.0, False)]}


def band_weight(h, lo, hi):
    d_lo = (h - lo + 180) % 360 - 180; d_hi = (hi - h + 180) % 360 - 180
    return np.clip(d_lo / 4 + 0.5, 0, 1) * np.clip(d_hi / 4 + 0.5, 0, 1)


def recolor(img, team):
    a = np.asarray(img.convert('RGB'))
    small = np.asarray(img.convert('RGB').resize((1024, 1024))).astype(np.float32) / 255
    h, s, v = hsv(small)
    lo, hi, tgt, _ = ANCHORS[team][0]
    m = (band_weight(h, lo, hi) > 0.5) & (s > 0.55) & (v > 0.25)
    v0 = float(np.percentile(v[m], 75)) if m.any() else 1.0
    h0 = float(np.median(h[m])) if m.any() else tgt
    k = float(np.clip(1.0 / max(v0, 1e-3), 1.0, 1.3))
    out = np.empty_like(a)
    for y in range(0, a.shape[0], 512):
        blk = a[y:y + 512].astype(np.float32) / 255
        h, s, v = hsv(blk)
        base = np.clip((s - 0.35) / 0.2, 0, 1) * np.clip((v - 0.12) / 0.1, 0, 1)
        h2, s2, v2 = h.copy(), s.copy(), v.copy()
        for lo, hi, tgt, scale in ANCHORS[team]:
            w = base * band_weight(h, lo, hi)
            dh = (tgt - h + 180) % 360 - 180
            h2 = h2 + dh * w
            s2 = s2 + (1 - s) * 0.5 * w
            if scale:
                v2 = np.minimum(1, v2 * (1 + (k - 1) * w))
        out[y:y + 512] = np.clip(rgb_from_hsv(h2, s2, v2) * 255 + 0.5, 0, 255).astype(np.uint8)
    return Image.fromarray(out), h0, v0, k


def main():
    src, dst, team = sys.argv[1], sys.argv[2], sys.argv[3]
    js, binb = read_glb(src)
    mat = js['materials'][0]
    ii = js['textures'][mat['pbrMetallicRoughness']['baseColorTexture']['index']]['source']
    bvi = js['images'][ii]['bufferView']; bv = js['bufferViews'][bvi]
    assert bv.get('buffer', 0) == 0
    o0, l0 = bv.get('byteOffset', 0), bv['byteLength']
    img = Image.open(io.BytesIO(bytes(binb[o0:o0 + l0])))
    new, h0, v0, k = recolor(img, team)
    buf = io.BytesIO(); new.save(buf, 'JPEG', quality=93, subsampling=0); nb = buf.getvalue()
    pad_old = l0 + (-l0 % 4); pad_new = len(nb) + (-len(nb) % 4)
    delta = pad_new - pad_old
    binb = binb[:o0] + nb + b'\0' * (pad_new - len(nb)) + binb[o0 + pad_old:]
    bv['byteLength'] = len(nb)
    for v in js['bufferViews']:
        if v.get('buffer', 0) == 0 and v is not bv and v.get('byteOffset', 0) > o0:
            v['byteOffset'] += delta
        e = v.get('extensions', {}).get('EXT_meshopt_compression')
        if e and e.get('buffer', 0) == 0 and e.get('byteOffset', 0) > o0:
            e['byteOffset'] += delta
    js['buffers'][0]['byteLength'] += delta
    write_glb(dst, js, binb)
    print(f'{src}: main hue {h0:.0f} -> {TARGET[team]:.0f}, brightness {v0:.2f} x{k:.2f}, '
          f'texture {l0} -> {len(nb)} bytes')


if __name__ == '__main__':
    main()
