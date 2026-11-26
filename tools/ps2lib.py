"""Shared helpers: parse ps2.asm, draw sprite / plane-grid frames, write PNGs."""
import re, struct, zlib
from ps2art import decomp, pal


class Asm:
    def __init__(s, path):
        s.lines = open(path, encoding='latin-1').read().split('\n')
        s.idx = {}
        for i, l in enumerate(s.lines):
            m = re.match(r'^([A-Za-z_]\w*):', l)
            if m:
                s.idx.setdefault(m.group(1), i)
        s.bin = {}
        for l in s.lines:
            m = re.match(r'^(\w+):?\s+binclude\s+"([^"]+)"', l)
            if m:
                s.bin[m.group(1)] = m.group(2)

    def data(s, label):
        """Bytes from the dc.b / dc.w lines right after a label."""
        i = s.idx[label]
        out = bytearray()
        for l in s.lines[i + 1:]:
            st = l.split(';')[0].strip()
            if not st:
                if out:
                    break
                continue
            if st == 'even':
                continue
            m = re.match(r'dc\.([bw])\s+(.*)', st)
            if not m:
                break
            for v in m.group(2).split(','):
                v = v.strip()
                if v.startswith('$'):
                    n = int(v[1:], 16)
                elif re.match(r'^-?\d+$', v):
                    n = int(v)
                else:
                    return bytes(out)
                if m.group(1) == 'b':
                    out.append(n & 0xFF)
                else:
                    out += struct.pack('>H', n & 0xFFFF)
        return bytes(out)

    def table(s, label):
        """'dc.w X-label' offset tables -> list of target labels."""
        i = s.idx[label]
        out = []
        for l in s.lines[i + 1:]:
            m = re.match(r'\s*dc\.w\s+(\w+)-' + re.escape(label) + r'\b', l)
            if not m:
                if l.strip() == '':
                    continue
                break
            out.append(m.group(1))
        return out


def tile_px(tiles, t, x, y):
    o = t * 32 + y * 4 + x // 2
    if o >= len(tiles):
        return 0
    b = tiles[o]
    return (b >> 4) if x % 2 == 0 else b & 15


class Canvas:
    def __init__(s):
        s.px = {}

    def tile(s, tiles, t, X, Y, hf, vf, colors):
        for py in range(8):
            for px in range(8):
                c = tile_px(tiles, t, px, py)
                if c:
                    s.px[(X + (7 - px if hf else px), Y + (7 - py if vf else py))] = colors(c)

    def bbox(s):
        xs = [k[0] for k in s.px]
        ys = [k[1] for k in s.px]
        return min(xs), min(ys), max(xs) + 1, max(ys) + 1


def sprite_frame(cv, tiles, data, cfl, base_line=0, ox=0, oy=0):
    """Standard Super Drive sprite piece list: count, then 5 bytes per piece (y, size, attr, tile, x)."""
    n = data[0]
    for k in range(n):
        if 6 + k * 5 > len(data):
            break
        y, sz, at, lo, x = data[1 + k * 5:6 + k * 5]
        y = y - 256 if y > 127 else y
        x = x - 256 if x > 127 else x
        w = ((sz >> 2) & 3) + 1
        h = (sz & 3) + 1
        t0 = ((at & 7) << 8) | lo
        hf = at & 8
        vf = at & 0x10
        line = (base_line + ((at >> 5) & 3)) & 3
        for cx in range(w):
            for cy in range(h):
                dx = (w - 1 - cx) * 8 if hf else cx * 8
                dy = (h - 1 - cy) * 8 if vf else cy * 8
                cv.tile(tiles, t0 + cx * h + cy, ox + x + dx, oy + y + dy, hf, vf, cfl(line))


def grid_frame(cv, tiles, data, cfl, base_line=0):
    """Plane grid (first byte negative): word x, word y, w-1, h-1, then w*h tile words. Word 0 = empty."""
    x = struct.unpack('>h', data[0:2])[0]
    y = struct.unpack('>h', data[2:4])[0]
    w = data[4] + 1
    h = data[5] + 1
    p = 6
    for r in range(h):
        for c in range(w):
            if p + 2 > len(data):
                return
            wd = struct.unpack('>H', data[p:p + 2])[0]
            p += 2
            if wd == 0:
                continue
            line = (base_line + ((wd >> 13) & 3)) & 3
            cv.tile(tiles, wd & 0x7FF, x + c * 8, y + r * 8, wd & 0x800, wd & 0x1000, cfl(line))


def frame(cv, tiles, data, cfl, base_line=0):
    if not data or data[0] == 0:
        return
    if data[0] & 0x80:
        grid_frame(cv, tiles, data, cfl, base_line)
    else:
        sprite_frame(cv, tiles, data, cfl, base_line)


