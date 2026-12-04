"""gen_sfx_md.py - the original's Mega Drive sound effects ($A0-$D6), played by a port of its sound driver.

    python -I ps2cs/tools/gen_sfx_md.py <repo> <ffmpeg.exe> <disasm folder> <work folder> [ids...]

<disasm folder> holds ps2.sound_driver.asm (the UE sound driver disassembly: tables, track data, the
68k driver code and the music). The script assembles its dc.b/dc.w/dc.l data into a byte image of
$B8000.. (labels named loc_Bxxxxx fix the address; z80ptr(label) = little-endian offset from $B8000)
and runs a Python port of the driver's 60 Hz update (SoundDriverInput: DoSoundQueue, PlaySoundID,
DoTempo, DoFading, UpdateTracks; every coordination flag E0-FF, SetFMIns with the UE register
list, RefreshVolume, note on/off, DoNoteStop, modulation envelopes, pitch slides, raw frequency
mode, pan animation, FM3 "special mode" registers, chord mode, the GoSub stack) on a model of the
driver's RAM ($FFD000..), recording every YM2612 register write per frame. Bugs in the original
(ModEnv sign extension, cfEA/cfEB "and" instead of "or", cfFF writing FM1's $B4) are kept.

Each sound effect becomes one VGM 1.50 file (YM2612 at 7670453 Hz, one 735-sample wait per frame) in
<work folder>, played until every track has ended plus 0.3 s (at most 6 s). ffmpeg (built with
libgme) renders it to a wav in <work folder> (always with -t: libgme loops forever otherwise), and
then to Ogg Vorbis q4:

    unity/Assets/PhantasyStar2/Resources/Ps2SfxMd/sfx_A0.ogg ... sfx_D6.ogg

The wavs are deleted afterwards. DAC drums (music only; no sound effect uses the DAC) are recorded
as drum notes but not rendered. With ids (hex, e.g. A0 B3) only those are made. --music 8B writes
<work folder>/music_8B.vgm (30 s) instead, for checking the port against a VGM rip.
"""
import os
import re
import struct
import subprocess
import sys

BASE = 0xB8000
RAM_BASE = 0xFF0000

# ---------------------------------------------------------------------------------------------
# the assembler: byte image of the driver bank + label addresses


def parse_asm(path):
    """Returns (image bytearray of $B8000.., labels {name: addr}, table {name: data bytes after it})."""
    lines = open(path, encoding='latin-1').read().split('\n')
    syms = {'Music_tracks': 0xFFD030, 'SFX_tracks': 0xFFD150}
    labels = {}
    mismatches = []

    def value(tok, size, pc_labels):
        tok = tok.strip()
        m = re.match(r'z80ptr\((\w+)\)$', tok)
        if m:
            a = pc_labels.get(m.group(1))
            if a is None:
                return None
            off = (a - BASE) & 0xFFFF
            return ((off & 0xFF) << 8) | (off >> 8)   # stored little endian in a big-endian dc.w
        total = 0
        for part in re.split(r'\+', tok):
            part = part.strip()
            if part.startswith('$'):
                total += int(part[1:], 16)
            elif re.match(r'^-?\d+$', part):
                total += int(part)
            elif part in syms:
                total += syms[part]
            elif part in pc_labels and pc_labels[part] is not None:
                total += pc_labels[part]
            else:
                return None
        return total & ((1 << (8 * size)) - 1)

    def run(emit):
        pc = BASE
        image = bytearray(0x8000)
        table = {}
        cur = None
        for n, raw in enumerate(lines, 1):
            line = raw.split(';')[0].rstrip()
            if not line.strip():
                continue
            m = re.match(r'^([A-Za-z_][A-Za-z0-9_]*):(.*)$', line)
            if m:
                name, line = m.group(1), m.group(2)
                lm = re.match(r'^loc_([0-9A-F]{5,6})$', name)
                if lm:
                    a = int(lm.group(1), 16)
                    if pc is not None and pc != a and not emit:
                        mismatches.append((n, name, pc, a))
                    pc = a
                if not emit:
                    labels[name] = pc
                cur = name
                table.setdefault(cur, bytearray())
                if not line.strip():
                    continue
            s = line.strip()
            dm = re.match(r'^dc\.([bwl])\s+(.*)$', s)
            if dm:
                size = {'b': 1, 'w': 2, 'l': 4}[dm.group(1)]
                for tok in dm.group(2).split(','):
                    v = value(tok, size, labels) if emit else 0
                    data = (v or 0).to_bytes(size, 'big')
                    if cur is not None:
                        table[cur] += data
                    if pc is not None:
                        if emit:
                            if v is None:
                                raise ValueError('line %d: cannot evaluate %r' % (n, tok))
                            image[pc - BASE:pc - BASE + size] = data
                        pc += size
                continue
            if s == 'even':
                if pc is not None and pc & 1:
                    pc += 1
                continue
            if re.match(r'^(cpu|listing|include)\b', s):
                continue
            # a 68k instruction: its size is not worked out, so the address is unknown until the
            # next loc_ label; data under a label inside the code is still kept in table
            pc = None
            cur = None
        return image, table

    run(False)
    image, table = run(True)
    return image, labels, table, mismatches


# ---------------------------------------------------------------------------------------------
# the driver

MUSIC = 0xFFD030          # 6 music tracks, $30 bytes each (track 0 = DAC drums)
SFX = 0xFFD150            # 3 SFX tracks (FM3, FM4, FM5) ...
SPC_SFX = 0xFFD1E0        # ... and the special SFX track (FM6); UpdateTracks runs all 4
COORD_E0 = 0xFFD000
TEMPO_TIMEOUT = 0xFFD001
INIT_TEMPO = 0xFFD002
PLAY_ID = 0xFFD003
QUEUE = 0xFFD004
SFX_PRIO = 0xFFD008
TRACK_TIMER = 0xFFD009
FM3_NOTES = 0xFFD00A
PAUSED = 0xFFD012
COMM = 0xFFD014
FADE_REMAIN = 0xFFD016
FADE_TIMEOUT = 0xFFD017
MUSIC_OR_SFX = 0xFFD01B
PAL_TEMPO = 0xFFD01D
PSG_INPUT = 0xFFD020      # cfF3 only (PSG stripped)


