#!/usr/bin/env python3
"""Render Phantasy Star generation:2 (PS2, SLPM-62553) field maps to PNG.

Usage: python3 gen2_maps.py MAPDATA.DAT SLPM_625.53 OUT_DIR [map numbers...]

How a map is put together
-------------------------
MAPDATA.DAT is an archive: u32 count, then count+1 offsets in 2048-byte sectors.
Each entry is "CM"-compressed (LZ: u32 decoded size, u32 encoded size, literal/copy
stream, then a flag bitstream read LSB first; a copy is a u16 LE "LLLLOOOOOOOOOOOO",
length L+3 from distance O+1).

Map entries (header 4 x u32: layer count P, width and height in 32x32 tiles, 7):
  - 0x20: P 16-byte layer records: tileset slot, blend (0 = alpha, 1 = additive),
    opacity in percent.
  - then P planes of W*H u16 tile words, row-major. Low byte = tile in a 512x512
    tileset (16x16 tiles of 32x32); bit 15 = horizontal flip, bit 14 = vertical flip;
    tile 0 = empty.
  - layers are drawn from the last to the first (layer 0 is on top).
  - after the planes: u32 NPC count + 28-byte NPC records, the collision plane
    (W*H u16), then u32 trigger count + 12-byte trigger records (see gen2_collision.py).
Tilesets are "SGGG" images in the same archive. Which image each layer uses is not in
the map file: the game executable holds a table (one record per map, in map order)
with one MAPDATA index per layer, followed by the map's exits. That table is read here.
"""
import struct, sys, os
import numpy as np
from PIL import Image

def cm_decode(d):
    if d[:2] != b'CM': return d
    dec, enc = struct.unpack_from('<II', d, 2)
    data = d[10:10+enc]; flags = d[10+enc:]
    out = bytearray(); p = fi = 0; bit = 8; cur = 0
    while len(out) < dec:
        if bit == 8: cur = flags[fi]; fi += 1; bit = 0
        b = (cur >> bit) & 1; bit += 1
        if not b: out.append(data[p]); p += 1
        else:
            hw = data[p] | data[p+1] << 8; p += 2
            n = (hw >> 12) + 3; s = len(out) - (hw & 0xfff) - 1
            for i in range(n): out.append(out[s+i] if s+i >= 0 else 0)
    return bytes(out[:dec])

def archive(path):
    d = open(path, 'rb').read(); n, = struct.unpack_from('<I', d, 0)
    offs = struct.unpack_from('<%dI' % (n+1), d, 4)
    return [cm_decode(d[offs[i]*2048:offs[i+1]*2048]) for i in range(n)]

def sggg_tiles(d):
    w, h = struct.unpack_from('<HH', d, 8)
    pal = np.frombuffer(d, np.uint8, 1024, 0x10).reshape(256, 4)
    i = np.arange(256); sw = (i & ~0x18) | ((i & 8) << 1) | ((i & 16) >> 1)   # PS2 CLUT order
    pal = pal[sw].astype(np.float32); pal[:, 3] = np.minimum(pal[:, 3]*2, 255); pal /= 255
    pix = np.frombuffer(d, np.uint8, w*h, 0x410)
    img = np.zeros((h, w), np.uint8); pos = 0
    for bx in range(0, w, 512):                                              # 512-wide column blocks
        bw = min(512, w-bx); img[:, bx:bx+bw] = pix[pos:pos+bw*h].reshape(h, bw); pos += bw*h
    a = pal[img]
    return a.reshape(16, 32, 16, 32, 4).transpose(0, 2, 1, 3, 4).reshape(256, 32, 32, 4)

def is_map(d):
    if len(d) < 32 or d[:4] == b'SGGG': return False
    P, W, H, s = struct.unpack_from('<4I', d, 0)
    return 1 <= P <= 12 and 0 < W < 400 and 0 < H < 400 and s == 7 and len(d) >= 32+16*P+P*W*H*2

def layer_table(elf, maps, ents):
    """Read the per-map tileset table from the executable (0x14be60 in SLPM_625.53)."""
    e = open(elf, 'rb').read(); a = 0x14be60; n = (0x14f600-a)//4
    v = struct.unpack_from('<%di' % n, e, a); recs = []; cur = []
    for x in v:
        cur.append(x)
        if x == 65535: recs.append(cur); cur = []
    def ts_of(m):
        P = struct.unpack_from('<I', ents[m], 0)[0]; return [ents[m][32+16*l] for l in range(P)]
    res = {}; prev = 0
    for r in recs:
        i = 0
        while i < len(r) and r[i] == 0: i += 1
        j = i
        while j < len(r) and 70 <= r[j] <= 340: j += 1
        L = r[i:j]
        if not L: continue
        ok = lambda m: len(ts_of(m)) == len(L) and all(L[x] == L[y] for x in range(len(L)) for y in range(len(L)) if ts_of(m)[x] == ts_of(m)[y])
        c = [m for m in maps if m not in res and ok(m)]
        pick = ([m for m in c if m > prev] or c or [None])[0]
        if pick is not None: res[pick] = L; prev = pick
    for m in maps:                       # maps without a record share their neighbour's tilesets
        if m not in res:
            for k in sorted(res, key=lambda k: abs(k-m)):
                if abs(k-m) < 20 and ts_of(k) == ts_of(m): res[m] = res[k]; break
    return res

def render(ents, m, sets):
    d = ents[m]; P, W, H, _ = struct.unpack_from('<4I', d, 0)
    info = [d[32+16*i:32+16*i+16] for i in range(P)]; off = 32+16*P
    out = np.zeros((H*32, W*32, 3), np.float32); cache = {}
    for l in reversed(range(P)):
        a = np.frombuffer(d, np.uint16, W*H, off+l*W*H*2).reshape(H, W).astype(np.int64)
        if sets[l] not in cache: cache[sets[l]] = sggg_tiles(ents[sets[l]])
        T = cache[sets[l]]; blend = info[l][1]; alpha = info[l][2]/100
        for y in range(H):
            row = a[y]; t = T[row & 0xff]
            hf = (row & 0x8000) > 0; vf = (row & 0x4000) > 0
            if hf.any(): t[hf] = t[hf][:, :, ::-1]
            if vf.any(): t[vf] = t[vf][:, ::-1]
            t = t.transpose(1, 0, 2, 3).reshape(32, W*32, 4)
            al = t[..., 3:4]*alpha; al[:, np.repeat((row & 0xff) == 0, 32)] = 0
            dst = out[y*32:(y+1)*32]
            if blend == 1: dst += t[..., :3]*al
            else: dst[:] = dst*(1-al) + t[..., :3]*al
    return Image.fromarray((np.clip(out, 0, 1)*255+0.5).astype(np.uint8))

if __name__ == '__main__':
    dat, elf, outdir = sys.argv[1:4]; want = [int(x) for x in sys.argv[4:]]
    ents = archive(dat); maps = [i for i, d in enumerate(ents) if is_map(d)]
    table = layer_table(elf, maps, ents); os.makedirs(outdir, exist_ok=True)
    for m in (want or sorted(table)):
        render(ents, m, table[m]).save(f'{outdir}/{m:04d}.png'); print('map', m, 'tilesets', table[m])
