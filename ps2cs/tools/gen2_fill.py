"""gen2_fill.py - paints things out of a gen2 map picture: each hole filled from a stretch of the
picture's own ground, shifted (ps2cs/tools/gen_gen2_town3d.py, gen_gen2_objects3d.py)."""
import cv2
import numpy as np

CELL = 72            # a big hole's pieces (gen2's pixels)
R = 14               # the ground round a hole that a fill must match (gen2's pixels)
BUSY = 0.35          # a fill's drawn detail against its match


def ring_error(imgf, banned, busy, box, ring, here, dx, dy):
    """How unlike the ground round a hole the ground round the same place shifted is, and how
    much is drawn where it would fill the hole (plain paving before grates, trees and lamps, which
    would stand oddly under or beside a model) (None: the shifted place is off the picture or on a
    building)."""
    bx0, by0, bx1, by1 = box
    H, W = banned.shape
    sx0, sy0 = bx0 + dx, by0 + dy
    if sx0 < 0 or sy0 < 0 or sx0 + (bx1 - bx0) > W or sy0 + (by1 - by0) > H:
        return None
    if banned[sy0:sy0 + (by1 - by0), sx0:sx0 + (bx1 - bx0)].any():
        return None
    a, b = sx0 + R, sy0 + R
    c, d = sx0 + (bx1 - bx0) - R, sy0 + (by1 - by0) - R
    drawn = (busy[d, c] - busy[b, c] - busy[d, a] + busy[b, a]) / max(1, (c - a) * (d - b))
    return float(np.abs(imgf[sy0:sy0 + (by1 - by0), sx0:sx0 + (bx1 - bx0)][ring] - here).mean()) + BUSY * drawn


def fill(img, mask, taken):
    """The picture with each hole in the mask filled from a stretch of its own ground: the same
    town shifted, where the shifted ground round the hole best matches the ground really round it
    (so the paving's lines and the grass carry on, sharp), its edge blended in. A big hole goes in
    pieces (CELL square), from its edge in, each matched to what is round it by then; what no shift
    fills, OpenCV's inpainting."""
    H, W = mask.shape
    out = img.copy()
    left = mask.copy()
    banned = cv2.dilate(taken, np.ones((9, 9), np.uint8))
    imgf = img.astype(np.float32)
    grey = cv2.cvtColor(img, cv2.COLOR_RGB2GRAY).astype(np.float32)
    edges = cv2.GaussianBlur(np.abs(cv2.Sobel(grey, cv2.CV_32F, 1, 0)) + np.abs(cv2.Sobel(grey, cv2.CV_32F, 0, 1)), (0, 0), 3)
    busy = cv2.integral(edges)
    # the pieces: each hole, or its CELL squares
    pieces = []
    n, lab, st, _ = cv2.connectedComponentsWithStats(mask)
    for i in range(1, n):
        x, y, w, h = st[i, :4]
        if w <= CELL * 1.5 and h <= CELL * 1.5:
            pieces.append((i, x, y, w, h))
            continue
        for cy in range(y, y + h, CELL):
            for cx in range(x, x + w, CELL):
                cw, ch = min(CELL, x + w - cx), min(CELL, y + h - cy)
                if (lab[cy:cy + ch, cx:cx + cw] == i).any():
                    pieces.append((i, cx, cy, cw, ch))
    while pieces:
        # the piece with the most filled ground round it next
        def around(pc):
            i, x, y, w, h = pc
            x0, y0, x1, y1 = max(0, x - R), max(0, y - R), min(W, x + w + R), min(H, y + h + R)
            return (left[y0:y1, x0:x1] == 0).mean()
        pieces.sort(key=around)
        i, x, y, w, h = pieces.pop()
        hole = (lab[y:y + h, x:x + w] == i) & (left[y:y + h, x:x + w] > 0)
        if not hole.any():
            continue
        box = (max(0, x - R), max(0, y - R), min(W, x + w + R), min(H, y + h + R))
        bx0, by0, bx1, by1 = box
        big = np.zeros((by1 - by0, bx1 - bx0), np.uint8)
        big[y - by0:y - by0 + h, x - bx0:x - bx0 + w] = hole
        ring = (cv2.dilate(big, np.ones((2 * R + 1, 2 * R + 1), np.uint8)) > 0) & (big == 0) & (left[by0:by1, bx0:bx1] == 0)
        if ring.sum() < 50:
            continue
        here = out[by0:by1, bx0:bx1].astype(np.float32)[ring]
        best = None
        for dy in range(-480, 481, 12):         # coarse, then every pixel round the best
            for dx in range(-480, 481, 12):
                if abs(dx) < w * 0.6 and abs(dy) < h * 0.6:
                    continue
                e = ring_error(imgf, banned, busy, box, ring, here, dx, dy)
                if e is not None and (best is None or e < best[0]):
                    best = (e, dx, dy)
        if best is None:
            continue
        e0, cx, cy = best
        for ddy in range(-11, 12):
            for ddx in range(-11, 12):
                e = ring_error(imgf, banned, busy, box, ring, here, cx + ddx, cy + ddy)
                if e is not None and e < best[0]:
                    best = (e, cx + ddx, cy + ddy)
        _, dx, dy = best
        src = imgf[by0 + dy:by1 + dy, bx0 + dx:bx1 + dx]
        a = cv2.GaussianBlur(cv2.dilate(big * 255, np.ones((7, 7), np.uint8)).astype(np.float32) / 255, (0, 0), 2.5)
        a = np.maximum(a, big.astype(np.float32))
        a[(left[by0:by1, bx0:bx1] > 0) & (big == 0)] = 0      # (not into the rest of the hole yet)
        a = a[..., None]
        out[by0:by1, bx0:bx1] = (src * a + out[by0:by1, bx0:bx1].astype(np.float32) * (1 - a)).astype(np.uint8)
        left[y:y + h, x:x + w][hole] = 0
    if left.any():
        rest = cv2.inpaint(cv2.cvtColor(out, cv2.COLOR_RGB2BGR), left, 9, cv2.INPAINT_TELEA)
        out[left > 0] = cv2.cvtColor(rest, cv2.COLOR_BGR2RGB)[left > 0]
    return out
