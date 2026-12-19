"""Cut HQs and outposts out of the decoded maps (hz_maps.py output), using the blocks' terrain words
(terrain 3 = HQ block, 2 = outpost centre, as Map_ScanOutposts). Outposts in neutral, red (P1) and blue (P2)
owner colours: corner blocks $1E0/$1D0/$1C0 (+0, +1, +8, +9) as Outpost_ShowOwner.
usage: hz_bases.py <maps dir> <out dir>"""
import sys, os, glob
from PIL import Image
src, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
Z = 4
for d in sorted(glob.glob(os.path.join(src, 'map*'))):
    name = os.path.basename(d)
    b = open(os.path.join(d, 'blocks.bin'), 'rb').read(); lay = open(os.path.join(d, 'layout.bin'), 'rb').read()
    mp = Image.open(os.path.join(d, 'map.png'))
    terw = lambda k: (b[16384 + 2*k] << 8) | b[16384 + 2*k + 1]
    ter = lambda k: terw(k) & 0xFF
    g = [((lay[i*2] << 8) | lay[i*2+1]) & 0x1FF for i in range(4096)]
    # block images from the catalogue-free route: crop from the map by position, and for owner corners
    # render from blocks.png? simpler: block k's image = first place it is used, else from the catalogue
    cat = Image.open(os.path.join(d, 'blocks.png'))
    def blk(k):
        c, r = k % 16, k // 16
        return cat.crop((c*68, r*68, c*68+64, r*68+64)).resize((32, 32), Image.NEAREST)
    hqs = [(i % 64, i // 64, g[i]) for i in range(4096) if ter(g[i]) == 3]
    for (x, y, k) in hqs:
        who = 'blue' if (terw(k) >> 8) & 1 else 'red'   # P1 red, P2 blue
        im = mp.crop(((x-2)*32, (y-2)*32, (x+3)*32, (y+3)*32))
        im.resize((im.width*Z, im.height*Z), Image.NEAREST).save(os.path.join(out, f'{name}_hq_{who}.png'))
    posts = [(i % 64, i // 64) for i in range(4096) if ter(g[i]) == 2]
    x, y = posts[0]
    for owner, base in (('neutral', 0x1E0), ('red', 0x1D0), ('blue', 0x1C0)):
        im = mp.crop(((x-1)*32, (y-1)*32, (x+2)*32, (y+2)*32))
        for (dx, dy), off in (((0, 0), 0), ((2, 0), 1), ((0, 2), 8), ((2, 2), 9)):
            im.paste(blk(base + off), (dx*32, dy*32))
        im.resize((im.width*Z, im.height*Z), Image.NEAREST).save(os.path.join(out, f'{name}_outpost_{owner}.png'))
print('ok')