class Driver:
    def __init__(self, image, labels, table):
        self.image = image
        self.L = labels
        self.T = table
        self.ram = bytearray(0x10000)
        self.writes = []      # (port, reg, value) this frame
        self.drums = []       # DAC drum notes this frame
        self.a3 = MUSIC
        self.d5 = 0
        self.regs = list(table['loc_BA818'][:26])
        ff = table['FMFreqs']
        self.fmfreqs = [struct.unpack_from('>H', ff, i)[0] for i in range(0, len(ff) - 1, 2)]
        f3 = table['FM3_Freqs']
        self.fm3freqs = [struct.unpack_from('>H', f3, i)[0] for i in range(0, 8, 2)]
        self.pananim = list(table['PanAnimData'][:4])
        self.spcfm3regs = list(table['SpcFM3Regs'][:4])
        # loc_BA49C: dc.l Music_tracks+$90, +$90, +$C0, +$F0, SFX_tracks
        self.sfxslot = [MUSIC + 0x90, MUSIC + 0x90, MUSIC + 0xC0, MUSIC + 0xF0, SFX]

    # memory -------------------------------------------------------------------------------
    def rb(self, a):
        a &= 0xFFFFFF
        if a >= RAM_BASE:
            return self.ram[a & 0xFFFF]
        return self.image[a - BASE]

    def wb(self, a, v):
        a &= 0xFFFFFF
        assert a >= RAM_BASE, hex(a)
        self.ram[a & 0xFFFF] = v & 0xFF

    def rw(self, a):
        return (self.rb(a) << 8) | self.rb(a + 1)

    def ww(self, a, v):
        self.wb(a, v >> 8)
        self.wb(a + 1, v)

    def rl(self, a):
        return (self.rw(a) << 16) | self.rw(a + 2)

    def wl(self, a, v):
        self.ww(a, (v >> 16) & 0xFFFF)
        self.ww(a + 2, v & 0xFFFF)

    def read_ptr(self, table_addr, idx):
        """SndDrv_ReadPtr: little-endian 16-bit offset from the table, + $B8000."""
        a = table_addr + ((idx << 1) & 0xFFFF)
        return BASE + (self.rb(a) | (self.rb(a + 1) << 8))

    # YM2612 writes -------------------------------------------------------------------------
    def ym(self, port, reg, val):
        self.writes.append((port, reg & 0xFF, val & 0xFF))

    def write_fm_i_or_ii(self, a3, reg, val):          # WriteFMIorII
        if self.rb(a3) & 4:
            return
        ch = self.rb(a3 + 1)
        if ch & 4:
            self.ym(1, reg + (ch & ~4 & 0xFF), val)    # WriteFMIIPart
        else:
            self.ym(0, reg + ch, val)

    def write_fm1_main(self, a3, reg, val):            # WriteFM1Main
        if self.rb(a3) & 4:
            return
        self.ym(0, reg, val)

    def write_ins_reg(self, a3, reg, val):             # loc_BA98C (no override check)
        ch = self.rb(a3 + 1)
        if ch & 4:
            self.ym(1, reg + (ch & ~4 & 0xFF), val)
        else:
            self.ym(0, reg + ch, val)

    # frame ---------------------------------------------------------------------------------
    def frame(self):                                   # SoundDriverInput (NTSC)
        self.writes = []
        self.drums = []
        if self.rb(PAUSED):
            return
        self.a3 = MUSIC
        self.do_sound_queue()
        self.play_sound_id()
        self.do_tempo()
        self.do_fading()
        self.update_tracks()

    def update_tracks(self):
        self.wb(MUSIC_OR_SFX, 0)
        for i in range(6):
            a3 = MUSIC + 0x30 * i
            if self.rb(a3) & 0x80:
                self.update_track(a3)
        self.wb(MUSIC_OR_SFX, 0x80)
        for i in range(4):
            a3 = SFX + 0x30 * i
            if self.rb(a3) & 0x80:
                self.update_track(a3)

    def update_track(self, a3):
        self.a3 = a3
        if self.rb(a3 + 1) & 0x80:
            self.update_drum_track(a3)
        else:
            self.update_fm_track(a3)

    def get_trk_pointer(self, a3):
        self.d5 = 0
        return BASE + ((self.rb(a3 + 4) << 8) | self.rb(a3 + 3))

    def dec_timeout(self, a3):
        t = (self.rw(a3 + 0xA) - 1) & 0xFFFF
        self.ww(a3 + 0xA, t)
        return t

    def update_drum_track(self, a3):
        if self.dec_timeout(a3):
            return
        a4 = self.get_trk_pointer(a3)
        d5 = self.rb(a4); a4 += 1
        while d5 >= 0xE0:
            a4, d5 = self.cf_handler(a3, a4, d5)
        skip_tick = False
        if d5 & 0x80:
            self.wb(a3 + 0xC, d5)
            d5 = self.rb(a4); a4 += 1
            if d5 & 0x80:
                a4 -= 1
                skip_tick = True
        if not skip_tick:
            self.tick_multiplier(a3, d5)
        self.finish_trk_update(a3, a4)
        note = self.rb(a3 + 0xC)
        pan = 0x80 if note == 0x80 else 0x40 if note == 0x82 else 0xC0
        self.ym(1, 0xB6, pan)                          # WriteFMII
        self.drums.append(note)                        # -> Z80 at $A01FFF

    def update_fm_track(self, a3):
        f = self.rb(a3)
        if f & 8:
            return self.update_fm_rawfrq(a3)
        if f & 0x20:
            return self.update_fm_slide(a3)
        if self.dec_timeout(a3):
            self.exec_pan_anim(a3)
            self.do_note_stop(a3)
            self.exec_mod_env(a3)
            return
        self.proc_fm_track(a3)
        self.send_fm_freq_a(a3)
        self.do_note_on_a(a3)
        self.start_pan_anim(a3)

    def cf_loop(self, a3):
        a4 = self.get_trk_pointer(a3)
        d5 = self.rb(a4); a4 += 1
        while d5 >= 0xE0:
            a4, d5 = self.cf_handler(a3, a4, d5)
        return a4, d5

    def proc_fm_track(self, a3):
        self.wb(a3, self.rb(a3) & ~2)
        a4, d5 = self.cf_loop(a3)
        if self.rb(a3) & 0x20:
            return self.slide_note(a3, a4, d5)        # loc_B9AB4
        return self.normal_note(a3, a4, d5)           # loc_B9A40

    def normal_note(self, a3, a4, d5):                 # loc_B9A40
        self.do_note_off_a(a3)
        if d5 & 0x80:
            a4 = self.get_frequency_a(a3, a4, d5)
            d5 = self.rb(a4); a4 += 1
            if d5 & 0x80:
                a4 -= 1
                self.finish_trk_update(a3, a4)
                return
        self.tick_multiplier(a3, d5)
        self.finish_trk_update(a3, a4)

    def slide_note(self, a3, a4, d5):                  # loc_B9AB4
        a4 = self.get_frequency_a(a3, a4, d5)
        a4 += 1                                        # dummy byte
        self.wb(a3 + 0x10, self.rb(a4)); a4 += 1
        d5 = self.rb(a4); a4 += 1
        if d5 & 0x80:
            self.finish_trk_update(a3, a4)
            return
        self.tick_multiplier(a3, d5)
        self.finish_trk_update(a3, a4)

    def update_fm_slide(self, a3):
        if self.dec_timeout(a3):
            self.exec_pan_anim(a3)
            self.do_note_stop(a3)
            self.do_pitch_slide(a3)
            self.send_fm_freq_a(a3)
            return
        # ProcFMTrack_Sld
        self.do_note_off_a(a3)
        a4, d5 = self.cf_loop(a3)
        if self.rb(a3) & 0x20:
            self.slide_note(a3, a4, d5)
        else:
            self.normal_note(a3, a4, d5)
        self.send_fm_freq_a(a3)
        self.do_note_on_a(a3)
        self.start_pan_anim(a3)

    def do_pitch_slide(self, a3):
        d1 = self.rw(a3 + 0xC)
        d0 = self.rb(a3 + 0x10)
        if not d0 & 0x80:
            d1 = (d1 + d0) & 0xFFFF
            if (d1 & 0x3FF) >= 0x4D1:
                d1 = (d1 + 0x59B) & 0xFFFF
        else:
            d0 = (-d0) & 0xFF
            d1 = (d1 - d0) & 0xFFFF
            if (d1 & 0x3FF) < 0x26C:
                d1 = (d1 - 0x59B) & 0xFFFF
        self.ww(a3 + 0xC, d1)

    def update_fm_rawfrq(self, a3):
        if self.rb(a3) & 0x20:
            return self.update_fm_rawsld(a3)
        if self.dec_timeout(a3):
            self.exec_pan_anim(a3)
            self.do_note_stop(a3)
            self.exec_mod_env(a3)
            return
        self.proc_fm_track_raw(a3)
        self.send_fm_freq_a(a3)
        self.do_note_on_a(a3)
        self.start_pan_anim(a3)

    def proc_fm_track_raw(self, a3):                   # ProcFMTrack_Raw / ProcFMTrack_RS
        self.do_note_off_a(a3)
        a4, d5 = self.cf_loop(a3)
        a4 = self.read_raw_freq(a3, a4, d5)
        if self.rb(a3) & 0x20:
            self.wb(a3 + 0x10, self.rb(a4)); a4 += 1
        d5 = self.rb(a4); a4 += 1
        self.tick_multiplier(a3, d5)
        self.finish_trk_update(a3, a4)

    def update_fm_rawsld(self, a3):
        if self.dec_timeout(a3):
            self.exec_pan_anim(a3)
            self.do_note_stop(a3)
            self.do_pitch_slide(a3)
            self.send_fm_freq_a(a3)
            return
        self.proc_fm_track_raw(a3)
        self.send_fm_freq_a(a3)
        self.do_note_on_a(a3)
        self.start_pan_anim(a3)

    def tick_multiplier(self, a3, d5):
        self.ww(a3 + 0xE, ((d5 & 0xFF) * self.rb(a3 + 2)) & 0xFFFF)

    def finish_trk_update(self, a3, a4):
        self.ww(a3 + 0xA, self.rw(a3 + 0xE))
        rel = (a4 - BASE) & 0xFFFF
        self.wb(a3 + 3, rel)
        self.wb(a3 + 4, rel >> 8)
        if self.rb(a3) & 2:
            return
        n = self.rb(a3 + 0x21)
        for i in range(max(n, 1)):
            t = a3 + 0x30 * i
            self.wb(t + 0x16, 0)
            self.wb(t + 0x13, 0)

    # pan animation ---------------------------------------------------------------------------
    def start_pan_anim(self, a3):
        if self.rb(a3) & 2:
            return
        typ = self.rb(a3 + 0x18)
        if typ in (1, 5, 6, 4):                        # loc_B9CDC / loc_B9CCC
            self.wb(a3 + 0x1A, self.rb(a3 + 0x19))
            self.wb(a3 + 0x17, self.rb(a3 + 0x17) & 0x7F)
            self.write_pan(a3)
        elif typ == 3:                                 # loc_B9CBC
            self.wb(a3 + 0x1A, self.rb(a3 + 0x19))
            self.wb(a3 + 0x17, self.rb(a3 + 0x17) & 0xBF)
            self.write_pan(a3)
        elif typ == 2:                                 # loc_B9C6A
            if self.rb(a3 + 0x1A):
                self.wb(a3 + 0x1A, self.rb(a3 + 0x1A) - 1)
                return
            self.wb(a3 + 0x1A, self.rb(a3 + 0x19) - 1)
            d0 = self.rb(a3 + 0x1B)
            d1 = self.pananim[d0 & 3]
            self.wb(a3 + 0x17, (self.rb(a3 + 0x17) & 0x1F) | d1)
            self.wb(a3 + 0x1B, 0 if d0 == 3 else d0 + 1)
            self.write_pan(a3)
        elif typ != 0:
            raise NotImplementedError('pan animation type %d' % typ)

    def exec_pan_anim(self, a3):
        typ = self.rb(a3 + 0x18)
        if typ in (1, 5, 6):                           # loc_B9D36
            if not ((self.rb(a3 + 0x17) - 0xC0) & 0x80):
                return
            t = (self.rb(a3 + 0x1A) - 1) & 0xFF
            self.wb(a3 + 0x1A, t)
            if t:
                return
            self.wb(a3 + 0x1A, self.rb(a3 + 0x19))
            self.wb(a3 + 0x17, self.rb(a3 + 0x17) + 0x40)
            self.write_pan(a3)
        elif typ in (3, 4):                            # loc_B9D1A
            if not ((self.rb(a3 + 0x17) - 0xC0) & 0x80):
                return
            t = (self.rb(a3 + 0x1A) - 1) & 0xFF
            self.wb(a3 + 0x1A, t)
            if t:
                return
            self.wb(a3 + 0x17, self.rb(a3 + 0x17) | 0xC0)
            self.write_pan(a3)
        elif typ in (0, 2):
            return
        else:
            raise NotImplementedError('pan animation type %d' % typ)

    def write_pan(self, a3):                           # loc_B9D56
        d1 = self.rb(a3 + 0x17)
        n = self.rb(a3 + 0x21)
        for i in range(max(n, 1)):
            self.write_fm_i_or_ii(a3 + 0x30 * i, 0xB4, d1)

    # notes -------------------------------------------------------------------------------------
    def do_note_stop(self, a3):
        if self.rw(a3 + 0xA) != 3:
            return
        a4 = self.get_trk_pointer(a3)
        if self.rb(a4) == 0xE6:
            return
        self.do_note_off_a(a3)

    def exec_mod_env(self, a3):
        if not self.rb(a3 + 6):
            return
        if self.rb(a3 + 0x16):
            return
        self.send_fm_freq_a(a3)

    def send_fm_freq_a(self, a3):
        n = self.rb(a3 + 0x21)
        for i in range(max(n, 1)):
            self.do_mod_env(a3 + 0x30 * i)

    def do_mod_env(self, a3):
        d4 = self.rw(a3 + 0xC)
        env = self.rb(a3 + 6)
        if not env:
            return self.send_fm_freq(a3, d4)
        d3 = self.rb(a3 + 0x13)
        a0 = self.read_ptr(self.L['ModEnvelopePtrs'], (env - 1) & 0xFF)
        d0 = self.rb(a3 + 0x11)
        d1w = 0           # high byte of d1.w: the pointer offset's high byte (always 0 here)
        for _ in range(10000):
            d1 = self.rb(a0 + d0)
            d0 = (d0 + 1) & 0xFFFF
            self.wb(a3 + 0x11, d0)
            if d1 in (0x83, 0x81):
                self.wb(a3 + 0x16, 0x80)
                return
            if d1 == 0x85:
                d0 = (d0 & 0xFF00) | self.rb(a0 + d0)
                continue
            if d1 == 0x84:
                d1 = self.rb(a0 + d0)
                d3 = (self.rb(a3 + 0x13) + d1) & 0xFF
                self.wb(a3 + 0x13, d3)
                d0 = (d0 + 1) & 0xFFFF
                continue
            if d1 == 0x80:
                d0 &= 0xFF00
                continue
            if d1 < 0x80:
                val = (d1w << 8) | d1
            else:
                val = 0xFFFF       # ori.w #$FFFF, d1 (the original's sign-extension bug)
            d4 = (d4 + val * d3) & 0xFFFF
            return self.send_fm_freq(a3, d4)
        raise RuntimeError('modulation envelope loops forever')

    def send_fm_freq(self, a3, d4):
        if self.rb(a3) & 1:
            if self.rb(a3 + 1) != 2:
                return
            for i in range(4):
                d3 = (d4 + self.rw(FM3_NOTES + 2 * i)) & 0xFFFF
                reg = self.spcfm3regs[i]
                self.write_fm1_main(a3, reg, d3 >> 8)
                self.write_fm1_main(a3, reg - 4, d3)
            return
        self.write_fm_i_or_ii(a3, 0xA4, d4 >> 8)
        self.write_fm_i_or_ii(a3, 0xA0, d4)

    def get_frequency_a(self, a3, a4, d5):
        d5 = (d5 - 0x80) & 0xFF
        if d5 == 0:
            self.wb(a3, self.rb(a3) | 2)
            self.do_note_off_a(a3)
            return a4
        n = self.rb(a3 + 0x21)
        if n == 0:
            self.get_fm_freq(a3, d5)
            return a4
        self.get_fm_freq(a3, d5)
        t = a3
        for _ in range(((n - 2) & 0xFF) + 1):
            t += 0x30
            d5 = self.rb(a4); a4 += 1
            self.get_fm_freq(t, d5)
        return a4

    def get_fm_freq(self, a3, d5):
        idx = (d5 + self.rb(a3 + 5)) & 0x3F
        self.ww(a3 + 0xC, self.fmfreqs[idx])

    def read_raw_freq(self, a3, a4, d5):
        d5 = ((d5 & 0xFF) << 8) | self.rb(a4); a4 += 1
        tr = self.rb(a3 + 5)
        if tr & 0x80:
            tr |= 0xFF00
        self.ww(a3 + 0xC, (d5 + tr) & 0xFFFF)
        return a4

    def do_note_on_a(self, a3):
        if self.rb(a3) & 2:
            return
        n = self.rb(a3 + 0x21)
        for i in range(max(n, 1)):
            t = a3 + 0x30 * i
            self.write_fm1_main(t, 0x28, self.rb(t + 1) | 0xF0)

    def do_note_off_a(self, a3):
        if self.rb(a3) & 2:
            return
        n = self.rb(a3 + 0x21)
        for i in range(max(n, 1)):
            t = a3 + 0x30 * i
            self.write_fm1_main(t, 0x28, self.rb(t + 1))

    # instruments / volume ---------------------------------------------------------------------
    def set_fm_ins(self, a3, a0):
        for i in range(26):
            reg = self.regs[i]
            val = self.rb(a0 + i)
            if reg == 0xB0:
                self.wb(a3 + 0x20, val)
            elif reg == 0x40:
                self.wb(a3 + 0x1C, val)
            elif reg == 0x48:
                self.wb(a3 + 0x27, val)
            elif reg == 0x44:
                self.wb(a3 + 0x1E, val)
            elif reg == 0x4C:
                self.wb(a3 + 0x1F, val)
            elif reg == 0xB4:
                self.wb(a3 + 0x17, val)
            if not self.rb(a3) & 4:
                self.write_ins_reg(a3, reg, val)
        d3 = self.rb(a3 + 8)
        if d3:
            self.refresh_volume(a3, d3)

    def refresh_volume(self, a3, d3):
        algo = self.rb(a3 + 0x20) & 7
        self.d5 = algo << 2
        if algo == 7:
            self.write_fm_i_or_ii(a3, 0x40, d3 + self.rb(a3 + 0x1C))
        if algo >= 5:
            self.write_fm_i_or_ii(a3, 0x44, d3 + self.rb(a3 + 0x1E))
        if algo >= 4:
            self.write_fm_i_or_ii(a3, 0x48, d3 + self.rb(a3 + 0x27))
        self.write_fm_i_or_ii(a3, 0x4C, d3 + self.rb(a3 + 0x1F))

    # coordination flags -------------------------------------------------------------------------
    def cf_handler(self, a3, a4, d5):
        """Returns (a4, d5). After a track end (F2/E1/E8) the original pops its own return address,
        so the caller's loop goes on with d5 as the flag code left it (positive: a 'delay')."""
        self.d5 = ((d5 - 0xE0) & 0xFF) << 2
        f = d5
        rb = self.rb
        ended = False
        if f == 0xE0:
            a4 = self.cf_e0(a3, a4)
        elif f in (0xE1, 0xF2):
            if f == 0xE1:
                self.wb(TRACK_TIMER, 0x80)
            self.cf_f2(a3)
            ended = True
        elif f == 0xE2:
            self.wb(QUEUE, rb(a4)); a4 += 1
        elif f == 0xE3:
            self.wb(a3 + 0x18, rb(a4)); self.wb(a3 + 0x19, rb(a4 + 1)); a4 += 2
        elif f == 0xE4:
            self.wb(INIT_TEMPO, rb(a4)); self.wb(TEMPO_TIMEOUT, rb(a4)); a4 += 1
        elif f == 0xE5:
            n = rb(a4); a4 += 1
            self.wb(a3 + 0x21, n)
            if n:
                cnt = (n - 2) & 0xFFFF
                a6 = a3
                while True:
                    a6 += 0x30
                    for o in (5, 6, 8):
                        self.wb(a6 + o, rb(a3 + o))
                    if cnt == 0:
                        break
                    cnt -= 1
                    if cnt > 16:
                        raise RuntimeError('cfE5 with count %d' % n)
        elif f == 0xE6:
            if rb(a4) < 0x80:
                self.wb(a3, rb(a3) | 2)
        elif f == 0xE7:
            if rb(a4) < 0x80:
                self.do_note_off_a(a3)
                self.wb(a3, rb(a3) | 2)
        elif f == 0xE8:
            ended = self.cf_e8(a3, a4)
            a4 += 1
        elif f == 0xE9:
            self.wb(COMM, rb(a4)); a4 += 1
        elif f == 0xEA:
            d1 = (rb(a3 + 0x17) & 0xF0) & rb(a4); a4 += 1
            self.wb(a3 + 0x17, d1)
            self.write_fm_i_or_ii(a3, 0xB4, d1)
        elif f == 0xEB:
            d1 = (rb(a3 + 0x17) & 0xC3) & rb(a4); a4 += 1
            self.wb(a3 + 0x17, d1)
            self.write_fm_i_or_ii(a3, 0xB4, d1)
        elif f == 0xEC:
            v = (rb(a3 + 8) + rb(a4)) & 0xFF; a4 += 1
            self.wb(a3 + 8, v)
            self.refresh_volume(a3, v)
        elif f == 0xED:
            pass
        elif f == 0xEE:
            if rb(a4):
                self.wb(a3, rb(a3) | 2)
            else:
                self.wb(a3, rb(a3) & ~2)
            a4 += 1
        elif f == 0xEF:
            ins = rb(a4); a4 += 1
            self.wb(a3 + 7, ins)
            a0 = self.read_ptr(self.L['FMInsPtrs'], ins)
            n = rb(a3 + 0x21)
            if n == 0:
                self.set_fm_ins(a3, a0)
            else:
                for i in range(n):
                    t = a3 + 0x30 * i
                    self.wb(t + 7, rb(a3 + 7))
                    self.wb(t + 8, rb(a3 + 8))
                    self.set_fm_ins(t, a0)
        elif f == 0xF0:
            v = rb(a4); a4 += 1
            self.wb(a3 + 8, v)
            self.refresh_volume(a3, v)
        elif f == 0xF1:
            pass
        elif f == 0xF3:
            self.wb(PSG_INPUT, rb(a4) & 0xE0); a4 += 1
        elif f == 0xF4:
            self.wb(a3 + 6, rb(a4)); a4 += 1
        elif f == 0xF5:
            self.wb(a3 + 7, rb(a4)); a4 += 1
        elif f == 0xF6:
            a4 = self.cf_goto(a4)
        elif f == 0xF7:
            d0 = rb(a4); d1 = rb(a4 + 1); a4 += 2
            c = a3 + 0x22 + d0
            if not rb(c):
                self.wb(c, d1)
            self.wb(c, rb(c) - 1)
            if rb(c):
                a4 = self.cf_goto(a4)
            else:
                a4 += 2
        elif f == 0xF8:
            d0 = (rb(a3 + 9) - 4) & 0xFF
            self.wl(a3 + d0, a4)
            self.wb(a3 + 9, d0)
            a4 = self.cf_goto(a4)
        elif f == 0xF9:
            d0 = rb(a3 + 9)
            a4 = (self.rl(a3 + d0) + 2) & 0xFFFFFF
            self.wb(a3 + 9, d0 + 4)
        elif f == 0xFA:
            self.wb(a3 + 2, rb(a4)); a4 += 1
        elif f == 0xFB:
            self.wb(a3 + 5, rb(a3 + 5) + rb(a4)); a4 += 1
        elif f == 0xFC:
            if rb(a4):
                self.wb(a3, rb(a3) | 0x20)
            else:
                self.wb(a3, rb(a3) & ~0x20)
            a4 += 1
        elif f == 0xFD:
            if rb(a4):
                self.wb(a3, rb(a3) | 8)
            else:
                self.wb(a3, rb(a3) & ~8)
            a4 += 1
        elif f == 0xFE:
            self.wb(a3, rb(a3) | 1)
            for i in range(4):
                if rb(a4) > 3:
                    raise NotImplementedError('cfFE note %02X' % rb(a4))
                self.ww(FM3_NOTES + 2 * i, self.fm3freqs[rb(a4)])
                a4 += 1
        elif f == 0xFF:
            d1 = (rb(a3 + 0x17) & 0x3F) | rb(a4); a4 += 1
            self.wb(a3 + 0x17, d1)
            self.write_fm1_main(a3, 0xB4, d1)          # the original writes FM1's $B4 (bug)
        if ended:
            return a4, self.d5 & 0xFF
        d5 = rb(a4); a4 += 1
        return a4, d5

    def cf_goto(self, a4):
        off = self.rb(a4) | (self.rb(a4 + 1) << 8)
        if off & 0x8000:
            off -= 0x10000
        return a4 + 1 + off

    def cf_f2(self, a3):
        self.wb(TRACK_TIMER, 0x80)
        self.wb(a3, 0)
        self.wb(SFX_PRIO, 0)
        self.do_note_off_a(a3)
        self.wb(a3, self.rb(a3) | 2)
        if self.rb(MUSIC_OR_SFX):
            self.restore_bgm_chn(a3)

    def cf_e0(self, a3, a4):
        d0 = self.rb(a4); a4 += 1
        if d0:
            self.wb(SPC_SFX, self.rb(SPC_SFX) & ~4)
            for i in range(6 * 0x30):
                self.wb(MUSIC + i, 0)
            self.silence_fm(a3)
            d0 = (self.rb(COORD_E0) - 0x81) & 0xFF
            if self.rb(COORD_E0) >= 0x81:
                self.play_music_jmpin(d0)
                self.wb(PLAY_ID, 0x80)
        else:
            self.silence_fm(a3)
            for i in range(6):
                self.ww(MUSIC + 0x30 * i, 0)
            self.wb(SPC_SFX, self.rb(SPC_SFX) | 4)
        return a4

    def cf_e8(self, a3, a4):
        """cfE8_MusPause. Pause: silence tracks 1-5 of the music and the SFX tracks (volume $FF-vol),
        then end this track. An inactive track on the way jumps into the unpause loop (loc_BA0FA),
        which restores volumes instead and returns normally."""
        v = self.rb(a4)
        self.wb(PAUSED, v)
        t = MUSIC + 0x30
        if v:
            d6 = 8
            while True:
                if not self.rb(t) & 0x80:
                    return self.unpause_loop(t, d6, skip_first=True)
                if not self.rb(t) & 4:
                    self.refresh_volume(t, (0xFF - self.rb(t + 8)) & 0xFF)
                t += 0x30
                d6 -= 1
                if d6 < 0:
                    break
            if self.rb(SPC_SFX) & 0x80:
                self.wb(SPC_SFX, self.rb(SPC_SFX) | 4)
                self.refresh_volume(SPC_SFX, (0xFF - self.rb(SPC_SFX + 8)) & 0xFF)
            self.cf_f2(a3)
            return True
        return self.unpause_loop(t, 4, skip_first=False)

    def unpause_loop(self, t, d6, skip_first):
        while True:
            if not skip_first and self.rb(t) & 0x80 and not self.rb(t) & 4:
                self.refresh_volume(t, self.rb(t + 8))
            skip_first = False
            t += 0x30                                  # loc_BA0FA
            d6 -= 1
            if d6 < 0:
                break
        self.wb(SPC_SFX, self.rb(SPC_SFX) & ~4)
        return False

    # sound selection ------------------------------------------------------------------------
    def do_sound_queue(self):
        d1 = 0
        for i in range(3):
            d2 = self.rb(QUEUE + i)
            if d2 >= 0xD8:
                self.wb(QUEUE + i, 0)
                self.wb(PLAY_ID, d2)
                if d1 & 1:
                    self.wb(COORD_E0, d2)
                return
            self.wb(QUEUE + i, 0)
            if d2 < 0x81:
                continue
            d1 = self.rb(self.L['SoundPriorities'] + d2 - 0x81)
            if d1 & 0x80:
                self.wb(PLAY_ID, d2)
                if d1 & 1:
                    self.wb(COORD_E0, d2)
                return
            if d1 < self.rb(SFX_PRIO):
                continue
            self.wb(SFX_PRIO, d1)
            self.wb(PLAY_ID, d2)

    def play_sound_id(self):
        d0 = self.rb(PLAY_ID)
        if not d0 & 0x80:
            self.silence_all()
        elif d0 < 0xA0:
            if d0 >= 0x81:
                self.play_music(d0 - 0x81)
        elif d0 < 0xD8:
            self.play_sfx(d0)
        elif d0 < 0xE0:
            self.play_spc_sfx(d0)
        elif d0 == 0xE0:
            self.fade_out_music()
        elif d0 == 0xE1:
            self.stop_sfx()
        elif d0 < 0xE4:
            raise NotImplementedError('sound command %02X' % d0)
        else:
            self.silence_all()
        self.wb(PLAY_ID, 0x80)

    def play_sfx(self, d0):
        self.wb(TRACK_TIMER, 0)
        self.stop_sfx_tracks()
        a0 = self.read_ptr(self.L['SFXPtrs'], d0 - 0xA0)
        n = self.rb(a0); a0 += 1
        for _ in range(n):
            ch = self.rb(a0 + 1)
            idx = (ch - 2) & 0x3F
            if idx >= len(self.sfxslot):
                raise NotImplementedError('SFX track on channel %02X' % ch)
            music = self.sfxslot[idx]
            self.wb(music, self.rb(music) | 4)
            a2 = music + 0x90
            for i in range(0x30):
                self.wb(a2 + i, 0)
            self.a3 = a0
            for r in (0x80, 0x84, 0x88, 0x8C):          # SetMaxRelRate (a3 = the ROM header)
                self.write_fm_i_or_ii(a0, r, 0xFF)
            for i in range(9):
                self.wb(a2 + i, self.rb(a0 + i))
            a0 += 9
            self.ww(a2 + 0xA, 1)

    def stop_sfx_tracks(self):                         # loc_BA656
        for i in range(3):
            t = SFX + 0x30 * i
            if self.rb(t) & 0x80:
                self.wb(t, 0)
                self.do_note_off_a(t)
                self.restore_bgm_chn(t)

    def play_spc_sfx(self, d0):
        a0 = self.read_ptr(self.L['SpcSFXPtrs'], d0 - 0xD8)
        a0 += 1
        for i in range(9):
            self.wb(SPC_SFX + i, self.rb(a0 + i))
        self.ww(SPC_SFX + 0xA, 1)
        self.wb(MUSIC + 0x90, self.rb(MUSIC + 0x90) | 4)

    def play_music(self, d0):
        self.silence_all()
        self.play_music_jmpin(d0)

    def play_music_jmpin(self, d0):
        t = self.rb(self.L['MusicTempo'] + d0)
        self.wb(INIT_TEMPO, t)
        self.wb(TEMPO_TIMEOUT, t)
        self.wb(PAL_TEMPO, self.rb(self.L['loc_B8120'] + d0))
        a0 = self.read_ptr(self.L['MusicPtrs'], d0)
        n = self.rb(a0); a0 += 1
        a2 = MUSIC
        for _ in range(n):
            for i in range(9):
                self.wb(a2 + i, self.rb(a0 + i))
            a0 += 9
            self.ww(a2 + 0xA, 1)
            self.wb(a2 + 9, 0x30)
            a2 += 0x30
        self.wb(0xFFD0F1, 4)
        self.wb(0xFFD121, 5)
        self.wb(0xFFD151, 6)

    def silence_all(self):
        self.write_fm1_main(self.a3, 0x2B, 0x80)
        e0 = self.rb(COORD_E0)
        tt = self.rb(TRACK_TIMER)
        for i in range(0x84 * 4):
            self.wb(COORD_E0 + i, 0)
        self.wb(COORD_E0, e0)
        self.wb(TRACK_TIMER, tt)
        self.silence_fm(self.a3)

    def silence_fm(self, a3):
        for d1 in range(7):
            self.write_fm_i_or_ii(a3, 0x28, d1)
        d0 = 0x40
        for _ in range(3):
            for _ in range(4):
                self.ym(0, d0, 0xFF)
                self.ym(1, d0, 0xFF)
                d0 += 4
            d0 -= 0xF

    def do_tempo(self):
        if not self.rb(INIT_TEMPO):
            return
        t = (self.rb(TEMPO_TIMEOUT) - 1) & 0xFF
        self.wb(TEMPO_TIMEOUT, t)
        if t:
            return
        self.wb(TEMPO_TIMEOUT, self.rb(INIT_TEMPO))
        for i in range(6):
            a = MUSIC + 0x30 * i + 0xA
            self.ww(a, self.rw(a) + 1)

    def stop_sfx(self):
        self.stop_sfx_tracks()
        if self.rw(SPC_SFX):
            self.wb(SPC_SFX, 0)
            self.do_note_off_a(SPC_SFX)
            self.restore_bgm_chn(SPC_SFX - 0x90)       # suba.w #$90 before RestoreBGMChn

    def fade_out_music(self):
        self.wb(FADE_REMAIN, 0x28)
        self.wb(FADE_TIMEOUT, 4)
        self.wb(MUSIC, 0)
        a0 = MUSIC + 0x90
        n = self.rb(a0 + 0x21)
        a1 = MUSIC + 0xC0
        for _ in range(n):
            for o in (0x20, 0x1C, 0x27, 0x1E, 0x1F):
                self.wb(a1 + o, self.rb(a0 + o))
            a1 += 0x30

    def do_fading(self):
        if not self.rb(FADE_REMAIN):
            return
        if self.rb(FADE_TIMEOUT):
            self.wb(FADE_TIMEOUT, self.rb(FADE_TIMEOUT) - 1)
            return
        r = (self.rb(FADE_REMAIN) - 1) & 0xFF
        self.wb(FADE_REMAIN, r)
        if not r:
            return self.silence_all()
        self.wb(FADE_TIMEOUT, 4)
        for i in range(5):
            t = MUSIC + 0x30 + 0x30 * i
            self.a3 = t
            self.wb(t + 8, self.rb(t + 8) + 1)
            self.refresh_volume(t, self.rb(t + 8))

    def restore_bgm_chn(self, a3):
        t = a3 - 0x90
        self.wb(t, self.rb(t) & ~4)
        a0 = self.read_ptr(self.L['FMInsPtrs'], self.rb(t + 7))
        self.set_fm_ins(t, a0)

    def active(self):
        return any(self.rb(MUSIC + 0x30 * i) & 0x80 for i in range(10))


