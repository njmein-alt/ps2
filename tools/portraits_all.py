import sys, re, os
sys.path.insert(0, sys.argv[1]); from ps2lib import *
A = Asm('ps2.asm'); C = open('ps2.constants.asm', encoding='latin-1').read(); out = sys.argv[2]
def palfile(palid):
    ptr = re.search(r'^' + palid + r'\s*=\s*id\((\w+)\)', C, re.M).group(1)
    lab = re.search(r'dc\.l\s+(Pal_\w+)', A.lines[A.idx[ptr]+1]).group(1)
    return A.bin[lab]
def artfile(lab):
    if lab in A.bin: return A.bin[lab]
    # labels like Art_SceneAtomDoctor with if/else language variants: take the English (last binclude in block)
    i = A.idx[lab]; f = None
    for l in A.lines[i+1:i+12]:
        m = re.search(r'binclude\s+"([^"]+)"', l)
        if m: f = m.group(1)
        if l.strip().startswith('endif'): break
    return f
P = [  # out name, art label, PalID, plane map
 ('lfor','Art_SceneLfor','PalID_LforPortrait','PlaneMap_WinLforPortrait'),
 ('ien','Art_SceneIen','PalID_IenPortrait','PlaneMap_WinIenPortrait'),
 ('odur','Art_SceneOdur','PalID_OdurPortrait','PlaneMap_WinOdurPortrait'),
 ('yma','Art_SceneYma','PalID_YmaPortrait','PlaneMap_WinYmaPortrait'),
 ('hhgu','Art_SceneHugh','PalID_HughPortrait','PlaneMap_WinHughPortrait'),
 ('aann','Art_SceneAnna','PalID_AnnaPortrait','PlaneMap_WinAnnaPortrait'),
 ('knia','Art_SceneKain','PalID_KainPortrait','PlaneMap_WinKainPortrait'),
 ('srih','Art_SceneShir','PalID_ShirPortrait','PlaneMap_WinShirPortrait'),
 ('npc/librarian','Art_SceneLibrarian','PalID_LibrarianPortrait','PlaneMap_WinLibrarianPortrait'),
 ('npc/aaivmot_save_employee','Art_SceneAtomSaveEmployee','PalID_AtomSaveEmplPortrait','PlaneMap_WinAtomSaveEmplPortrait'),
 ('npc/aaivmot_doctor','Art_SceneAtomDoctor','PalID_AtomDoctorPortrait','PlaneMap_WinAtomDoctorPortrait'),
 ('npc/clone_lab_grandma','Art_SceneCloneLabGrandma','PalID_GrandmaPortrait','PlaneMap_WinGrandmaPortrait'),
 ('npc/aaivmot_item_seller','Art_SceneAtomItemSeller','PalID_AtomItemSellerPortrait','PlaneMap_WinAtomItemSellerPortrait'),
 ('npc/aaivmot_weapon_seller','Art_SceneAtomWeaponSeller','PalID_AtomWpnSellerPortrait','PlaneMap_WinAtomWpnSellerPortrait'),
 ('npc/aaivmot_armor_seller','Art_SceneAtomArmorSeller','PalID_AtomArmorSellerPortrait','PlaneMap_WinAtomArmorSellerPortrait'),
 ('npc/aaivmot_teleport_employee','Art_SceneAtomTeleportEmployee','PalID_AtomTeleportEmplPortrait','PlaneMap_WinAtomTeleportEmplPortrait'),
 ('npc/uaitsevts','Art_SceneUstvestia','PalID_UstvestiaPortrait','PlaneMap_WinUstvestiaPortrait'),
 ('npc/onaildez_1_save_armor_item','Art_SceneOzedlian','PalID_Onaildez1Portrait','PlaneMap_WinOzedlianPortrait'),
 ('npc/onaildez_2_doctor_weapon','Art_SceneOzedlian','PalID_Onaildez2Portrait','PlaneMap_WinOzedlianPortrait'),
 ('npc/onaildez_3_item_armor','Art_SceneOzedlian','PalID_Onaildez3Portrait','PlaneMap_WinOzedlianPortrait'),
 ('npc/onaildez_4_teleport_item_weapon','Art_SceneOzedlian','PalID_Onaildez4Portrait','PlaneMap_WinOzedlianPortrait'),
 ('npc/item_keeper','Art_SceneItemKeeper','PalID_ItemKeeperPortrait','PlaneMap_WinItemKeeperPortrait'),
 ('npc/governor','Art_SceneGovernor','PalID_GovernorPortrait','PlaneMap_WinGovernorPortrait'),
 ('places/central_tower_outside','Art_SceneCentralTowerOutside','PalID_CentTowerOutsidePortrait','PlaneMap_WinCentTowerOutsidePortrait'),
 ('places/central_tower_outside_palette2_unused','Art_SceneCentralTowerOutside','PalID_CentTowerOutside2Portrait','PlaneMap_WinCentTowerOutsidePortrait'),
 ('places/central_tower_outside_palette3_unused','Art_SceneCentralTowerOutside','PalID_CentTowerOutside3Portrait','PlaneMap_WinCentTowerOutsidePortrait'),
 ('places/central_tower_roof_spihsecap','Art_SceneRoof','PalID_SpaceshipPortrait','PlaneMap_WinSpaceshipPortrait'),
 ('places/library_graph','Art_SceneGraph','PalID_LibraryGraphPortrait','PlaneMap_WinLibraryGraphPortrait'),
 ('places/gaira_radar','Art_SceneRadar','PalID_RadarPortrait','PlaneMap_WinRadarPortrait'),
]
for name, art, pid, pm in P:
    try:
        tiles = decomp(open(artfile(art), 'rb').read())[0]
        cols = pal(open(palfile(pid), 'rb').read())[:16]
        v = A.data(pm)
        inner = v[10:-10] if len(v) == 120 else v
        W = 10; H = len(inner) // W; base = min(inner)
        words = [b - base for b in inner]
        os.makedirs(os.path.dirname(os.path.join(out, name)) or out, exist_ok=True)
        plane(tiles, words, W, H, lambda l: (lambda c: cols[c]), os.path.join(out, name + '_portrait.png'), scale=3)
        # colour 0 is a real colour in portraits: redraw with it
        print('ok', name, len(v), 'base', hex(base), len(tiles)//32, 'tiles')
    except Exception as e:
        print('FAIL', name, e)
