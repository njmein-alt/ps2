import sys,re
sys.path.insert(0,sys.argv[1]); import ps2art as P
asm=open(sys.argv[2],encoding='latin-1').read().split('\n')
pal=P.pal(open(sys.argv[3],'rb').read())  # 32 colours: lines 0,1
outdir=sys.argv[4]
def block(label):
    i=asm.index(label+':'); v=[]
    for l in asm[i+1:]:
        s=l.strip()
        if not s.startswith('dc.b'): break
        v+=[int(x,16) for x in re.findall(r'\$([0-9A-Fa-f]+)',s)]
    return v
def frames(maplabel):
    i=asm.index(maplabel+':'); out=[]
    for l in asm[i+1:]:
        m=re.match(r'\s*dc\.w\s+(\w+)-'+maplabel,l)
        if not m: break
        out.append(m.group(1))
    return out
chars=[('Rolf','Rolf','rolf',0),('Nei','Nei','nei',1),('Rudo','Rudo','rudo',0),('Amy','Amy','amy_shir',0),
       ('Hugh','Hugh','hugh_kain',1),('Anna','Anna','anna',0),('Kain','Kain','hugh_kain',0),('Shir','Shir','amy_shir',1)]
S=3
for name,ml,art,line in chars:
    tiles,_=P.decomp(open('battle/art/%s.bin'%art,'rb').read())
    fl=frames('Mapping_Battle'+ml); imgs=[]
    for f in fl:
        v=block(f); n=v[0]; pcs=[v[1+k*5:6+k*5] for k in range(n)]
        cv=[[None]*96 for _ in range(96)]
        for y,sz,at,lo,x in pcs:
            y=y-256 if y>127 else y; x=x-256 if x>127 else x
            w=((sz>>2)&3)+1; h=(sz&3)+1; t0=((at&7)<<8)|lo; hf=at&8; vf=at&0x10
            pl=(line+((at>>5)&3))&1
            for cx in range(w):
                for cy in range(h):
                    t=t0+cx*h+cy
                    if t*32>=len(tiles): continue
                    for py in range(8):
                        for px in range(8):
                            b=tiles[t*32+py*4+px//2]; c=(b>>4) if px%2==0 else b&15
                            if not c: continue
                            dx=(w-1-cx)*8+7-px if hf else cx*8+px
                            dy=(h-1-cy)*8+7-py if vf else cy*8+py
                            X,Y=48+x+dx,72+y+dy
                            if 0<=X<96 and 0<=Y<96: cv[Y][X]=pal[pl*16+c]
        imgs.append(cv)
    W=96*len(imgs); rows=[]
    for Y in range(96):
        r=[]
        for cv in imgs: r+= [p or (200,200,210) for p in cv[Y]]
        rows.append(r)
    P.png('%s/body_%s.png'%(outdir,name.lower()),W*S,96*S,[[p for p in r for _ in range(S)] for r in rows for _ in range(S)])
    print(name,len(fl),'frames',[f.split('_',2)[-1] for f in fl])
