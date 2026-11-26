import sys, re, os
sys.path.insert(0, sys.argv[1]); from ps2lib import *
A = Asm('ps2.asm'); C = open('ps2.constants.asm', encoding='latin-1').read(); out = sys.argv[2]
def palfile(palid):
    ptr = re.search(r'^' + palid + r'\s*=\s*id\((\w+)\)', C, re.M).group(1)
    lab = re.search(r'dc\.l\s+(Pal_\w+)', A.lines[A.idx[ptr]+1]).group(1)
    return A.bin[lab]
party = pal(open('general/palettes/party.bin','rb').read())
SETPAL = {0:'PalID_AtomTown',1:'PalID_AtomTown',2:'PalID_OzedTown',3:'PalID_Climatrol',4:'PalID_Tube',5:'PalID_EsperMansion',
          6:'PalID_Guaron',7:'PalID_ShureNido',8:'PalID_BiosystemsLab',9:'PalID_Roron',0xA:'PalID_AtomOverworld',0xB:'PalID_EsperMansion',
          0xC:'PalID_Noah',0xD:'PalID_Gaira'}
def setarts(n):
    lab = 'MapSprite_%X' % n; i = A.idx[lab]; res = []
    for k, l in enumerate(A.lines[i+1:i+40]):
        m = re.search(r'dc\.l\s+(Art_\w+)', l)
        if m: res.append((m.group(1), int(re.search(r'\$([0-9A-F]+)', A.lines[i+2+k]).group(1), 16)//32))
        if l.startswith('; ====') and res: break
    return res
OBJ = [  # folder/name, sprite set, art_tile, mapping
 ('aaivmot_people/young_man',0,0x431,'Map_AtomYoungMan'),
 ('aaivmot_people/young_woman',0,0x246A,'Map_AtomYoungWoman'),
 ('aaivmot_people/old_man',0,0x24BE,'Map_AtomOldMan'),
 ('aaivmot_people/child',0,0x2493,'Map_AtomChild'),
 ('aaivmot_people/anaivmot',1,0x400,'loc_59F62'),
 ('ozedlis_people/onaildez',2,0x2400,'loc_59EBA'),
 ('creatures/musk_cat',3,0x400,'loc_5A394'),
 ('creatures/dmura',4,0x248A,'Map_Dmura'),
 ('creatures/tmie',4,0x2444,'Map_Tmie'),
 ('effects/explosion',4,0x400,'loc_5B574'),
 ('story/ereps_lztu_walking',5,0x400,'loc_5C806'),
 ('story/lztu_seated',5,0x2449,'loc_5C8E4'),
 ('story/lztu_chair',5,0x6449,'loc_5C8E4'),
 ('story/lztu_2',0xB,0x2405,'loc_5D1A0'),
 ('story/lztu_3',0xB,0x2400,'loc_5D182'),
 ('story/cryogenic_chamber',5,0x647D,'loc_5C866'),
 ('story/cryogenic_chamber_bed',5,0x245A,'loc_5C8A2'),
 ('story/ienfirst',6,0x450,'loc_5D17A'),
 ('story/corpse',7,0x2400,'loc_5B5AC'),
 ('objects/ozedlis_treasure_chest',8,0x248A,'loc_5D700'),
 ('objects/aaivmot_treasure_chest',9,0x249D,'loc_5D942'),
 ('objects/door',9,0x44B7,'loc_5D4F8'),
 ('vehicles/jet_scooter',0xA,0x400,'Map_JetScooter'),
 ('objects/pouring_water',0xA,0x4437,'loc_5E516'),
 ('story/mother_brain_map',0xC,0x400,'loc_5CF30'),
 ('story/enamhtra',0xC,0x44C,'loc_5D986'),
]
for name, s, at, mp in OBJ:
    try:
        vram = bytearray(0x800*32)
        for art, base in setarts(s):
            t = decomp(open(A.bin[art],'rb').read())[0]; vram[base*32:base*32+len(t)] = t
        area = pal(open(palfile(SETPAL[s]),'rb').read())
        allp = party[:32] + area[:32]
        cfl = lambda line: (lambda c: allp[line*16+c])
        cvs = []
        for f in A.table(mp):
            cv = Canvas(); d = A.data(f)
            # sprite pieces: tile = art_tile index + piece tile; palette = art_tile line + piece line
            n = d[0] if d else 0
            dd = bytearray(d)
            for k in range(n if n < 0x80 else 0):
                o = 1 + k*5 + 2
                if o + 1 < len(dd):
                    tw = ((dd[o] << 8) | dd[o+1]) + (at & 0x7FF)
                    dd[o] = (dd[o] & 0xF8) | ((tw >> 8) & 7); dd[o+1] = tw & 0xFF
            frame(cv, bytes(vram), bytes(dd), cfl, base_line=(at >> 13) & 3)
            cvs.append(cv)
        os.makedirs(os.path.dirname(os.path.join(out, name)), exist_ok=True)
        ok = sheet(cvs, os.path.join(out, name + '.png'), scale=4, per_row=12)
        print('ok' if ok else 'EMPTY', name, len(cvs), 'frames', SETPAL[s])
    except Exception as e:
        print('FAIL', name, repr(e))
