"""gen_font.py - builds a smooth TrueType font from the game's own 8x8 letters.

The letters come from assets/fonts/f-game-font-english.png (the game's font sheet, scaled 4x,
16 x 12 cells of 8x8). Each letter is enlarged 8 times with Scale2x applied three times, which
rounds off the diagonal steps the way pixel-art scalers do, then blurred a little and traced
along its half-way line, so the outline is smooth at any size. The shapes and where each
letter sits in its cell are the game's own; the spacing follows each letter's width instead of
the game's fixed 8 pixels, which reads better once the letters are smooth (MONO = True gives the
game's spacing). The menus line up their columns on the game's 8-pixel grid themselves
(Ps2TestScene.Window). ">" is the game's down arrow turned to point right, for the menu cursor.

    python -I ps2cs/tools/gen_font.py <repo>

Writes unity/Assets/PhantasyStar2/Resources/Ps2Text/ps2font.ttf.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageFilter
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

sys.dont_write_bytecode = True

# where each character is on the sheet: (column, row)
CELLS = {}
for i, ch in enumerate("ABCDEFGHI"):
    CELLS[ch] = (7 + i, 2)
for i, ch in enumerate("JKLMNOPQRSTUVWXY"):
    CELLS[ch] = (i, 3)
for i, ch in enumerate("Zabcdefghijklmno"):
    CELLS[ch] = (i, 4)
for i, ch in enumerate("pqrstuvwxyz,.;\"?"):
    CELLS[ch] = (i, 5)
CELLS["!"] = (0, 6)
CELLS["'"] = (1, 6)
CELLS["-"] = (2, 6)
CELLS["/"] = (4, 6)
CELLS["▼"] = (5, 6)            # the "more text" arrow
for i in range(10):
    CELLS[str(i)] = (6 + i, 7)
CELLS[":"] = (0, 8)
CELLS[">"] = CELLS["▼"]          # turned to point right in main()

PX = 128                # font units per game pixel: the 8-pixel cell is 1024 units (one em)
UP = 8                  # enlargement before tracing (three rounds of Scale2x)
PAD = 2                 # empty game pixels around a letter while working on it


def letter(sheet, col, row):
    """The 8x8 letter at (col, row) as 0/1, rows top to bottom."""
    g = np.zeros((8, 8), np.uint8)
    for y in range(8):
        for x in range(8):
            g[y, x] = sheet.getpixel((col * 32 + x * 4 + 2, row * 32 + y * 4 + 2)) < 100
    return g


def scale2x(a):
    """Scale2x (EPX): doubles the size, filling the corners of diagonal steps."""
    h, w = a.shape
    p = np.pad(a, 1, mode="edge")
    B, D, E, F, H = p[:-2, 1:-1], p[1:-1, :-2], p[1:-1, 1:-1], p[1:-1, 2:], p[2:, 1:-1]
    out = np.zeros((h * 2, w * 2), a.dtype)
    ok = (B != H) & (D != F)
    out[0::2, 0::2] = np.where(ok & (D == B), D, E)
    out[0::2, 1::2] = np.where(ok & (B == F), F, E)
    out[1::2, 0::2] = np.where(ok & (D == H), D, E)
    out[1::2, 1::2] = np.where(ok & (H == F), F, E)
    return out


def field(g):
    """The enlarged, softened letter: 0 outside, 1 inside, the outline at 0.5."""
    a = np.pad(g, PAD)
    for _ in range(3):
        a = scale2x(a)
    img = Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(UP * 0.28))
    return np.asarray(img, np.float64) / 255.0


def contours(f, level=0.5):
    """Marching squares: closed outlines where f crosses level, as lists of (x, y)."""
    h, w = f.shape
    f = np.pad(f, 1)                     # nothing touches the edge, so every outline closes
    h += 2; w += 2
    segs = {}

    def cross(p, q):
        (x0, y0), (x1, y1) = p, q
        v0, v1 = f[y0, x0], f[y1, x1]
        t = (level - v0) / (v1 - v0)
        return (round(x0 + (x1 - x0) * t, 4), round(y0 + (y1 - y0) * t, 4))

    for y in range(h - 1):
        for x in range(w - 1):
            tl, tr, br, bl = (x, y), (x + 1, y), (x + 1, y + 1), (x, y + 1)
            ins = [f[c[1], c[0]] > level for c in (tl, tr, br, bl)]
            k = ins[0] * 8 + ins[1] * 4 + ins[2] * 2 + ins[3]
            if k in (0, 15):
                continue
            top, right, bottom, left = (tl, tr), (tr, br), (bl, br), (tl, bl)
            # edges walked with the inside on the right (y down), so outlines come out the same way round
            table = {
                1: [(bottom, left)], 2: [(right, bottom)], 3: [(right, left)], 4: [(top, right)],
                6: [(top, bottom)], 7: [(top, left)], 8: [(left, top)], 9: [(bottom, top)],
                11: [(right, top)], 12: [(left, right)], 13: [(bottom, right)], 14: [(left, bottom)],
            }
            if k in (5, 10):
                centre = (f[y, x] + f[y, x + 1] + f[y + 1, x + 1] + f[y + 1, x]) / 4 > level
                if k == 5:
                    pairs = [(top, left), (bottom, right)] if centre else [(top, right), (bottom, left)]
                else:
                    pairs = [(left, bottom), (right, top)] if centre else [(left, top), (right, bottom)]
            else:
                pairs = table[k]
            for a, b in pairs:
                segs[cross(*a)] = cross(*b)

    loops = []
    while segs:
        start, nxt = segs.popitem()
        loop = [start]
        while nxt != start and nxt in segs:
            loop.append(nxt)
            nxt = segs.pop(nxt)
        if len(loop) > 2:
            loops.append([(x - 1, y - 1) for x, y in loop])
    return loops


def simplify(pts, eps):
    """Ramer-Douglas-Peucker on a closed outline."""
    def rdp(p):
        if len(p) < 3:
            return p
        a, b = np.array(p[0]), np.array(p[-1])
        d = b - a
        n = np.hypot(*d)
        arr = np.array(p[1:-1])
        r = arr - a
        dist = np.abs(d[0] * r[:, 1] - d[1] * r[:, 0]) / n if n else np.hypot(r[:, 0], r[:, 1])
        i = int(np.argmax(dist))
        if dist[i] <= eps:
            return [p[0], p[-1]]
        return rdp(p[:i + 2])[:-1] + rdp(p[i + 1:])
    far = max(range(len(pts)), key=lambda i: (pts[i][0] - pts[0][0]) ** 2 + (pts[i][1] - pts[0][1]) ** 2)
    out = rdp(pts[:far + 1])[:-1] + rdp(pts[far:] + [pts[0]])[:-1]
    return out if len(out) >= 3 else pts


MONO = False            # every letter 8 pixels wide, as in the game: menus line up columns with spaces
GAP = 1.25              # game pixels between letters when not MONO
SPACE = 4               # game pixels for a space when not MONO


def ink(g):
    """First and last column with ink."""
    cols = [x for x in range(8) if g[:, x].any()]
    return (cols[0], cols[-1]) if cols else (0, 3)


def glyph(g):
    pen = TTGlyphPen(None)
    f = field(g)
    left = 0 if MONO else ink(g)[0] - GAP / 2       # each letter starts half a gap before its ink
    for loop in contours(f):
        loop = simplify(loop, 0.35)
        # field pixels -> font units: x right, y up, baseline at the bottom of the 8x8 cell
        pts = [(round((x / UP - PAD - left) * PX), round((8 - (y / UP - PAD)) * PX)) for x, y in loop]
        pen.moveTo(pts[0])
        for p in pts[1:]:
            pen.lineTo(p)
        pen.closePath()
    return pen.glyph()


def main(repo):
    sheet = Image.open(os.path.join(repo, "assets", "fonts", "f-game-font-english.png")).convert("L")
    names, glyphs, cmap, metrics = [".notdef", "space"], {}, {32: "space"}, {}
    empty = TTGlyphPen(None).glyph()
    glyphs[".notdef"] = empty
    glyphs["space"] = empty
    for ch, (c, r) in sorted(CELLS.items()):
        name = "uni%04X" % ord(ch)
        names.append(name)
        g = letter(sheet, c, r)
        if ch == ">":
            g = np.rot90(letter(sheet, *CELLS["▼"]))
        glyphs[name] = glyph(g)
        cmap[ord(ch)] = name
        a, b = ink(g)
        metrics[name] = (8 * PX, a * PX) if MONO else (round((b - a + 1 + GAP) * PX), round(GAP / 2 * PX))
    metrics[".notdef"] = metrics["space"] = ((8 if MONO else SPACE) * PX, 0)

    fb = FontBuilder(8 * PX, isTTF=True)
    fb.setupGlyphOrder(names)
    fb.setupCharacterMap(cmap)
    fb.setupGlyf(glyphs)
    fb.setupHorizontalMetrics(metrics)
    fb.setupHorizontalHeader(ascent=9 * PX, descent=-2 * PX)
    fb.setupOS2(sTypoAscender=9 * PX, sTypoDescender=-2 * PX, sTypoLineGap=0,
                usWinAscent=9 * PX, usWinDescent=2 * PX)
    fb.setupNameTable({"familyName": "PS2 Smooth", "styleName": "Regular"})
    fb.setupPost()
    out = os.path.join(repo, "unity", "Assets", "PhantasyStar2", "Resources", "Ps2Text", "ps2font.ttf")
    fb.save(out)
    print(f"{len(CELLS)} letters -> {out}")


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else ".")
