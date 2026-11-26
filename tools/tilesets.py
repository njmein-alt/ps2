import sys, re, os
sys.path.insert(0, sys.argv[1]); from ps2lib import *; from nemesis import nemesis
A = Asm('ps2.asm'); C = open('ps2.constants.asm', encoding='latin-1').read(); out = sys.argv[2]
def palfile(palid):
    ptr = re.search(r'^' + palid + r'\s*=\s*id\((\w+)\)', C, re.M).group(1)
    return A.bin[re.search(r'dc\.l\s+(Pal_\w+)', A.lines[A.idx[ptr]+1]).group(1)]
TS = {'aaivmot_overworld': ('map/art/nemesis/atom.bin', ['AtomOverworld']),
      'ozedlis_overworld_and_skure': ('map/art/nemesis/ozed_skure.bin', ['OzedlisSkure']),
      'towns': ('map/art/nemesis/towns.bin', ['AtomTown', 'OzedTown']),
      'towns_no_red_cross': ('map/art/nemesis/towns_no_cross.bin', ['AtomTown']),
      'islands_and_passageways': ('map/art/nemesis/islands_and_passageways.bin', ['Uzo', 'UnderwaterPassage', 'Crevice']),
      'aaivmot_dungeons': ('map/art/nemesis/atom_dungeons.bin', ['ShureNido', 'Roron', 'BiosystemsLab', 'Tube', 'BlueDam', 'GreenDam', 'RedDam', 'YellowDam', 'Climatrol', 'ControlTower', 'Gaira']),
      'ozedlis_dungeons': ('map/art/nemesis/ozed_dungeons.bin', ['EsperMansion', 'Guaron', 'Ikuto', 'Menobe', 'Naval', 'Noah'])}
snake = lambda s: re.sub(r'(?<!^)(?=[A-Z])', '_', s).lower()
for name, (f, pals) in TS.items():
    t = nemesis(open(f, 'rb').read()); nt = len(t)//32; per = 32; H = (nt + per - 1)//per
    for p in pals:
        cols = pal(open(palfile('PalID_' + p), 'rb').read())
        while len(cols) < 32: cols += cols[:16]
        img = []
        for li in (0, 1):
            band = [[(40, 40, 40)]*(per*8) for _ in range(H*8)]
            for k in range(nt):
                for py in range(8):
                    for px in range(8):
                        band[(k//per)*8+py][(k % per)*8+px] = cols[li*16 + tile_px(t, k, px, py)]
            img += band + [[(255, 255, 255)]*(per*8) for _ in range(4)]
        os.makedirs(os.path.join(out, name), exist_ok=True)
        fastpng(os.path.join(out, name, '%s_palette.png' % snake(p)), img, 3)
    print('ok', name, nt, 'tiles', pals)
