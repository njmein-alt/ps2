"""Recolour a Tripo enemy model into a palette twin, for free.
Usage: python -I rc.py in.glb out.glb base_sprite.png twin_sprite.png [sigma]
in.glb must be decoded (no meshopt): gltf-transform copy first.
Maps each base sprite colour to the twin colour at the same pixels, then shifts
every texel of the base-colour texture by a soft (Lab-distance weighted) mix of
those shifts, so the HD shading survives. Prints the palette map and a purity
check; purity < 0.9 on a big colour means the twin has a different pattern."""
import io, json, struct, sys
from collections import Counter, defaultdict
import numpy as np
from PIL import Image

Image.MAX_IMAGE_PIXELS = None
BG = (214, 214, 220)


def to_lab(rgb):
    c = rgb.astype(np.float32) / 255.0
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]], np.float32)
    xyz = c @ m.T / np.array([0.95047, 1.0, 1.08883], np.float32)
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


def from_lab(lab):
    fy = (lab[..., 0] + 16) / 116
    fx = fy + lab[..., 1] / 500
    fz = fy - lab[..., 2] / 200
    f = np.stack([fx, fy, fz], -1)
    xyz = np.where(f > 0.206893, f ** 3, (f - 16 / 116) / 7.787) * np.array([0.95047, 1.0, 1.08883], np.float32)
    m = np.array([[3.2406, -1.5372, -0.4986], [-0.9689, 1.8758, 0.0415], [0.0557, -0.2040, 1.0570]], np.float32)
    c = np.clip(xyz @ m.T, 0, 1)
    c = np.where(c <= 0.0031308, 12.92 * c, 1.055 * c ** (1 / 2.4) - 0.055)
    return np.clip(c * 255 + 0.5, 0, 255).astype(np.uint8)


def palette_map(bp, tp):
    b = np.asarray(Image.open(bp).convert("RGB")).reshape(-1, 3)
    t = np.asarray(Image.open(tp).convert("RGB")).reshape(-1, 3)
    assert b.shape == t.shape, "sprites differ in size"
    pairs = defaultdict(Counter)
    for bc, tc in zip(map(tuple, b), map(tuple, t)):
        if bc == BG and tc == BG:
            continue
        pairs[bc][tc] += 1
    total = sum(sum(c.values()) for c in pairs.values())
    src, dst, bad = [], [], []
    for bc, cnt in sorted(pairs.items(), key=lambda kv: -sum(kv[1].values())):
        n = sum(cnt.values())
        tc, k = cnt.most_common(1)[0]
        pur = k / n
        flag = "" if pur >= 0.9 else "  <-- MIXED"
        if pur < 0.9 and n / total > 0.02:
            bad.append(bc)
        print(f"  {bc} -> {tc}  {n/total:6.1%}  purity {pur:.2f}{flag}")
        if bc != BG:
            src.append(bc); dst.append(tc)
    return np.array(src), np.array(dst), bad


def apply_all(blk, sl, dl):
    """Per-cluster transform: L shift; hue rotation + chroma scale (additive a/b for greys)."""
    outs = []
    L, ab = blk[..., :1], blk[..., 1:]
    for s, d in zip(sl, dl):
        cs, cd = np.hypot(*s[1:]), np.hypot(*d[1:])
        L2 = L + (d[0] - s[0])
        if cs >= 15:
            th = np.arctan2(d[2], d[1]) - np.arctan2(s[2], s[1])
            r = np.clip(cd / cs, 0.2, 5.0)
            c, sn = np.cos(th), np.sin(th)
            a2 = (ab[..., :1] * c - ab[..., 1:] * sn) * r
            b2 = (ab[..., :1] * sn + ab[..., 1:] * c) * r
            outs.append(np.concatenate([L2, a2, b2], -1))
        else:
            outs.append(np.concatenate([L2, ab + (d[1:] - s[1:])], -1))
    return np.stack(outs, -2)


