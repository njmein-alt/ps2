import sys, os
sys.path.insert(0, sys.argv[1]); from ps2lib import *
A = Asm('ps2.asm'); out = sys.argv[2]; BL = int(sys.argv[3]) if len(sys.argv) > 3 else 3
bp = pal(open('general/palettes/battle.bin','rb').read()); pp = pal(open('general/palettes/party.bin','rb').read())
P = pp[:32] + bp[32:64]
cfl = lambda line: (lambda c: P[line*16 + c])
E = [('weapons/knife','Art_BattleKnife','Map_WeaponKnife'),('weapons/sword','Art_BattleSword','Map_WeaponSword'),
 ('weapons/laser_sword','Art_BattleLaserSword','Map_WpnLaserSwd'),('weapons/laconian_sword','Art_BattleLacoSword','Map_WpnLacSword'),
 ('weapons/steel_bar','Art_BattleSteelBar','Map_WeaponBar'),('weapons/laser_bar','Art_BattleLaserBar','Map_WpnLaserBar'),
 ('weapons/fire_staff','Art_BattleFireStaff','Map_WpnFireStaff'),('weapons/bnugwo','Art_BattleBowgun','Map_WpnBowGun'),
 ('weapons/laser_shot_and_tsu','Art_BattleLaserShot','Map_TsuAndLaserShot'),('weapons/pulse_cannon','Art_BattlePulseCannon','Map_WeaponPulse'),
 ('weapons/ien_shot_fired','Art_BattleIenshotShoot','Map_WpnIenShotFired'),('weapons/ien_shot_hit_and_megid','Art_BattleIenshotAttack','Map_MegidAndIenShotAttack'),
 ('weapons/srehsal_thrown','Art_BattleSlasherThrow','Map_WpnSlasherThrown'),('weapons/srehsal_hit','Art_BattleSlasherAttack','Map_WpnSlasherAttack'),
 ('enemy_attacks/fetibna_acid_shot','Art_BattleAcidShot','Map_FanbiAcidShot'),
 ('techniques/foi','Art_BattleFoi','Map_TechFoi'),('techniques/gra_cast','Art_BattleGraCast','Map_TechGraCast'),('techniques/gra_hit','Art_BattleGraAttack','Map_TechGraAttack'),
 ('techniques/zan_cast','Art_BattleZanCast','Map_TechZanCast'),('techniques/zan_hit','Art_BattleZanAttack','Map_TechZanAttack'),
 ('techniques/tsu_cast','Art_BattleTsuCast','Map_TechTsuCast'),('techniques/gaj_cast','Art_BattleGajCast','Map_TechGajCast'),
 ('techniques/gaj_hit','Art_BattleGajAttack','Map_TechGajAttack'),('techniques/shift_cast','Art_BattleShiftCast','Map_TechShiftCast'),
 ('techniques/shift_hit','Art_BattleShiftAttack','Map_TechShiftAttack'),('techniques/sak_cast','Art_BattleSakCast','Map_TechSakCast'),
 ('techniques/deban_hit','Art_BattleDebanAttack','Map_TechDebanAttack'),('techniques/megid_cast','Art_BattleMegidCast','Map_TechMegidCast'),
 ('techniques/gen','Art_BattleGen','Map_TechGen'),('techniques/eijia_hit','Art_BattleEijiaAttack','Map_TechEijiaAttack')]
for name, art, mp in E:
    try:
        t = decomp(open(A.bin[art],'rb').read())[0]
        fl = A.table(mp)
        if not fl: fl = [mp]
        datas = [A.data(f) for f in fl if f in A.idx]
        # tile numbers may start at an offset (art loaded further into VRAM): rebase to the smallest tile used
        mins = []
        for d in datas:
            if d and 0 < d[0] < 0x80:
                mins += [((d[1+k*5+2] & 7) << 8) | d[1+k*5+3] for k in range(d[0]) if 5+k*5 < len(d)]
        base = min(mins) if mins else 0
        if base and max(mins) - base >= len(t)//32: base = 0
        cvs = []
        for d in datas:
            dd = bytearray(d)
            if dd and 0 < dd[0] < 0x80:
                for k in range(dd[0]):
                    o = 1 + k*5 + 2
                    if o + 1 >= len(dd): break
                    tw = (((dd[o] & 7) << 8) | dd[o+1]) - base
                    dd[o] = (dd[o] & 0xF8) | ((tw >> 8) & 7); dd[o+1] = tw & 0xFF
            cv = Canvas(); frame(cv, t, bytes(dd), cfl, BL); cvs.append(cv)
        os.makedirs(os.path.dirname(os.path.join(out, name)), exist_ok=True)
        ok = sheet_cropped(cvs, os.path.join(out, name + '.png'), bg=(40, 40, 60), scale=3, per_row=8)
        print('ok' if ok else 'EMPTY', name, len(fl), len(t)//32, 'base', hex(base))
    except Exception as e: print('FAIL', name, repr(e))
