"""Conditional-assembly-aware reader for ps2.asm plus dc.* data parsing."""
import re
from asmsyms import load, evaluate, DIS
SYMS,_=load()
DEFAULT_CFG=dict(zeroOffsetOptimization=0,bugfixes=0,dezo_steal_fix=0,walk_speed=0,exp_gain=0,
                 meseta_gain=0,checksum_remove=0,revision=2,cross_patch=0)
def active_lines(cfg=None, path=DIS+'ps2.asm'):
    """Yield (lineno, text) for lines active under cfg (if/elseif/else/endif)."""
    cfg=dict(DEFAULT_CFG,**(cfg or {}))
    syms=dict(SYMS); syms.update(cfg)
    stack=[]  # (parent_active, this_branch_active, any_taken)
    active=True
    for n,l in enumerate(open(path,encoding='latin-1'),1):
        s=l.split(';')[0].strip()
        m=re.match(r'^(if|elseif|else|endif)\b\s*(.*)$',s,re.I)
        if m:
            kw=m.group(1).lower(); cond=m.group(2).replace('<>','!=')
            def ev(c):
                c=re.sub(r'(?<![<>!=])=(?!=)','==',c)
                try: return bool(evaluate(c,syms))
                except Exception: return None
            if kw=='if':
                v=ev(cond)
                if v is None: v=False
                stack.append((active,v)); active=active and v
            elif kw=='elseif':
                pa,taken=stack[-1]; v=ev(cond) if not taken else False
                v=bool(v); stack[-1]=(pa,taken or v); active=pa and v and not taken
            elif kw=='else':
                pa,taken=stack[-1]; active=pa and not taken; stack[-1]=(pa,True)
            else:
                pa,_=stack.pop(); active=pa
            continue
        if active: yield n,l.rstrip('\n')
LABEL=re.compile(r'^([A-Za-z_][A-Za-z0-9_]*):')
def split_args(s):
    out=[];depth=0;cur=''
    for ch in s:
        if ch=='(' : depth+=1
        if ch==')' : depth-=1
        if ch==',' and depth==0: out.append(cur.strip());cur=''
        else: cur+=ch
    if cur.strip(): out.append(cur.strip())
    return out
def val(tok):
    """int if resolvable else the symbolic string"""
    try: return evaluate(tok,SYMS)
    except Exception: return tok
def _load_charset(fn):
    m={}
    for l in open(DIS+fn,encoding='latin-1'):
        s=l.split(';')[0].strip()
        mm=re.match(r"charset\s+('.'|\d+)\s*,\s*(.*)$",s)
        if not mm: continue
        k=mm.group(1); k=ord(k[1]) if k.startswith("'") else int(k)
        v=mm.group(2).strip()
        if v.startswith('"'):
            codes=[int(x) for x in re.findall(r'\\(\d+)',v)]
            for i,c in enumerate(codes): m[k+i]=c
        else: m[k]=evaluate(v,SYMS)
    return m
CHARSETS={'cs1':_load_charset('tables/characters/charset1.asm'),'cs2':_load_charset('tables/characters/charset2.asm')}
def blocks(cfg=None):
    """Return ordered list of (label, lineno, [items]) where item = (size, value|str) for dc.* lines.
    Non-data lines are recorded as ('code', text)."""
    res=[];cur=None;cs=None
    for n,l in active_lines(cfg):
        st=l.split(';')[0].strip()
        if re.match(r'include\s+"tables/characters/charset1',st): cs='cs1'
        elif re.match(r'include\s+"tables/characters/charset2',st): cs='cs2'
        elif st=='charset': cs=None
        m=LABEL.match(l)
        rest=l
        if m:
            cur=(m.group(1),n,[]);res.append(cur)
            rest=l[m.end():]
        if cur is None: continue
        s=rest.split(';')[0].strip()
        if not s: continue
        dm=re.match(r'^dc\.([bwl])\s+(.*)$',s,re.I)
        if dm:
            size={'b':1,'w':2,'l':4}[dm.group(1).lower()]
            for a in split_args(dm.group(2)):
                rep=re.match(r'^\[(.+?)\](.*)$',a)
                if rep:
                    for _ in range(evaluate(rep.group(1),SYMS)): cur[2].append((size,val(rep.group(2))))
                elif a.startswith('"') or a.startswith("'"):
                    cur[2].append(('str',a[1:-1],cs))
                else: cur[2].append((size,val(a)))
        else:
            cur[2].append(('code',s))
    return res
def table(name, cfg=None, _cache={}):
    key=repr(cfg)
    if key not in _cache: _cache[key]={b[0]:b for b in blocks(cfg)}, blocks(cfg)
    return _cache[key]

def to_bytes(items):
    """Flatten items to a list of ints (None for unresolved symbols)."""
    out=[]
    for it in items:
        if it[0]=='code': continue
        if it[0]=='str':
            m=CHARSETS.get(it[2]) if it[2] else None
            for ch in it[1]: out.append(m.get(ord(ch),ord(ch)) if m else ord(ch))
            continue
        size,v=it
        if isinstance(v,str): out.extend([None]*size)
        else:
            v&=(1<<(8*size))-1
            out.extend(list(v.to_bytes(size,'big')))
    return out
ROM=open(DIS+'ps2original_en02.bin','rb').read()
def rom_find(bs, minrun=8):
    """Find offsets in ROM where bs (with None wildcards) matches."""
    # anchor on longest run of known bytes
    best=(0,0);i=0
    while i<len(bs):
        if bs[i] is None: i+=1;continue
        j=i
        while j<len(bs) and bs[j] is not None: j+=1
        if j-i>best[1]-best[0]: best=(i,j)
        i=j
    a,b=best
    if b-a<min(minrun,len([x for x in bs if x is not None])): return []
    anchor=bytes(bs[a:b]);res=[];p=ROM.find(anchor)
    while p!=-1:
        base=p-a
        if base>=0 and all(x is None or ROM[base+k]==x for k,x in enumerate(bs)): res.append(base)
        p=ROM.find(anchor,p+1)
    return res
