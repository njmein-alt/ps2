import sys, re, os, struct
sys.path.insert(0, sys.argv[1]); from ps2lib import *
A = Asm('ps2.asm'); C = open('ps2.constants.asm', encoding='latin-1').read(); out = sys.argv[2]
LINES = {'Palette_table_buffer': 0, 'Palette_line_2': 1, 'Palette_line_3': 2, 'Palette_line_4': 3}
def loadpal(P, palid):
    ptr = re.search(r'^' + palid + r'\s*=\s*id\((\w+)\)', C, re.M).group(1)
    i = A.idx[ptr]
    lab = re.search(r'dc\.l\s+(Pal_\w+)', A.lines[i+1]).group(1)
    line = LINES[re.search(r'dc\.w\s+(\w+)', A.lines[i+2]).group(1)]
    cols = pal(open(A.bin[lab], 'rb').read())
    P[line*16:line*16+len(cols)] = cols[:64-line*16]
def vaddr(cmd): return (((cmd >> 16) & 0x3FFF) | ((cmd & 3) << 14))
def art(f): return decomp(open(f, 'rb').read())[0]
def font(): return art('general/font/art/font.bin')
def mapbytes(label, need):
    """plane map bytes; if the file is shorter than the game reads, continue into the next binclude like the game does"""
    i = A.idx[label]; b = b''
    for l in A.lines[i:]:
        m = re.search(r'binclude\s+"([^"]+)"', l)
        if m: b += open(m.group(1), 'rb').read()
        if len(b) >= need: break
    return b[:need]
def screen(name, loads, maps, pals, w, h):
    V = bytearray(0x10000); P = [(0, 0, 0)]*64
    for cmd, data in loads: a = vaddr(cmd); V[a:a+len(data)] = data[:0x10000-a]
    for p in pals: loadpal(P, p)
    img = [[P[0]]*(w*8) for _ in range(h*8)]
    for (lab, cmd, mw, mh, off) in maps:
        b = mapbytes(lab, mw*mh*2) if isinstance(lab, str) else lab
        a = vaddr(cmd); base_cell = ((a & 0x1FFF) // 2)  # plane is 64 cells wide
        cx0, cy0 = base_cell % 64, base_cell // 64
        for k in range(mw*mh):
            wd = struct.unpack('>H', b[k*2:k*2+2])[0]; t = wd & 0x7FF
            hf, vf, line = wd & 0x800, wd & 0x1000, (wd >> 13) & 3
            X = (cx0 + k % mw)*8; Y = (cy0 + k // mw)*8
            for py in range(8):
                for px in range(8):
                    o = t*32 + py*4 + px//2; bb = V[o]; c = (bb >> 4) if px % 2 == 0 else bb & 15
                    if c or off == 0:
                        x = X + (7-px if hf else px); y = Y + (7-py if vf else py)
                        if 0 <= x < w*8 and 0 <= y < h*8: img[y][x] = P[line*16+c]
    os.makedirs(os.path.dirname(os.path.join(out, name)), exist_ok=True)
    fastpng(os.path.join(out, name + '.png'), img, 3)
    print('ok', name)

# Sega logo: art at VRAM 0, map 12x4 at plane A cell from $461C0003
screen('logos/sega_logo', [(0x40000000, art('sega/art/sega_logo.bin'))],
       [('PlaneMap_SegaLogo', 0x461C0003, 12, 4, 0)], ['PalID_Sega'], 40, 28)
# Title screen: BG plane (B, $E000) then FG plane (A, $C000) drawn over with transparency
title_loads = [(0x40200000, art('title/art/background_tiles.bin')), (0x60000001, art('title/art/copyright.bin')),
               (0x60000002, font()), (0x5C200000, art('title/art/women.bin')), (0x40000001, art('title/art/phantasy_star_logo.bin'))]
screen('title/title_screen', title_loads,
       [('PlaneMap_TitleBG', 0x60000003, 40, 28, 0), ('PlaneMap_TitleFG', 0x40000003, 40, 28, 1)], ['PalID_Title'], 40, 28)
screen('title/title_background_only', title_loads, [('PlaneMap_TitleBG', 0x60000003, 40, 28, 0)], ['PalID_Title'], 40, 28)
screen('title/game_over_background', [(0x40200000, art('title/art/background_tiles.bin'))],
       [('PlaneMap_GameOverBackground', 0x60000003, 40, 28, 0)], ['PalID_Title'], 40, 28)
# Battle background
screen('backgrounds/battle_background', [(0x70200003, art('battle/art/background.bin'))],
       [('PlaneMap_BattleBackground', 0x66000003, 40, 16, 0)], ['PalID_Battle'], 40, 28)
# Lutz cut-scene
screen('cutscenes/lutz', [(0x40200000, art('scene/art/lutz.bin'))],
       [('PlaneMap_SceneLutz', 0x410A0003, 30, 14, 0)], ['PalID_Title', 'PalID_SceneLutz'], 40, 28)
# Tyler spaceship cut-scene: portrait + 5 monitor frames
ty = art('scene/art/tyler_spaceship_art.bin')
mon = open('scene/mappings/tyler_monitor.bin', 'rb').read()
for k in range(5):
    screen('cutscenes/tyler_spaceship_%d' % (k+1), [(0x40200000, ty)],
           [('TylerPortraitTileInd', 0x418C0003, 13, 12, 0), (mon[k*0x168:(k+1)*0x168], 0x41A60003, 15, 12, 0)],
           ['PalID_CentTowerOutside2Portrait'], 40, 28)