def read_glb(path):
    data = open(path, "rb").read()
    magic, ver, ln = struct.unpack_from("<III", data, 0)
    assert magic == 0x46546C67
    off, js, bin_ = 12, None, None
    while off < ln:
        cl, ct = struct.unpack_from("<II", data, off)
        chunk = data[off + 8: off + 8 + cl]
        if ct == 0x4E4F534A: js = json.loads(chunk)
        elif ct == 0x004E4942: bin_ = chunk
        off += 8 + cl
    return js, bin_


def write_glb(path, js, views):
    out, offs = bytearray(), []
    for v in views:
        offs.append(len(out)); out += v
        out += b"\0" * ((-len(out)) % 4)
    for bv, o, v in zip(js["bufferViews"], offs, views):
        bv["byteOffset"] = o; bv["byteLength"] = len(v)
    js["buffers"][0]["byteLength"] = len(out)
    j = json.dumps(js, separators=(",", ":")).encode()
    j += b" " * ((-len(j)) % 4)
    body = struct.pack("<II", len(j), 0x4E4F534A) + j + struct.pack("<II", len(out), 0x004E4942) + bytes(out)
    open(path, "wb").write(struct.pack("<III", 0x46546C67, 2, 12 + len(body)) + body)


def main():
    inp, outp, bsp, tsp = sys.argv[1:5]
    sigma = float(sys.argv[5]) if len(sys.argv) > 5 else 12.0
    import os
    if bsp.endswith("front.png"):
        sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
        from viewmap import spritemap2
        sl, dl, info, share = spritemap2(bsp, tsp)
        print("  sprite fit IoU %.2f flip %s" % (info[0], info[1]))
        for a, b, s in zip(sl, dl, share): print("  ", a.round(1), "->", b.round(1), f"{s:.1%}")
    elif os.path.isdir(bsp):
        sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
        from viewmap import viewmap
        sl, dl, ious, share = viewmap(bsp, tsp)
        print("  view IoU", [round(float(x), 2) for x in ious])
        for a, b, s in zip(sl, dl, share): print("  ", a.round(1), "->", b.round(1), f"{s:.1%}")
    else:
        src, dst, bad = palette_map(bsp, tsp)
        if bad:
            print("PATTERN DIFFERS on", bad, "- not recolouring"); sys.exit(2)
        sl, dl = to_lab(src), to_lab(dst)
    delta = dl - sl
    js, bin_ = read_glb(inp)
    views = [bin_[bv.get("byteOffset", 0): bv.get("byteOffset", 0) + bv["byteLength"]] for bv in js["bufferViews"]]
    done = set()
    for mat in js["materials"]:
        bct = mat.get("pbrMetallicRoughness", {}).get("baseColorTexture")
        if not bct: continue
        img_i = js["textures"][bct["index"]]["source"]
        if img_i in done: continue
        done.add(img_i)
        im = js["images"][img_i]
        raw = views[im["bufferView"]]
        pil = Image.open(io.BytesIO(raw)); fmt = pil.format
        arr = np.array(pil.convert("RGBA") if pil.mode in ("RGBA", "LA", "P") else pil.convert("RGB"))
        rgb = arr[..., :3]
        H = rgb.shape[0]
        for y in range(0, H, 128):
            blk = to_lab(rgb[y:y + 128])
            d2 = ((blk[..., None, :] - sl[None, None]) ** 2).sum(-1)
            w = np.exp(-(d2 - d2.min(-1, keepdims=True)) / (2 * sigma * sigma))
            w /= w.sum(-1, keepdims=True)
            rgb[y:y + 128] = from_lab(np.einsum("hwk,hwkc->hwc", w, apply_all(blk, sl, dl)))
        buf = io.BytesIO()
        o = Image.fromarray(arr)
        if fmt == "JPEG": o.save(buf, "JPEG", quality=95)
        elif fmt == "WEBP": o.save(buf, "WEBP", quality=95)
        else: o.save(buf, "PNG")
        views[im["bufferView"]] = buf.getvalue()
        print(f"  image {img_i} {fmt} {rgb.shape[1]}x{H} recoloured")
    write_glb(outp, js, views)
    print("wrote", outp)


if __name__ == "__main__":
    main()
