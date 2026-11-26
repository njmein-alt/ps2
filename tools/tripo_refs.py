"""Build ChatGPT/Tripo reference crops for every 3D-worthy object, plus objects.csv.
Usage: python -I tripo_refs.py <tools dir> <repo assets dir> <out dir>   (run inside the disassembly folder)"""
import sys, re, os, csv, shutil
from collections import Counter
sys.path.insert(0, sys.argv[1])
from ps2lib import *

ASSETS, OUT = sys.argv[2], sys.argv[3]
A = Asm('ps2.asm')
C = open('ps2.constants.asm', encoding='latin-1').read()
BG = (214, 214, 220)
S = 8
party = pal(open('general/palettes/party.bin', 'rb').read())


def palfile(palid):
    ptr = re.search(r'^' + palid + r'\s*=\s*id\((\w+)\)', C, re.M).group(1)
    return A.bin[re.search(r'dc\.l\s+(Pal_\w+)', A.lines[A.idx[ptr] + 1]).group(1)]


def save(cv, path, scale=S, pad=2):
    if not cv.px:
        return False
    x0, y0, x1, y1 = cv.bbox()
    W = x1 - x0 + pad * 2
    H = y1 - y0 + pad * 2
    img = [[BG] * W for _ in range(H)]
    for (X, Y), c in cv.px.items():
        img[Y - y0 + pad][X - x0 + pad] = c
    fastpng(path, img, scale)
    return True


rows = []


def add(group, oid, name, desc, refs, notes=''):
    full = os.path.abspath(OUT).replace('/', '\\')
    v = os.path.join(full, 'views', group, oid)
    os.makedirs(v, exist_ok=True)
    rows.append({'id': oid, 'group': group, 'name': name, 'description': desc,
                 'reference_folder': 'refs/%s/%s' % (group, oid), 'views_folder': 'views/%s/%s' % (group, oid),
                 'references': ' '.join(refs), 'notes': notes,
                 'save_front': os.path.join(v, 'front.png'), 'save_left': os.path.join(v, 'left.png'),
                 'save_right': os.path.join(v, 'right.png'), 'save_back': os.path.join(v, 'back.png'),
                 'reference_folder_full': os.path.join(full, 'refs', group, oid)})


def outdir(group, oid):
    d = os.path.join(OUT, 'refs', group, oid)
    os.makedirs(d, exist_ok=True)
    return d


# ---------- party ----------
PARTY = [('rolf', 'Rolf', 0x3000, 0, 'Agent; blue hair, gold headband, silver armour over a blue suit'),
         ('nei', 'Nei', 0x3900, 1, 'Numan girl; purple hair, pointed ears, purple outfit and boots'),
         ('rudo', 'Rudo', 0x5400, 0, 'Hunter; blond, black and silver armour, big gun'),
         ('amy', 'Amy', 0x4200, 0, 'Doctor; red hair, white cape, yellow outfit'),
         ('hugh', 'Hugh', 0x5D00, 1, 'Biologist; purple hair, green outfit'),
         ('anna', 'Anna', 0x4B00, 0, 'Guardian; long blonde hair, blue outfit'),
         ('kain', 'Kain', 0x5D00, 0, 'Wrecker; blue-grey hair, red outfit'),
         ('shir', 'Shir', 0x4200, 1, 'Thief; green hair, light blue outfit')]
BATTLE_ART = {'Rolf': 'Art_BattleRolf', 'Nei': 'Art_BattleNei', 'Rudo': 'Art_BattleRudo', 'Amy': 'Art_BattleAmyShir',
              'Hugh': 'Art_BattleHughKain', 'Anna': 'Art_BattleAnna', 'Kain': 'Art_BattleHughKain', 'Shir': 'Art_BattleAmyShir'}
BATTLE_LINE = {'Rolf': 0, 'Nei': 1, 'Rudo': 0, 'Amy': 0, 'Hugh': 1, 'Anna': 0, 'Kain': 0, 'Shir': 1}
walk = decomp(open('general/objects/art/character_sprite_sheets.bin', 'rb').read())[0]


def walk_frame(base, f, line, flip):
    cv = Canvas()
    for cx in range(2):
        for cy in range(4):
            dx = (1 - cx) * 8 if flip else cx * 8
            cv.tile(walk, base + f + cx * 4 + cy, dx, cy * 8, flip, 0, lambda c: party[line * 16 + c])
    return cv