# ---------------------------------------------------------------------------------------------
# VGM


def vgm_bytes(init, frames):
    out = bytearray()
    for port, reg, val in init:
        out += bytes((0x52 + port, reg, val))
    for ws in frames:
        for port, reg, val in ws:
            out += bytes((0x52 + port, reg, val))
        out += b'\x62'
    out += b'\x66'
    hdr = bytearray(0x40)
    hdr[0:4] = b'Vgm '
    struct.pack_into('<I', hdr, 0x04, 0x40 + len(out) - 4)
    struct.pack_into('<I', hdr, 0x08, 0x150)
    struct.pack_into('<I', hdr, 0x18, 735 * len(frames))
    struct.pack_into('<I', hdr, 0x24, 60)
    struct.pack_into('<I', hdr, 0x2C, 7670453)
    struct.pack_into('<I', hdr, 0x34, 0x40 - 0x34)
    return bytes(hdr + out)


CHIP_INIT = [(0, 0x2A, 0x80)]   # DAC at its midpoint (the Z80 drum player keeps the DAC enabled)


def render_sound(drv_args, sid, max_frames=360, tail=18):   # (frames at 60 a second)
    drv = Driver(*drv_args)
    drv.frame()                       # RAM is zero: Play_sound_ID 00 = StopAllSound (silences)
    init = CHIP_INIT + drv.writes
    drv.wb(QUEUE, sid)
    frames = []
    end = None
    while len(frames) < max_frames:
        drv.frame()
        frames.append(drv.writes)
        if end is None and (not drv.active() or drv.rb(PAUSED)):   # a paused driver stops
            end = len(frames)
        if end is not None and len(frames) >= end + tail:
            break
    return init, frames, end


