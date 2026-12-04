"""gen_music_md.py - the original's Mega Drive music, for the MUSIC option's ORIGINAL choice.

    python -I ps2cs/tools/gen_music_md.py <repo> <ffmpeg.exe> <folder with the unzipped VGM pack>

The pack is vgmrips.net's "Phantasy Star II (W version)" (Mega Drive, 22 songs, .vgz). ffmpeg
(built with libgme) plays each and writes one Ogg Vorbis file per track, named by the game's
music number (Ids.MUSIC_*):

    unity/Assets/PhantasyStar2/Resources/Ps2MusicMd/music_81.ogg ...

The pack's files are named "NN <title>.vgz"; a track is found by its title. A looping song is
rendered to the end of its first time through plus 3 s (libgme would play it forever), and its loop
points (exact, from the VGM header) go to Ps2MusicMd/loops.txt as "<music number> <loop start>
<loop end>" in samples at 44.1 kHz (0 0: plays once); the game jumps back by the loop's length.
"""
import glob
import gzip
import struct
import os
import re
import subprocess
import sys

repo, ffmpeg, pack = (os.path.abspath(a) for a in sys.argv[1:4])
OUT = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2MusicMd')

# title words (lower case, as in the pack) -> the game's music numbers
TITLES = [
    ('phantasy', [0x81]), ('restoration', [0x82]), ('silent zone', [0x83]), ('pleasure', [0x84]),
    ('excit', [0x85]), ('secret', [0x86]), ('advanced', [0x87]), ('mystery', [0x88]),
    ('violation', [0x89]), ('under', [0x8A]), ('step up', [0x8B]), ('bracky', [0x8C]),
    ('my home', [0x8D]), ('pressure', [0x8E]), ('prologue', [0x8F]), ('power', [0x90]),
    ('exclaim', [0x91]), ('rise or fall', [0x92]), ('death', [0x93]), ('place of', [0x93]),
    ('movement', [0x94, 0x96]), ('over', [0x95]), ('never dream', [0x97]),
]

os.makedirs(OUT, exist_ok=True)
loops = []
files = sorted(glob.glob(os.path.join(pack, '**', '*.vg[mz]'), recursive=True))
done = set()
for f in files:
    title = re.sub(r'^\d+\s*-?\s*', '', os.path.splitext(os.path.basename(f))[0]).lower()
    numbers = None
    # the longest matching title words win ("never dream" before "dream")
    for words, nums in sorted(TITLES, key=lambda t: -len(t[0])):
        if words in title:
            numbers = nums
            break
    if numbers is None:
        print('left out:', os.path.basename(f))
        continue
    for n in numbers:
        if n in done:
            continue
        done.add(n)
        dst = os.path.join(OUT, 'music_%02X.ogg' % n)
        # exact lengths from the VGM header (44100 samples a second): 0x18 total, 0x20 loop
        raw = gzip.open(f).read() if f.endswith('.vgz') else open(f, 'rb').read()
        total_s, loop_s = struct.unpack_from('<I', raw, 0x18)[0], struct.unpack_from('<I', raw, 0x20)[0]
        total, loop = total_s / 44100, loop_s / 44100
        subprocess.run([ffmpeg, '-y', '-loglevel', 'error', '-i', f, '-t', str(total + 3), '-ac', '2', '-ar', '44100',
                        '-c:a', 'libvorbis', '-q:a', '4', dst], check=True)
        loops.append('%02X %d %d' % (n, total_s - loop_s, total_s) if loop_s else '%02X 0 0' % n)
        print('music %02X <- %s (%d KB)' % (n, os.path.basename(f), os.path.getsize(dst) // 1024))
open(os.path.join(OUT, 'loops.txt'), 'w', newline=chr(10)).write(chr(10).join(loops) + chr(10))
print('missing:', ' '.join('%02X' % n for _, ns in TITLES for n in ns if n not in done) or 'none')
