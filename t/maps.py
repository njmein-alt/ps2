"""Assemble whole maps: header -> tileset (Nemesis), block table + BG/FG layouts (PS2 compression), area palette."""
import sys, re, os, struct
sys.path.insert(0, sys.argv[1]); from ps2lib import *; from nemesis import nemesis
A = Asm('ps2.asm'); C = open('ps2.constants.asm', encoding='latin-1').read(); out = sys.argv[2]
want = sys.argv[3].split(',') if len(sys.argv) > 3 else None
def palfile(palid):
    ptr = re.search(r'^' + palid + r'\s*=\s*id\((\w+)\)', C, re.M).group(1)
    return A.bin[re.search(r'dc\.l\s+(Pal_\w+)', A.lines[A.idx[ptr]+1]).group(1)]
def artnem(label):
    i = A.idx[label]; f = None
    for l in A.lines[i:i+20]:
        m = re.search(r'binclude\s+"(map/art/nemesis/[^"]+)"', l)
        if m and 'no_cross' not in m.group(1): f = m.group(1); break
    return nemesis(open(f, 'rb').read())
TS = {}
i = A.idx['MapArtChunkPtrs']
for l in A.lines[i+1:i+8]:
    m = re.search(r'dc\.l\s+(\w+),\s*(\w+)', l); TS[len(TS)] = (m.group(1), m.group(2))
party = pal(open('general/palettes/party.bin', 'rb').read())
cache = {}
def render(name):
    i = A.idx['Map_' + name]; L = A.lines[i+1:i+8]
    hdr = int(re.search(r'\$([0-9A-F]{4})', L[0]).group(1), 16)
    ts = (hdr >> 8) & 0xF; dims = hdr & 0xFF
    H = ((dims << 4) & 0xF00) >> 5; W = ((dims << 8) & 0xF00) >> 5
    labs = [re.search(r'(loc_\w+)', l).group(1) for l in L[1:3]]
    palid = re.search(r'\((PalID_\w+)<<', ' '.join(L)).group(1)
    if ts not in cache:
        art, chunks = TS[ts]
        cache[ts] = (artnem(art), decomp(A.data(chunks))[0])
    tiles, chunks = cache[ts]
    bg = decomp(A.data(labs[0]))[0]; fg = decomp(A.data(labs[1]))[0]
    area = pal(open(palfile(palid), 'rb').read())
    P = party[:32] + (area + area)[:32]
    img = [[P[32]] * (W*32) for _ in range(H*32)]
    for layer, lay in ((0, bg), (1, fg)):
        for cy in range(H):
            for cx in range(W):
                k = cy*W + cx
                if k >= len(lay): continue
                ch = lay[k]
                for ty in range(4):
                    for tx in range(4):
                        o = ch*32 + (ty*4 + tx)*2
                        if o + 2 > len(chunks): continue
                        wd = struct.unpack('>H', chunks[o:o+2])[0]
                        t = wd & 0x7FF; hf = wd & 0x800; vf = wd & 0x1000; line = (wd >> 13) & 3
                        if t*32 >= len(tiles): continue
                        X0 = cx*32 + tx*8; Y0 = cy*32 + ty*8
                        for py in range(8):
                            for px in range(8):
                                c = tile_px(tiles, t, px, py)
                                if c == 0 and layer == 1: continue
                                img[Y0 + (7-py if vf else py)][X0 + (7-px if hf else px)] = P[line*16 + c] if c else P[32]
    os.makedirs(out, exist_ok=True)
    snake = re.sub(r'(?<!^)(?=[A-Z])', '_', name).lower()
    fastpng(os.path.join(out, snake + '.png'), img, 2)
    print('ok', name, 'tileset', ts, 'size', W, 'x', H, 'blocks', palid, len(bg), len(fg))
for n in want: render(n)
