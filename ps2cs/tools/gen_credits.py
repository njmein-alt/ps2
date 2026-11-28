"""gen_credits.py - the staff credits at the end of the game.

    python -I ps2cs/tools/gen_credits.py <repo> <disassembly folder>

asm: EndingCredits_Script - each entry is a column (in tiles), then letters; $C1 starts the next
line, $C3 the next line after a gap, $C4 ends a screen, $C5 ends the credits. Lower case is the
job (shown in the credits' own smaller letters), upper case the names.

Writes unity/Assets/PhantasyStar2/Resources/Ps2Text/credits.txt: screens split by "---", a line
per line (blank: a gap); a job line starts with "~".
"""
import os
import re
import sys

sys.dont_write_bytecode = True
repo, disasm = os.path.abspath(sys.argv[1]), os.path.abspath(sys.argv[2])
lines = open(os.path.join(disasm, 'ps2.asm'), encoding='latin-1').read().split('\n')
start = next(i for i, l in enumerate(lines) if l.startswith('EndingCredits_Script:'))
data = []
for l in lines[start + 1:]:
    if re.match(r'^[A-Za-z_]\w*:', l):
        break
    m = re.match(r'\s*dc\.b\s+(.*)', l.split(';')[0])
    if m:
        data += [int(v.strip()[1:], 16) for v in m.group(1).split(',') if v.strip()]

screens, screen, line, column = [], [], '', None
for b in data:
    if column is None:
        column = b
        continue
    if b in (0xC1, 0xC3, 0xC4, 0xC5):
        text = line.strip()
        if text:
            screen.append(('~' + text.upper()) if text == text.lower() else text)
        if b == 0xC3:
            screen.append('')
        line, column = '', None
        if b in (0xC4, 0xC5) and screen:
            screens.append(screen)
            screen = []
        if b == 0xC5:
            break
        continue
    line += chr(b)

out = os.path.join(repo, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps2Text', 'credits.txt')
with open(out, 'w', encoding='utf-8', newline='\n') as f:
    f.write('\n---\n'.join('\n'.join(s).strip('\n') for s in screens) + '\n')
print(len(screens), 'screens ->', out)
