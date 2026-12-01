"""gen_gen2_sfx.py - sound effects: generation:2's own (assets/gen2/sfx, the 67 samples of
SOUND.DAT's effect bank) in place of the original's ($A0-$D6, Ids.SFX_*), for both graphics modes.

gen2 stores no names for its samples, so each original sound is paired with the sample most like
it by ear-free measures (length, tone or noise, pitch and its direction, how many hits): a best
guess, to be corrected by listening. Change a pairing in SFX below and run this again.

Writes unity/Assets/PhantasyStar2/Resources/Ps2Sfx/sfx_XX.wav (XX = the original's number, hex);
the game plays sfx_XX for sound XX (Ps2TestScene.PlaySfx), none when the file is missing.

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
    0xB3: 59,   # SWORD: a quick swish
    0xB4: 39,   # CLAW: a short scrape
    0xB5: 45,   # SLASHER: a rising whoosh
    0xB6: 22,   # SHOTGUN: rapid shots
    0xB7: 48,   # STRONG_GUN: heavy shots
    0xB8: 31,
    0xB9: 28,
    0xBA: 1,    # DAMAGE_RED_SCREEN: a low thud
    0xBB: 63,   # FOI: a fire burst
    0xBC: 42,   # ZAN: a falling wind
    0xBD: 57,   # VOL
    0xBE: 53,   # TSU: crackling thunder
    0xBF: 61,   # SHINB
    0xC0: 35,   # EIJIA
    0xC1: 64,   # GAJ
    0xC2: 36,   # DEBAN
    0xC3: 18,   # HEALED: a bright shimmer
    0xC4: 11,
    0xC5: 16,   # NEIFIRST_ATTACK
    0xC6: 21,   # WHIP: a crack
    0xC7: 49,   # WHISTLE_ATTACK
    0xC8: 26,   # POLEZI_ATTACK
    0xC9: 62,   # PULSER_ATTACK
    0xCA: 23,   # TERAKITE_ATTACK
    0xCB: 30,   # FIRE_ANT_ATTACK
    0xCC: 43,   # BEE_ATTACK: buzzing
    0xCD: 5,    # AMOEBA_ATTACK: a low blub
    0xCE: 7,    # BLASTER_ATTACK
    0xCF: 12,   # VAN_ATTACK
    0xD0: 66,   # SPINNER_ATTACK: whirring
    0xD1: 13,   # MOSQUITO_ATTACK
    0xD2: 8,    # LOCUST_ATTACK
    0xD3: 17,   # ARMY_EYE_ATTACK
    0xD4: 20,   # ENEMY_KILLED: a falling burst
    0xD5: 32,   # PAUSE
    0xD6: 25,   # UNPAUSE
}


def main():
    os.makedirs(OUT, exist_ok=True)
    keep = set()
    for sid, n in SFX.items():
        name = f'sfx_{sid:02X}.wav'
        shutil.copyfile(os.path.join(SRC, f'{n:03d}.wav'), os.path.join(OUT, name))
        keep.add(name)
    for f in os.listdir(OUT):
        if f.endswith('.wav') and f not in keep:
            os.remove(os.path.join(OUT, f))
    print(f'{len(SFX)} sounds')


if __name__ == '__main__':
    main()
