"""gen_music.py - the game's music, from Luke Jansen's "Phantasy Star II - Compilation Remix".

    python -I ps2cs/tools/gen_music.py <repo> <ffmpeg.exe> <the remix's audio file>

The remix (https://youtu.be/NOfNk12EP-0) plays every track of the game one after another; its
description gives where each starts. This cuts it into one Ogg Vorbis file per track, named by
the game's music number (Ids.MUSIC_*), with a short fade at each end so a loop does not click:

    unity/Assets/PhantasyStar2/Resources/Ps2Music/music_81.ogg ...

The files are in git (a private project, at the owner's request). To make them again: fetch the
audio (for example `python -m yt_dlp -f bestaudio <url>`), get an ffmpeg build, and run this.
"""
import os
import subprocess
import sys

repo, ffmpeg, source = (os.path.abspath(a) for a in sys.argv[1:4])
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Music')


def t(s):
    m, sec = s.split(':')
    return int(m) * 60 + int(sec)


# (start, end, music numbers) - from the video's description; "Improv" (22:34-22:53) is left out
# The game's $8F is MusicID_Dream (asm: Intro_EventStartGame, the hero's nightmare) and $89
# MusicID_Violation (the Esper Mansion's basement, Gaira). The remix has no "Dream": its "A Prologue"
# is taken for it, "Violation" for $89, as labelled. (On 2026-11-29 the two were swapped by a pitch
# match against a play-through; the owner heard the dream's music as wrong, so they follow the
# labels again, 2026-12-01.) The title's $81 matches "Phantasy" (0.98).
TRACKS = [
    ('0:00', '2:12', [0x81]),            # Phantasy
    ('2:12', '4:04', [0x82]),            # Restoration
    ('4:04', '6:04', [0x84]),            # Pleasure
    ('6:04', '7:23', [0x94, 0x96]),      # Movement (and its second version)
    ('7:23', '8:42', [0x8D]),            # My Home
    ('8:42', '9:45', [0x8B]),            # Step Up
    ('9:45', '11:02', [0x86]),           # Secret Ways
    ('11:02', '12:26', [0x8E]),          # Pressure
    ('12:26', '13:48', [0x87]),          # Advanced
    ('13:48', '15:17', [0x88]),          # Mystery
    ('15:17', '17:22', [0x92]),          # Rise or Fall
    ('17:22', '18:51', [0x85]),          # Excite Town
    ('18:51', '20:18', [0x83]),          # Silent Zone
    ('20:18', '21:17', [0x8A]),          # Under
    ('21:17', '22:34', [0x89]),          # Violation
    ('22:53', '23:35', [0x90]),          # Power
    ('23:35', '24:54', [0x95]),          # Over
    ('24:54', '26:13', [0x8F]),          # A Prologue: the game's Dream (see above)
    ('26:13', '27:32', [0x91]),          # Exclaim
    ('27:32', '29:43', [0x93]),          # Death Place
    ('29:43', None, [0x97]),             # Never Dream
]

os.makedirs(OUT, exist_ok=True)
for start, end, numbers in TRACKS:
    a = t(start)
    length = (t(end) - a) if end else None
    fade = 0.4
    for n in numbers:
        dst = os.path.join(OUT, 'music_%02X.ogg' % n)
        cmd = [ffmpeg, '-y', '-loglevel', 'error', '-ss', str(a)]
        if length:
            cmd += ['-t', str(length)]
        cmd += ['-i', source, '-vn', '-ac', '2', '-ar', '44100']
        filt = 'afade=t=in:d=%s' % fade
        if length:
            filt += ',afade=t=out:st=%s:d=%s' % (length - fade, fade)
        cmd += ['-af', filt, '-c:a', 'libvorbis', '-q:a', '4', dst]
        subprocess.run(cmd, check=True)
        print('music %02X <- %s%s -> %s (%d KB)' % (n, start, '-' + end if end else '-end', os.path.basename(dst), os.path.getsize(dst) // 1024))
