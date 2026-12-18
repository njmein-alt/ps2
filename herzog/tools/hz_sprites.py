"""Herzog Zwei sprite extractor: reads SpriteTiles.bin / MechFrames.bin from the disassembly,
uses GamePalettes lines 2 (P1, red) and 3 (P2, blue) and UnitDirTable layout from hz.asm.
usage: hz_sprites.py <asm dir> <out dir>"""
import os, sys
from PIL import Image

asm, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
spr = open(os.path.join(asm, 'data', 'SpriteTiles.bin'), 'rb').read()   # VRAM tiles $240..
mech = open(os.path.join(asm, 'data', 'MechFrames.bin'), 'rb').read()   # 64 frames x 16 tiles

PAL = {
 1: [0x000,0x224,0xE00,0xE60,0x006,0x00E,0x06E,0x446,0xEE0,0x00A,0x668,0x800,0x088,0x0EE,0x000,0xEEE],
 2: [0x040,0x000,0x060,0x00E,0xEE0,0xE00,0x066,0x00A,0x006,0x0EE,0x06E,0x00E,0x022,0x466,0x8AA,0xEEE],
 3: [0x000,0x000,0x060,0x00E,0x0EE,0x00E,0x066,0xA00,0x600,0x0EE,0xE60,0xE00,0x022,0x466,0x8AA,0xEEE],
}
def rgb(w):
    lv = lambda v: (v >> 1) * 255 // 7          # MD: 3 bits per channel in bits 1-3
    return (lv(w & 0xF), lv((w >> 4) & 0xF), lv((w >> 8) & 0xF), 255)

def tile(data, idx):
    b = data[idx*32:(idx+1)*32]
    return [[(b[r*4 + c//2] >> (4 if c % 2 == 0 else 0)) & 0xF for c in range(8)] for r in range(8)]

def sprite(data, first, w, h, pal, flipx=False, flipy=False):
    """MD sprite: w x h cells, tiles numbered down each column first."""
    im = Image.new('RGBA', (w*8, h*8), (0, 0, 0, 0))
    px = im.load(); cols = [rgb(c) for c in PAL[pal]]
    for cx in range(w):
        for cy in range(h):
            t = tile(data, first + cx*h + cy)
            for y in range(8):
                for x in range(8):
                    v = t[y][x]
                    if v: px[cx*8+x, cy*8+y] = cols[v]
    if flipx: im = im.transpose(Image.FLIP_LEFT_RIGHT)
    if flipy: im = im.transpose(Image.FLIP_TOP_BOTTOM)
    return im

def S(vtile, w, h, pal, **k):  # VRAM tile number -> SpriteTiles index
    return sprite(spr, vtile - 0x240, w, h, pal, **k)

ZOOM = 8
def big(im): return im.resize((im.width*ZOOM, im.height*ZOOM), Image.NEAREST)

def sheet(frames, cols, bg=(255, 255, 255, 255), pad=2):
    w = max(f.width for f in frames); h = max(f.height for f in frames)
    rows = (len(frames) + cols - 1) // cols
    sh = Image.new('RGBA', (cols*(w+pad)+pad, rows*(h+pad)+pad), bg)
    for i, f in enumerate(frames):
        x = pad + (i % cols)*(w+pad) + (w - f.width)//2; y = pad + (i//cols)*(h+pad) + (h - f.height)//2
        sh.alpha_composite(f, (x, y))
    return sh

TEAMS = {'red': 2, 'blue': 3}
# 3x3 units: base tile of headings 0-4 (0 up, 2 up-right, 4 right), 9 tiles apart; turret overlays types 6/7
UNITS3 = {'06_amr51d_armored_car': (0x240, None), '07_tax52_tank': (0x26D, 0x34E), '08_sam42': (0x29A, None),
          '09_st57u_boat': (0x2C7, 0x37B), '10_supply_truck': (0x2F4, None), '11_gmr34a_cannon': (0x321, None)}
for name, (base, tur) in UNITS3.items():
    for team, pal in TEAMS.items():
        d = os.path.join(out, 'units', f'{name}_{team}'); os.makedirs(d, exist_ok=True)
        fr = []
        for h in range(5):
            im = S(base + 9*h, 3, 3, pal)
            if tur is not None:
                im.alpha_composite(S(tur + 9*h, 3, 3, pal))   # turret overlay, same position
            fr.append(im); big(im).save(os.path.join(d, f'heading{h}.png'))
            if tur is not None:
                big(S(base + 9*h, 3, 3, pal)).save(os.path.join(d, f'heading{h}_hull.png'))
                big(S(tur + 9*h, 3, 3, pal)).save(os.path.join(d, f'heading{h}_turret.png'))
        big(sheet(fr, 5)).save(os.path.join(d, 'sheet.png'))

# menu pictures 3x3 (UnitMenuTiles): INFANTRY $3A8, TAX $3B1, ST $3BA, FWA $3C3
MENU = {'04_infantry': 0x3A8, '07_tax52_tank': 0x3B1, '09_st57u_boat': 0x3BA, '05_fwa_motorcycle': 0x3C3}
for name, t in MENU.items():
    for team, pal in TEAMS.items():
        d = os.path.join(out, 'units', f'{name}_{team}'); os.makedirs(d, exist_ok=True)
        big(S(t, 3, 3, pal)).save(os.path.join(d, 'menu_picture.png'))

# 2x2: FWA headings 0-4 ($3EC, 4 apart); INFANTRY 16 headings ($400, 4 apart) + dying frames ($480)
for team, pal in TEAMS.items():
    d = os.path.join(out, 'units', f'05_fwa_motorcycle_{team}'); fr = []
    for h in range(5):
        im = S(0x3EC + 4*h, 2, 2, pal); fr.append(im); big(im).save(os.path.join(d, f'heading{h}.png'))
    big(sheet(fr, 5)).save(os.path.join(d, 'sheet.png'))
    d = os.path.join(out, 'units', f'04_infantry_{team}'); fr = []
    for h in range(16):
        im = S(0x400 + 4*h, 2, 2, pal); fr.append(im); big(im).save(os.path.join(d, f'heading{h:02d}.png'))
    big(sheet(fr, 8)).save(os.path.join(d, 'sheet.png'))
    big(sheet([S(0x480 + 4*i, 2, 2, pal) for i in range(15)], 8)).save(os.path.join(d, 'dying_sheet.png'))


# mech: 64 frames, 4x4 (32 x 32 px)
for team, pal in TEAMS.items():
    d = os.path.join(out, 'commander', f'mech_frames_{team}'); os.makedirs(d, exist_ok=True)
    fr = [sprite(mech, f*16, 4, 4, pal) for f in range(64)]
    for i, im in enumerate(fr): big(im).save(os.path.join(d, f'frame{i:02d}.png'))
    big(sheet(fr, 8)).save(os.path.join(d, 'sheet.png'))

# raw dumps of every tile, both team palettes, 16 tiles a row
for name, data in (('SpriteTiles', spr), ('MechFrames', mech)):
    n = len(data)//32
    for team, pal in TEAMS.items():
        im = Image.new('RGBA', (16*8, (n+15)//16*8), (40, 40, 40, 255))
        for i in range(n):
            im.alpha_composite(sprite(data, i, 1, 1, pal), ((i % 16)*8, (i//16)*8))
        im.resize((im.width*4, im.height*4), Image.NEAREST).save(os.path.join(out, f'raw_{name}_{team}.png'))
print('done')
