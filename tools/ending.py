import sys
sys.path.insert(0, sys.argv[1])
sys.argv = [sys.argv[0], sys.argv[1], sys.argv[2]]
exec(open(sys.argv[1] + '/screens.py', encoding='utf-8').read().split('# Logo')[0])
loads = [(0x40200000, art('ending/art/portraits.bin')), (0x50000002, art('ending/art/background.bin')), (0x60000002, art('ending/art/credits_font.bin'))]
bg = ('PlaneMap_EndingBackground', 0x60000003, 40, 28, 0)
screen('ending/ending_background', loads, [bg], ['PalID_Credits'], 40, 28)
for who, lab, at in [('odur','PlaneMap_EndingOdur',0x4108),('yma','PlaneMap_EndingYma',0x4128),('knia','PlaneMap_EndingKain',0x4108),
                     ('srih','PlaneMap_EndingShir',0x4108),('hhgu','PlaneMap_EndingHugh',0x4128),('aann','PlaneMap_EndingAnna',0x4108)]:
    screen('ending/ending_%s' % who, loads, [bg, (lab, (at << 16) | 3, 16, 24, 1)], ['PalID_Credits', 'PalID_Ending' + who.capitalize()], 40, 28)
lfor = [('PlaneMap_EndingLforChunk7',0x4680,40,1),('PlaneMap_EndingLforChunk6',0x4600,40,3),('PlaneMap_EndingLforChunk5',0x4580,40,5),
        ('PlaneMap_EndingLforChunk4',0x4500,40,7),('PlaneMap_EndingLforChunk3',0x4480,40,9),('PlaneMap_EndingLforChunk2',0x4400,40,11),
        ('PlaneMap_EndingLforChunk1',0x4380,40,13)]
screen('ending/ending_lfor', loads, [bg] + [(l, (a << 16) | 3, w, h, 1) for l, a, w, h in lfor], ['PalID_Credits', 'PalID_EndingLfor'], 40, 28)
