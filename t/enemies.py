import sys, re, os
sys.path.insert(0, sys.argv[1]); from ps2lib import *
A = Asm('ps2.asm'); out = sys.argv[2]
battle = pal(open('general/palettes/battle.bin','rb').read())
L = A.lines; i0 = A.idx['EnemyData']; n = 0; seen = {}
names = [l.split(':')[0] for l in L[i0:] if re.match(r'^Enemy_\w+:', l)]
cache = {}
for k, name in enumerate(names, 1):
    i = A.idx[name]; pw = None; art = mp = None
    for l in L[i+1:i+30]:
        if 'Palette data' in l: pw = [int(v,16) for v in re.findall(r'\$([0-9A-Fa-f]{4})', l)]
        m = re.search(r'dc\.l\s+(Art_\w+)', l); art = art or (m and m.group(1))
        m = re.search(r'dc\.l\s+(Mapping_\w+|Map_\w+|\w+)\s*;\s*Sprite mappings', l); mp = mp or (m and m.group(1))
        if re.match(r'^Enemy_\w+:', l): break
    if not (pw and art and mp and art in A.bin): print('skip', name, art, mp); continue
    if art not in cache: cache[art] = bytes(32) + decomp(open(A.bin[art],'rb').read())[0]  # game unpacks enemy art one tile in
    tiles = cache[art]
    ep = [(0,0,0)] + pal(b''.join(v.to_bytes(2,'big') for v in pw))
    def cfl(line):
        if line == 2: return lambda c: ep[c]
        return lambda c: battle[line*16+c]
    cvs = []
    for f in A.table(mp):
        cv = Canvas()
        try: frame(cv, tiles, A.data(f), cfl, base_line=2)
        except Exception as e: print('frame err', name, f, e)
        cvs.append(cv)
    fam = os.path.splitext(os.path.basename(A.bin[art]))[0]
    nice = re.sub(r'(?<!^)(?=[A-Z])', '_', name[6:]).lower()
    d = os.path.join(out, fam); os.makedirs(d, exist_ok=True)
    body, fx = split_body_effects(cvs)
    ok = sheet(body, os.path.join(d, '%03d_%s.png' % (k, nice)))
    if fx: sheet_cropped(fx, os.path.join(d, '%03d_%s_effects.png' % (k, nice)))
    n += ok
print(n, 'of', len(names))
