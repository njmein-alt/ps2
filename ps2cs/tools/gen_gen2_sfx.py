"""gen_gen2_sfx.py - sound effects: generation:2's own (assets/gen2/sfx, the 67 samples of
SOUND.DAT's effect bank) in place of the original's ($A0-$D6, Ids.SFX_*), for both graphics modes.

gen2 stores no names for its samples. Where gen2's code or data shows when it plays one, the pairing
follows it: the menu cursor is the sample gen2's menus play most (its sound helper's number 1,
SLPM_625.53 0x134ba8); the battle sounds are the ones gen2's own animations play for the same
monsters, techniques and party members (the sample in each animation step's high half: MONDAT and
BTLDAT, gen_gen2_enemies.py), the most common for each original sound. The rest (the field's) are
paired by ear-free measures (length, tone or noise, pitch and its direction): a best guess, to be
corrected by listening. Change a pairing in SFX below and run this again.

How gen2 plays a sample (worked out from SLPM_625.53): 0x138730 sends a note to the sound driver;
SOUND.DAT entry 26 is one instrument whose key K plays sample K - 12. Callers: the sound helper
(0x134ba8, numbers 1-11 for samples 3, 1, 0, 2, 46, 14, 7, -, 13, 12, 58: 1-4 the menus' cursor,
confirm, cancel and buzzer); event scripts (0x11b3b8, a key in EVENT.DAT's commands); timed sound
patterns (0x118600, table 0x249698); and the battle queue (0x14a230), fed by the animations.

Writes unity/Assets/PhantasyStar2/Resources/Ps2Sfx/g2_NNN.wav (every gen2 sample, by its number: the
Gen 2 battles play the ones gen2's own animations name) and sfx.txt ('XX NNN': the original's sound
XX plays sample NNN; Ps2TestScene.PlaySfx).

    python ps2cs/tools/gen_gen2_sfx.py
"""
import os
import shutil

repo = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
SRC = os.path.join(repo, 'assets', 'gen2', 'sfx')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Sfx')

# the original's sound -> gen2's sample (assets/gen2/sfx/NNN.wav)
SFX = {
    0xA0: 3,    # SELECTION: a short pure blip
    0xA1: 0,    # LEVEL_UP: rising notes
    0xA2: 14,   # ITEM_RECEIVED: a two-step chime
    0xA3: 41,   # EXPLOSION: a long low rumble
    0xA4: 2,    # MAP_CHANGED: a short falling swish
    0xA5: 19,   # FELL_IN_HOLE: a falling tone
    0xA6: 46,   # REVIVED: a rising sweep
    0xA7: 50,   # POISON_CURED: sparkling arcs
    0xA8: 10,   # ALARM: a rising siren
    0xA9: 9,    # HIDAPIPE: sweeping sparkles
    0xAA: 52,   # TELEPORT: rising lines
    0xAB: 44,   # DOOR_OPEN: a sliding hiss
    0xAC: 34,   # DAM_OPENED: a long rushing noise
    0xAD: 47,   # JET_SCOOTER: a low engine wobble
    0xAE: 58,   # SPACESHIP_DEPARTED: a long hum, up and down
    0xAF: 40,   # SPACESHIP_LANDED: a long steady hum
    0xB0: 29,   # DANGEROUS_FLOOR: a short zap
    0xB1: 55,   # MUSIK: held notes
    0xB2: 33,   # BOOMERANG: a looping whirr
    0xB3: 26,   # SWORD: Rolf's swing in gen2
    0xB4: 25,   # CLAW: Nei's swing
    0xB5: 31,   # SLASHER: Anna's throw
    0xB6: 27,   # SHOTGUN: Rudo's gun
    0xB7: 36,   # STRONG_GUN: Rudo's gun, the second sound
    0xB8: 31,
    0xB9: 28,
    0xBA: 60,   # DAMAGE_RED_SCREEN: the hit gen2's attacks land with
    0xBB: 9,    # FOI
    0xBC: 40,   # ZAN
    0xBD: 50,   # VOL
    0xBE: 41,   # TSU
    0xBF: 42,   # SHINB
    0xC0: 48,   # EIJIA
    0xC1: 10,   # GAJ
    0xC2: 55,   # DEBAN
    0xC3: 55,   # HEALED
    0xC4: 11,
    0xC5: 29,   # NEIFIRST_ATTACK
    0xC6: 25,   # WHIP
    0xC7: 50,   # WHISTLE_ATTACK
    0xC8: 12,   # POLEZI_ATTACK
    0xC9: 47,   # PULSER_ATTACK
    0xCA: 47,   # TERAKITE_ATTACK
    0xCB: 29,   # FIRE_ANT_ATTACK
    0xCC: 59,   # BEE_ATTACK
    0xCD: 49,   # AMOEBA_ATTACK
    0xCE: 22,   # BLASTER_ATTACK
    0xCF: 51,   # VAN_ATTACK
    0xD0: 45,   # SPINNER_ATTACK
    0xD1: 39,   # MOSQUITO_ATTACK
    0xD2: 5,    # LOCUST_ATTACK
    0xD3: 21,   # ARMY_EYE_ATTACK
    0xD4: 20,   # ENEMY_KILLED: a falling burst
    0xD5: 32,   # PAUSE
    0xD6: 25,   # UNPAUSE
}


def main():
    os.makedirs(OUT, exist_ok=True)
    names = sorted(f for f in os.listdir(SRC) if f.endswith('.wav'))
    for f in names:                       # every sample, by gen2's number (its animations name them)
        shutil.copyfile(os.path.join(SRC, f), os.path.join(OUT, f'g2_{f}'))
    for f in os.listdir(OUT):             # (the per-sound copies of before)
        if f.startswith('sfx_') and f.endswith('.wav'):
            os.remove(os.path.join(OUT, f))
            if os.path.exists(os.path.join(OUT, f + '.meta')):
                os.remove(os.path.join(OUT, f + '.meta'))
    with open(os.path.join(OUT, 'sfx.txt'), 'w', encoding='utf-8', newline=chr(10)) as fo:
        for sid, n in sorted(SFX.items()):
            fo.write(f'{sid:02X} {n}' + chr(10))
    print(f'{len(names)} samples, {len(SFX)} sounds')


if __name__ == '__main__':
    main()