for i, (oid, nm, off, line, desc) in enumerate(PARTY, 1):
    gid = '%02d_%s' % (i, oid)
    d = outdir('party', gid)
    refs = []
    shutil.copy(os.path.join(ASSETS, 'portraits/party/%s_portrait.png' % oid), os.path.join(d, 'portrait_face.png'))
    refs.append('portrait_face.png')
    base = (off - 0x3000) // 32
    for nmv, f, flip in [('front', 0x08, 0), ('back', 0x20, 0), ('left', 0x38, 0), ('right', 0x38, 1)]:
        save(walk_frame(base, f, line, flip), os.path.join(d, 'map_sprite_%s.png' % nmv))
        refs.append('map_sprite_%s.png' % nmv)
    tiles = decomp(open(A.bin[BATTLE_ART[nm]], 'rb').read())[0]
    for k, f in enumerate(A.table('Mapping_Battle' + nm)):
        cv = Canvas()
        sprite_frame(cv, tiles, A.data(f), lambda l: (lambda c: party[(l & 1) * 16 + c]), BATTLE_LINE[nm])
        tag = f.split('_', 2)[-1].lower()
        if save(cv, os.path.join(d, 'battle_back_%d_%s.png' % (k, tag))):
            refs.append('battle_back_%d_%s.png' % (k, tag))
    add('party', gid, nm, desc, refs,
        'Battle sprites show the BACK of the character. Portrait = face; battle sprite = body proportions; map sprites = costume from all four sides.')

# ---------- map NPCs and story figures ----------
SETPAL = {0: 'PalID_MotaTown', 1: 'PalID_MotaTown', 2: 'PalID_DezoTown', 3: 'PalID_Climatrol', 4: 'PalID_Tube',
          5: 'PalID_EsperMansion', 6: 'PalID_Guaron', 7: 'PalID_ShureNido', 8: 'PalID_BiosystemsLab', 9: 'PalID_Roron',
          0xA: 'PalID_MotaOverworld', 0xB: 'PalID_EsperMansion', 0xC: 'PalID_Noah'}


