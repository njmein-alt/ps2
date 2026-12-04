"""gen_music_gen2.py - generation:2's music, for the MUSIC option's GEN 2 choice.

    python -I ps2cs/tools/gen_music_gen2.py <repo> <ffmpeg.exe>

The renders in assets/gen2/music (NN.wav, SOUND.DAT's entry NN) carry no names. Each was matched
to the original's songs by its melody (chroma over time, subsequence DTW, against the Mega Drive
music and the remix, 2026-12-03); only the clear matches are used, the rest of the game's tracks
play from the remix. Each goes to

    unity/Assets/PhantasyStar2/Resources/Ps2MusicG2/music_XX.ogg   (XX = the game's music number)

The renders play once, their loop again and fade out; the game loops the whole file.
"""
import os
import subprocess
import sys

repo, ffmpeg = (os.path.abspath(a) for a in sys.argv[1:3])
SRC = os.path.join(repo, 'assets', 'gen2', 'music')
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2MusicG2')

# gen2 entry -> the game's music number (match score against the Mega Drive track; lower is closer)
MATCH = {
    '00': 0x81,  # Phantasy      0.21 (remix 0.21)
    '08': 0x82,  # Restoration   0.09
    '18': 0x83,  # Silent Zone   0.16 (remix 0.16)
    '06': 0x8B,  # Step Up       0.11
    '16': 0x88,  # Mystery       0.21 (remix 0.17)
    '15': 0x90,  # Power         0.11 (remix 0.10)
    '11': 0x95,  # Over          0.23 (remix 0.20)
}

os.makedirs(OUT, exist_ok=True)
for entry, n in sorted(MATCH.items(), key=lambda e: e[1]):
    dst = os.path.join(OUT, 'music_%02X.ogg' % n)
    subprocess.run([ffmpeg, '-y', '-loglevel', 'error', '-i', os.path.join(SRC, entry + '.wav'),
                    '-ac', '2', '-ar', '44100', '-c:a', 'libvorbis', '-q:a', '4', dst], check=True)
    print('music %02X <- gen2 %s (%d KB)' % (n, entry, os.path.getsize(dst) // 1024))
