"""Herzog Zwei map decoder: LZW (Unix compress 4.0, 9-12 bits, CLEAR 256) + ARC RLE90, as LZW_Unpack in hz.asm.
Renders each map (64 x 64 blocks of 4 x 4 tiles) with its MapPalettes line, plus each map's block catalogue.
usage: hz_maps.py <asm dir> <out dir>"""
import os, sys
from PIL import Image

asm, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
NAMES = ['ABGRUND', 'VULKAN', 'LOCH', 'STRAND', 'STADT', 'EISFREI', 'WALDUNG', 'OASE']
PALS = [
 [0x000,0x002,0x02E,0x020,0xEA0,0x024,0x246,0x666,0x068,0x080,0x688,0xEC0,0x6A4,0xAAA,0x0AC,0x0E0],
 [0x000,0x002,0x08E,0x020,0x00C,0x006,0x228,0x648,0x04A,0x060,0x66A,0xE20,0x684,0xA8C,0x0AE,0x0C0],
 [0x000,0x200,0x06E,0x020,0xEA0,0x422,0x644,0xA64,0x466,0x080,0xA86,0xEC0,0x6A4,0xEA8,0x0AC,0x0E0],
 [0x000,0x002,0x02E,0x020,0xE40,0x024,0x246,0x666,0x068,0x060,0xC86,0xEC0,0x484,0xECA,0x0AC,0x0C0],
 [0x000,0x200,0x08E,0x020,0xEA0,0x024,0x246,0x666,0x068,0x080,0xAAA,0xEA0,0x6A4,0xCCC,0x0AC,0x0E0],
 [0x000,0x002,0x0EE,0x020,0xEE0,0x468,0x68A,0xAAA,0x046,0xEA0,0xCCC,0xE40,0xE60,0xEEE,0x0AC,0xC20],
 [0x000,0x002,0x02E,0x020,0x040,0x024,0x246,0x666,0x068,0x060,0x688,0xEC0,0x080,0xAAA,0x0AC,0x0A0],
 [0x000,0x002,0x0AE,0x020,0xC60,0x024,0x246,0x668,0x6AA,0x060,0xC86,0xE00,0x484,0xACC,0x688,0x0C0],
]
def rgb(w):
    lv = lambda v: (v >> 1) * 255 // 7
    return (lv(w & 0xF), lv((w >> 4) & 0xF), lv((w >> 8) & 0xF))

def lzw(data):
    out = bytearray()
    st = dict(n_bits=9, maxcode=511, free_ent=257, clear=False, offset=0, size=0, pos=0, buf=b'')
    MAXMAX = 0x1000
    prefix = [0] * MAXMAX; suffix = list(range(256)) + [0] * (MAXMAX - 256)
    def getcode():
        if st['clear'] or st['offset'] >= st['size'] or st['free_ent'] > st['maxcode']:
            if st['free_ent'] > st['maxcode']:
                st['n_bits'] += 1
                st['maxcode'] = MAXMAX if st['n_bits'] == 12 else (1 << st['n_bits']) - 1
            if st['clear']:
                st['n_bits'] = 9; st['maxcode'] = 511; st['clear'] = False
            st['buf'] = data[st['pos']:st['pos'] + st['n_bits']]; st['pos'] += len(st['buf'])
            if not st['buf']: return -1
            st['offset'] = 0; st['size'] = (len(st['buf']) << 3) - (st['n_bits'] - 1)
        off = st['offset']; b = st['buf']; v = 0
        for i in range(st['n_bits']):
            bit = off + i
            if (b[bit >> 3] >> (bit & 7)) & 1: v |= 1 << i
        st['offset'] += st['n_bits']
        return v
    # RLE90 output
    rle = dict(rep=False, last=0)
    def putc(c):
        if rle['rep']:
            rle['rep'] = False
            if c == 0: out.append(0x90); rle['last'] = 0x90
            else: out.extend([rle['last']] * (c - 1))
        elif c == 0x90: rle['rep'] = True
        else: out.append(c); rle['last'] = c
    finchar = oldcode = getcode()
    if oldcode == -1: return bytes(out)
    putc(finchar)
    while True:
        code = getcode()
        if code == -1: break
        if code == 256:
            st['clear'] = True; st['free_ent'] = 256
            code = getcode()
            if code == -1: break
        incode = code; stack = []
        if code >= st['free_ent']:
            stack.append(finchar); code = oldcode
        while code >= 256:
            stack.append(suffix[code]); code = prefix[code]
        finchar = suffix[code]; stack.append(finchar)
        for c in reversed(stack): putc(c)
        if st['free_ent'] < MAXMAX:
            prefix[st['free_ent']] = oldcode; suffix[st['free_ent']] = finchar; st['free_ent'] += 1
        oldcode = incode
    return bytes(out)

def rd(name): return open(os.path.join(asm, 'packed', name), 'rb').read()
for m in range(8):
    tiles = lzw(rd(f'map_tiles_{m}.lzw')); blocks = lzw(rd(f'map_blocks_{m}.lzw')); lay = lzw(rd(f'map_layout_{m}.lzw'))
    print(m, NAMES[m], 'tiles', len(tiles), 'blocks', len(blocks), 'layout', len(lay))
    pal = [rgb(c) for c in PALS[m]]
    ntiles = len(tiles) // 32
    timg = []
    for t in range(ntiles):
        im = Image.new('RGB', (8, 8)); px = im.load(); b = tiles[t*32:(t+1)*32]
        for y in range(8):
            for x in range(8):
                px[x, y] = pal[(b[y*4 + x//2] >> (4 if x % 2 == 0 else 0)) & 0xF]
        timg.append(im)
    blank = Image.new('RGB', (8, 8), (255, 0, 255))
    def tile_img(w):
        w &= 0x19FF; t = w & 0x1FF
        im = timg[t] if t < ntiles else blank
        if w & (1 << 11): im = im.transpose(Image.FLIP_LEFT_RIGHT)
        if w & (1 << 12): im = im.transpose(Image.FLIP_TOP_BOTTOM)
        return im
    nb = len(blocks) // 32
    bimg = []
    for k in range(nb):
        im = Image.new('RGB', (32, 32))
        for i in range(16):
            w = (blocks[k*32 + i*2] << 8) | blocks[k*32 + i*2 + 1]
            im.paste(tile_img(w), ((i % 4) * 8, (i // 4) * 8))
        bimg.append(im)
    d = os.path.join(out, f'map{m}_{NAMES[m].lower()}'); os.makedirs(d, exist_ok=True)
    mp = Image.new('RGB', (64*32, 64*32))
    for r in range(64):
        for c in range(64):
            w = (lay[(r*64 + c)*2] << 8) | lay[(r*64 + c)*2 + 1]
            k = w & 0x1FF
            if k < nb: mp.paste(bimg[k], (c*32, r*32))
    mp.save(os.path.join(d, 'map.png'))
    cols = 16; cat = Image.new('RGB', (cols*34, (nb + cols - 1)//cols*34), (255, 0, 255))
    for k, im in enumerate(bimg): cat.paste(im, ((k % cols)*34, (k//cols)*34))
    cat.resize((cat.width*2, cat.height*2), Image.NEAREST).save(os.path.join(d, 'blocks.png'))
    open(os.path.join(d, 'layout.bin'), 'wb').write(lay)
    open(os.path.join(d, 'blocks.bin'), 'wb').write(blocks)