def setarts(n):
    i = A.idx['MapSprite_%X' % n]
    res = []
    for k, l in enumerate(A.lines[i + 1:i + 40]):
        m = re.search(r'dc\.l\s+(Art_\w+)', l)
        if m:
            res.append((m.group(1), int(re.search(r'\$([0-9A-F]+)', A.lines[i + 2 + k]).group(1), 16) // 32))
        if l.startswith('; ====') and res:
            break
    return res


def obj_frames(s, at, mp):
    vram = bytearray(0x800 * 32)
    for art, base in setarts(s):
        t = decomp(open(A.bin[art], 'rb').read())[0]
        vram[base * 32:base * 32 + len(t)] = t
    P = party[:32] + pal(open(palfile(SETPAL[s]), 'rb').read())[:32]
    cvs = []
    for f in A.table(mp):
        d = bytearray(A.data(f))
        n = d[0] if d and d[0] < 0x80 else 0
        for k in range(n):
            o = 1 + k * 5 + 2
            tw = ((d[o] << 8) | d[o + 1]) + (at & 0x7FF)
            d[o] = (d[o] & 0xF8) | ((tw >> 8) & 7)
            d[o + 1] = tw & 0xFF
        cv = Canvas()
        frame(cv, bytes(vram), bytes(d), lambda l: (lambda c: P[l * 16 + c]), (at >> 13) & 3)
        cvs.append(cv)
    return cvs


WALKERS = [('motavia_young_man', 'Motavian townsman (young man)', 0, 0x431, 'Map_MotaYoungMan', None),
           ('motavia_young_woman', 'Motavian townswoman (young woman)', 0, 0x246A, 'Map_MotaYoungWoman', None),
           ('motavia_old_man', 'Motavian old man', 0, 0x24BE, 'Map_MotaOldMan', None),
           ('motavia_child', 'Motavian child', 0, 0x2493, 'Map_MotaChild', None),
           ('motavian', 'Motavian (native hooded people of Motavia)', 1, 0x400, 'loc_59F62', None),
           ('dezolian', 'Dezolian (native of Dezolis)', 2, 0x2400, 'loc_59EBA', 'portraits/npc/dezolian_1_save_armor_item_portrait.png'),
           ('esper', 'Esper (robed monk of the Esper Mansion)', 5, 0x400, 'loc_5C806', None),
           ('musk_cat', 'Musk cat (talking cat)', 3, 0x400, 'loc_5A394', None)]
n = 0
for oid, desc, s, at, mp, portrait in WALKERS:
    n += 1
    gid = '%02d_%s' % (n, oid)
    d = outdir('npcs', gid)
    refs = []
    cvs = obj_frames(s, at, mp)
    for nmv, k in [('back', 1), ('front', 4), ('left', 7), ('right', 10)]:
        if k < len(cvs) and save(cvs[k], os.path.join(d, 'map_sprite_%s.png' % nmv)):
            refs.append('map_sprite_%s.png' % nmv)
    for k in range(12, len(cvs)):
        if save(cvs[k], os.path.join(d, 'map_sprite_extra_%d.png' % k)):
            refs.append('map_sprite_extra_%d.png' % k)
    if portrait:
        shutil.copy(os.path.join(ASSETS, portrait), os.path.join(d, 'portrait_face.png'))
        refs.append('portrait_face.png')
    add('npcs', gid, oid.replace('_', ' ').title(), desc, refs,
        'Only small map sprites exist (stocky because they are tiny): keep costume and colours, use the same body proportions as the party figures.')

STORY = [('teim', 'Teim (girl in a green dress, blue hair)', 4, 0x2444, 'Map_Teim', None),
         ('darum', 'Darum (bald bandit with a sword)', 4, 0x248A, 'Map_Darum', None),
         ('lutz', 'Lutz (Esper leader, white robes)', None, None, None, 'screens/cutscenes/lutz.png'),
         ('neifirst', "Neifirst (Nei's dark twin)", 6, 0x450, 'loc_5D17A', None),
         ('earthman', 'Earthman (crew of the space station)', 0xC, 0x44C, 'loc_5D986', None)]
for oid, desc, s, at, mp, portrait in STORY:
    n += 1
    gid = '%02d_%s' % (n, oid)
    d = outdir('npcs', gid)
    refs = []
    for k, cv in enumerate(obj_frames(s, at, mp) if mp else []):
        if save(cv, os.path.join(d, 'map_sprite_%02d.png' % k)):
            refs.append('map_sprite_%02d.png' % k)
    if portrait:
        shutil.copy(os.path.join(ASSETS, portrait), os.path.join(d, 'portrait_scene.png'))
        refs.append('portrait_scene.png')
    add('npcs', gid, oid.replace('_', ' ').title(), desc, refs,
        'Map sprite frames in game order (12 frames = 3 each back, front, left, right; fewer = poses).')

# ---------- enemies ----------
battlepal = pal(open('general/palettes/battle.bin', 'rb').read())
L = A.lines
i0 = A.idx['EnemyData']
names = [l.split(':')[0] for l in L[i0:] if re.match(r'^Enemy_\w+:', l)]
cache = {}
firstof = {}
for k, name in enumerate(names, 1):
    i = A.idx[name]
    pw = art = mp = None
    for l in L[i + 1:i + 30]:
        if re.match(r'^Enemy_\w+:', l):
            break
        if 'Palette data' in l and pw is None:
            pw = [int(v, 16) for v in re.findall(r'\$([0-9A-Fa-f]{4})', l)]
        m = re.search(r'dc\.l\s+(Art_\w+)', l)
        art = art or (m and m.group(1))
        m = re.search(r'dc\.l\s+(\w+)\s*;\s*Sprite mappings', l)
        mp = mp or (m and m.group(1))
    if art not in cache:
        cache[art] = bytes(32) + decomp(open(A.bin[art], 'rb').read())[0]
    ep = [(0, 0, 0)] + pal(b''.join(v.to_bytes(2, 'big') for v in pw))

    def cfl(l, ep=ep):
        return (lambda c: ep[c]) if l == 2 else (lambda c: battlepal[l * 16 + c])
    cvs = []
    for f in A.table(mp):
        if f not in A.idx:
            continue
        cv = Canvas()
        frame(cv, cache[art], A.data(f), cfl, 2)
        cvs.append(cv)
    body, fx = split_body_effects(cvs)
    nice = re.sub(r'(?<!^)(?=[A-Z])', '_', name[6:]).lower()
    fam = os.path.splitext(os.path.basename(A.bin[art]))[0]
    gid = '%03d_%s' % (k, nice)
    d = outdir('enemies', gid)
    refs = []
    if save(body[0], os.path.join(d, 'battle_front_idle.png')):
        refs.append('battle_front_idle.png')
    for j, cv in enumerate(body[1:], 1):
        if save(cv, os.path.join(d, 'battle_front_pose_%02d.png' % j)):
            refs.append('battle_front_pose_%02d.png' % j)
    base = firstof.setdefault(fam, gid)
    note = 'Battle sprites show only the FRONT; design the sides and back to match.'
    if base != gid:
        note += ' Same sculpt as %s with different colours: make that one first and attach its accepted views.' % base
    add('enemies', gid, name[6:], 'Enemy "%s" (art family: %s)' % (name[6:], fam), refs, note)


# ---------- props and vehicles ----------
def plain(art, mp, line_pal):
    t = decomp(open(A.bin[art], 'rb').read())[0]
    out = []
    for f in (A.table(mp) or [mp]):
        if f not in A.idx:
            continue
        cv = Canvas()
        frame(cv, t, A.data(f), lambda l: (lambda c: line_pal[c]), 0)
        out.append(cv)
    return out


PROPS = [('jet_scooter', 'Jet scooter (hover vehicle)', lambda: obj_frames(0xA, 0x400, 'Map_JetScooter')),
         ('treasure_chest_motavia', 'Treasure chest (Motavia dungeons)', lambda: obj_frames(9, 0x249D, 'loc_5D942')),
         ('treasure_chest_dezolis', 'Treasure chest (Dezolis and labs)', lambda: obj_frames(8, 0x248A, 'loc_5D700')),
         ('dungeon_door', 'Dungeon door (closed and opening)', lambda: obj_frames(9, 0x44B7, 'loc_5D4F8')),
         ('cryogenic_chamber', 'Cryogenic chamber (Esper Mansion)', lambda: obj_frames(5, 0x647D, 'loc_5C866')),
         ('cryogenic_chamber_bed', 'Cryogenic chamber bed', lambda: obj_frames(5, 0x245A, 'loc_5C8A2')),
         ('lutz_chair', "Lutz's chair", lambda: obj_frames(5, 0x6449, 'loc_5C8E4'))]
WEAPONS = [('knife', 'Knife', 'Art_BattleKnife', 'Map_WeaponKnife'), ('sword', 'Sword', 'Art_BattleSword', 'Map_WeaponSword'),
           ('laser_sword', 'Laser sword', 'Art_BattleLaserSword', 'Map_WpnLaserSwd'),
           ('laconian_sword', 'Laconian sword', 'Art_BattleLacoSword', 'Map_WpnLacSword'),
           ('steel_bar', 'Steel bar', 'Art_BattleSteelBar', 'Map_WeaponBar'), ('laser_bar', 'Laser bar', 'Art_BattleLaserBar', 'Map_WpnLaserBar'),
           ('fire_staff', 'Fire staff', 'Art_BattleFireStaff', 'Map_WpnFireStaff'), ('bowgun', 'Bowgun', 'Art_BattleBowgun', 'Map_WpnBowGun'),
           ('slasher', 'Slasher (boomerang blade)', 'Art_BattleSlasherThrow', 'Map_WpnSlasherThrown')]
n = 0
for oid, desc, fn in PROPS:
    n += 1
    gid = '%02d_%s' % (n, oid)
    d = outdir('props', gid)
    refs = []
    for k, cv in enumerate(fn()):
        if save(cv, os.path.join(d, 'sprite_%02d.png' % k)):
            refs.append('sprite_%02d.png' % k)
    add('props', gid, oid.replace('_', ' ').title(), desc, refs,
        'Map sprites are seen from above at an angle; the first frame is the resting state.')
n += 1
gid = '%02d_spaceship' % n
shutil.copy(os.path.join(ASSETS, 'portraits/places/central_tower_roof_spaceship_portrait.png'),
            os.path.join(outdir('props', gid), 'portrait_scene.png'))
add('props', gid, 'Spaceship', 'Spaceship on the Central Tower roof', ['portrait_scene.png'], 'Only one view exists (a cut-scene picture).')
for oid, desc, art, mp in WEAPONS:
    n += 1
    gid = '%02d_%s' % (n, oid)
    d = outdir('props', gid)
    refs = []
    for k, cv in enumerate(plain(art, mp, party[:16])):
        if save(cv, os.path.join(d, 'swing_%02d.png' % k)):
            refs.append('swing_%02d.png' % k)
    add('props', gid, desc, desc + ' (weapon)', refs,
        'Frames are the swing or shot animation; colours are approximate. Show the weapon alone, upright, as a prop.')

with open(os.path.join(OUT, 'objects.csv'), 'w', newline='', encoding='utf-8') as f:
    w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
    w.writeheader()
    w.writerows(rows)
print(len(rows), 'objects', Counter(r['group'] for r in rows))