def fastpng(out, img, scale):
    H = len(img)
    W = len(img[0])
    raw = bytearray()
    for r in img:
        line = b'\x00' + b''.join(bytes(p) * scale for p in r)
        raw += line * scale
    c = lambda t, x: struct.pack('>I', len(x)) + t + x + struct.pack('>I', zlib.crc32(t + x))
    with open(out, 'wb') as f:
        f.write(b'\x89PNG\r\n\x1a\n'
                + c(b'IHDR', struct.pack('>IIBBBBB', W * scale, H * scale, 8, 2, 0, 0, 0))
                + c(b'IDAT', zlib.compress(bytes(raw), 6))
                + c(b'IEND', b''))


def sheet(cvs, out, bg=(200, 200, 210), scale=3, pad=4, per_row=8):
    """Lay frames side by side, all sharing one bounding box."""
    cvs = [c for c in cvs if c.px]
    if not cvs:
        return False
    boxes = [c.bbox() for c in cvs]
    x0 = min(b[0] for b in boxes); y0 = min(b[1] for b in boxes)
    x1 = max(b[2] for b in boxes); y1 = max(b[3] for b in boxes)
    fw = x1 - x0 + pad * 2
    fh = y1 - y0 + pad * 2
    cols = min(per_row, len(cvs))
    rows = (len(cvs) + cols - 1) // cols
    img = [[bg] * (fw * cols) for _ in range(fh * rows)]
    for i, c in enumerate(cvs):
        bx = (i % cols) * fw + pad - x0
        by = (i // cols) * fh + pad - y0
        for (X, Y), col in c.px.items():
            img[by + Y][bx + X] = col
    fastpng(out, img, scale)
    return True


def tilesheet(tiles, colors, out, per_row=16, scale=3):
    """Raw tiles in storage order; colour 0 drawn with colors[0]."""
    nt = len(tiles) // 32
    H = (nt + per_row - 1) // per_row
    img = [[colors[0]] * (per_row * 8) for _ in range(H * 8)]
    for t in range(nt):
        for py in range(8):
            for px in range(8):
                img[(t // per_row) * 8 + py][(t % per_row) * 8 + px] = colors[tile_px(tiles, t, px, py)]
    fastpng(out, img, scale)


def plane(tiles, words, w, h, cfl, out, scale=3, base=0, bg=(0, 0, 0)):
    """Render a plane map (list of tile words, row-major) into an image."""
    cv = Canvas()
    for i, wd in enumerate(words[:w * h]):
        t = (wd & 0x7FF) - base
        if t < 0:
            continue
        cv.tile(tiles, t, (i % w) * 8, (i // w) * 8, wd & 0x800, wd & 0x1000, cfl((wd >> 13) & 3))
    img = [[bg] * (w * 8) for _ in range(h * 8)]
    for (X, Y), col in cv.px.items():
        if 0 <= X < w * 8 and 0 <= Y < h * 8:
            img[Y][X] = col
    fastpng(out, img, scale)


def sheet_cropped(cvs, out, bg=(200, 200, 210), scale=3, pad=4, per_row=8):
    """Each frame cropped to its own box, placed in equal cells (for effects)."""
    cvs = [c for c in cvs if c.px]
    if not cvs:
        return False
    boxes = [c.bbox() for c in cvs]
    fw = max(b[2] - b[0] for b in boxes) + pad * 2
    fh = max(b[3] - b[1] for b in boxes) + pad * 2
    cols = min(per_row, len(cvs)); rows = (len(cvs) + cols - 1) // cols
    img = [[bg] * (fw * cols) for _ in range(fh * rows)]
    for i, (c, b) in enumerate(zip(cvs, boxes)):
        bx = (i % cols) * fw + (fw - (b[2] - b[0])) // 2 - b[0]
        by = (i // cols) * fh + (fh - (b[3] - b[1])) // 2 - b[1]
        for (X, Y), col in c.px.items():
            img[by + Y][bx + X] = col
    fastpng(out, img, scale)
    return True


def split_body_effects(cvs):
    """Body = frames at least 40% the area of the biggest frame; the rest are effects."""
    cvs = [c for c in cvs if c.px]
    if not cvs:
        return [], []
    area = lambda c: (lambda b: (b[2] - b[0]) * (b[3] - b[1]))(c.bbox())
    big = max(area(c) for c in cvs)
    body = [c for c in cvs if area(c) >= 0.4 * big]
    fx = [c for c in cvs if area(c) < 0.4 * big]
    return body, fx
