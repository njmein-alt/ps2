import sys, re, os
sys.path.insert(0, sys.argv[1]); from ps2lib import *
A = Asm('ps2.asm'); C = open('ps2.constants.asm', encoding='latin-1').read(); out = sys.argv[2]
def palfile(palid):
    ptr = re.search(r'^' + palid + r'\s*=\s*id\((\w+)\)', C, re.M).group(1)
    lab = re.search(r'dc\.l\s+(Pal_\w+)', A.lines[A.idx[ptr]+1]).group(1)
    return A.bin[lab]
def artfile(lab):
    if lab in A.bin: return A.bin[lab]
    # labels like Art_SceneMotaDoctor with if/else language variants: take the English (last binclude in block)
    i = A.idx[lab]; f = None
    for l in A.lines[i+1:i+12]:
        m = re.search(r'binclude\s+"([^"]+)"', l)
        if m: f = m.group(1)
        if l.strip().startswith('endif'): break
    return f
P = [  # out name, art label, PalID, plane map
 ('rolf','Art_SceneRolf','PalID_RolfPortrait','PlaneMap_WinRolfPortrait'),
 ('nei','Art_SceneNei','PalID_NeiPortrait','PlaneMap_WinNeiPortrait'),
 ('rudo','Art_SceneRudo','PalID_RudoPortrait','PlaneMap_WinRudoPortrait'),
 ('amy','Art_SceneAmy','PalID_AmyPortrait','PlaneMap_WinAmyPortrait'),
 ('hugh','Art_SceneHugh','PalID_HughPortrait','PlaneMap_WinHughPortrait'),
 ('anna','Art_SceneAnna','PalID_AnnaPortrait','PlaneMap_WinAnnaPortrait'),
 ('kain','Art_SceneKain','PalID_KainPortrait','PlaneMap_WinKainPortrait'),
 ('shir','Art_SceneShir','PalID_ShirPortrait','PlaneMap_WinShirPortrait'),
 ('npc/librarian','Art_SceneLibrarian','PalID_LibrarianPortrait','PlaneMap_WinLibrarianPortrait'),
 ('npc/motavia_save_employee','Art_SceneMotaSaveEmployee','PalID_MotaSaveEmplPortrait','PlaneMap_WinMotaSaveEmplPortrait'),
 ('npc/motavia_doctor','Art_SceneMotaDoctor','PalID_MotaDoctorPortrait','PlaneMap_WinMotaDoctorPortrait'),
 ('npc/clone_lab_grandma','Art_SceneCloneLabGrandma','PalID_GrandmaPortrait','PlaneMap_WinGrandmaPortrait'),
 ('npc/motavia_item_seller','Art_SceneMotaItemSeller','PalID_MotaItemSellerPortrait','PlaneMap_WinMotaItemSellerPortrait'),
 ('npc/motavia_weapon_seller','Art_SceneMotaWeaponSeller','PalID_MotaWpnSellerPortrait','PlaneMap_WinMotaWpnSellerPortrait'),
 ('npc/motavia_armor_seller','Art_SceneMotaArmorSeller','PalID_MotaArmorSellerPortrait','PlaneMap_WinMotaArmorSellerPortrait'),
 ('npc/motavia_teleport_employee','Art_SceneMotaTeleportEmployee','PalID_MotaTeleportEmplPortrait','PlaneMap_WinMotaTeleportEmplPortrait'),
 ('npc/ustvestia','Art_SceneUstvestia','PalID_UstvestiaPortrait','PlaneMap_WinUstvestiaPortrait'),
 ('npc/dezolian_1_save_armor_item','Art_SceneDezolian','PalID_Dezolian1Portrait','PlaneMap_WinDezolianPortrait'),
 ('npc/dezolian_2_doctor_weapon','Art_SceneDezolian','PalID_Dezolian2Portrait','PlaneMap_WinDezolianPortrait'),
 ('npc/dezolian_3_item_armor','Art_SceneDezolian','PalID_Dezolian3Portrait','PlaneMap_WinDezolianPortrait'),
 ('npc/dezolian_4_teleport_item_weapon','Art_SceneDezolian','PalID_Dezolian4Portrait','PlaneMap_WinDezolianPortrait'),
 ('npc/item_keeper','Art_SceneItemKeeper','PalID_ItemKeeperPortrait','PlaneMap_WinItemKeeperPortrait'),
 ('npc/governor','Art_SceneGovernor','PalID_GovernorPortrait','PlaneMap_WinGovernorPortrait'),
 ('places/central_tower_outside','Art_SceneCentralTowerOutside','PalID_CentTowerOutsidePortrait','PlaneMap_WinCentTowerOutsidePortrait'),
 ('places/central_tower_outside_palette2_unused','Art_SceneCentralTowerOutside','PalID_CentTowerOutside2Portrait','PlaneMap_WinCentTowerOutsidePortrait'),
 ('places/central_tower_outside_palette3_unused','Art_SceneCentralTowerOutside','PalID_CentTowerOutside3Portrait','PlaneMap_WinCentTowerOutsidePortrait'),
 ('places/central_tower_roof_spaceship','Art_SceneRoof','PalID_SpaceshipPortrait','PlaneMap_WinSpaceshipPortrait'),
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
