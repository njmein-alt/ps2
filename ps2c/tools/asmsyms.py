"""Parse ps2.constants.asm into a symbol table {name: int}."""
import os, re
# Path to a checkout of innocenthedgehog/ps2disasm (with the original ROMs)
DIS=os.path.join(os.environ.get('PS2DISASM', '../../ps2disasm'), '')
def num(tok):
    tok=tok.strip()
    if tok.startswith('$'): return int(tok[1:],16)
    if tok.startswith('%'): return int(tok[1:],2)
    return int(tok)
def evaluate(expr, syms):
    e=expr.strip()
    e=re.sub(r'ramaddr\(\s*\$([0-9A-Fa-f]+)\s*\)', lambda m: str(int(m.group(1),16)&0xFFFFFFFF), e)
    e=re.sub(r'\$([0-9A-Fa-f]+)', lambda m: str(int(m.group(1),16)), e)
    e=re.sub(r'%([01]+)', lambda m: str(int(m.group(1),2)), e)
    e=re.sub(r'\b0+(\d)', r'\1', e)   # AS accepts 007; Python doesn't
    # AS gives shifts the precedence of * and /; Python puts them below +
    e=re.sub(r'<<\s*(\d+)', lambda m: '*'+str(1<<int(m.group(1))), e)
    e=re.sub(r'>>\s*(\d+)', lambda m: '//'+str(1<<int(m.group(1))), e)
    e=re.sub(r'\b([A-Za-z_][A-Za-z0-9_]*)\b', lambda m: str(syms[m.group(1)]) if m.group(1) in syms else m.group(1), e)
    if re.search(r'[A-Za-z_]', e): raise KeyError(e)
    return int(eval(e))
def load():
    syms={}
    pending=[]
    for line in open(DIS+'ps2.constants.asm',encoding='latin-1'):
        m=re.match(r'^\s*([A-Za-z_][A-Za-z0-9_]*)\s*:?=\s*(.*)$',line)
        if not m: continue
        name,rest=m.group(1),m.group(2)
        if name in ('offset','ptrsize','idstart'): continue
        code,_,comment=rest.partition(';')
        code=code.strip()
        if code.startswith('id('):
            cm=re.search(r'\$?[0-9A-Fa-f]+',comment)
            v=comment.strip().split()[0] if comment.strip() else None
            syms[name]=num(v)
            continue
        try: syms[name]=evaluate(code,syms)
        except Exception: pending.append((name,code))
    for _ in range(3):
        rest=[]
        for n,c in pending:
            try: syms[n]=evaluate(c,syms)
            except Exception: rest.append((n,c))
        pending=rest
    return syms,pending
if __name__=='__main__':
    s,p=load()
    print(len(s),'symbols; unresolved:',p[:20])