def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    music = '--music' in sys.argv
    repo, ffmpeg, disasm, work = (os.path.abspath(a) for a in args[:4])
    ids = [int(x, 16) for x in args[4:]]
    image, labels, table, mism = parse_asm(os.path.join(disasm, 'ps2.sound_driver.asm'))
    for m in mism:
        print('address check: line %d %s: counted %s, label says %06X' % (m[0], m[1], m[2] and '%06X' % m[2], m[3]))
    drv_args = (image, labels, table)
    os.makedirs(work, exist_ok=True)
    if music:
        for sid in ids:
            init, frames, end = render_sound(drv_args, sid, max_frames=30 * 60, tail=0)
            p = os.path.join(work, 'music_%02X.vgm' % sid)
            open(p, 'wb').write(vgm_bytes(init, frames))
            print(p, len(frames), 'frames')
        return
    # SFX names in ID order from the PtrSFX_ labels
    src = open(os.path.join(disasm, 'ps2.sound_driver.asm'), encoding='latin-1').read()
    names = re.findall(r'^PtrSFX_(\w+):', src, re.M)
    out = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2SfxMd')
    os.makedirs(out, exist_ok=True)
    for i, name in enumerate(names):
        sid = 0xA0 + i
        if ids and sid not in ids:
            continue
        # Hidapipe (A9) is a 6.4 s jingle; the rest end well inside 6 s (JetScooter loops: 6 s of it)
        init, frames, end = render_sound(drv_args, sid, max_frames=480 if sid == 0xA9 else 360)
        vgm = os.path.join(work, 'sfx_%02X.vgm' % sid)
        wav = os.path.join(work, 'sfx_%02X.wav' % sid)
        ogg = os.path.join(out, 'sfx_%02X.ogg' % sid)
        open(vgm, 'wb').write(vgm_bytes(init, frames))
        secs = len(frames) / 60.0
        subprocess.run([ffmpeg, '-v', 'error', '-y', '-i', vgm, '-t', '%.3f' % secs, '-ac', '1',
                        '-ar', '22050', wav], check=True)
        subprocess.run([ffmpeg, '-v', 'error', '-y', '-i', wav, '-t', '%.3f' % secs, '-c:a', 'libvorbis',
                        '-q:a', '4', ogg], check=True)
        os.remove(wav)
        print('%02X %-20s %5.2f s%s' % (sid, name, secs, '' if end is not None else ' (still playing at 6 s)'))


if __name__ == '__main__':
    main()
