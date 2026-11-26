import sys,re
sys.path.insert(0,sys.argv[1]); import ps2art as P
asm,name,art,palf,out=sys.argv[2:7]
lines=open(asm,encoding='latin-1').read().split('\n')
i=next(k for k,l in enumerate(lines) if l.startswith('PlaneMap_Win%sPortrait:'%name))
vals=[]
for l in lines[i+1:]:
    if not l.strip().startswith('dc.b'): break
    vals+= [int(x,16) for x in re.findall(r'\$([0-9A-Fa-f]+)',l)]
inner=vals[10:-10]
print(name,len(vals),'bytes',len(inner),'inner')
W=10; H=len(inner)//W
base=min(inner); inner=[v-base for v in inner]; print("base",hex(base))
t,_=P.decomp(open(art,'rb').read()); cols=P.pal(open(palf,'rb').read())
img=[[(0,0,0)]*(W*8) for _ in range(H*8)]
for n,ti in enumerate(inner[:W*H]):
    tx,ty=n%W,n//W
    for y in range(8):
        for x in range(8):
            if ti*32>=len(t): continue
            b=t[ti*32+y*4+x//2]; c=(b>>4) if x%2==0 else b&15
            img[ty*8+y][tx*8+x]=cols[c]
s=3; P.png(out,W*8*s,H*8*s,[[p for p in r for _ in range(s)] for r in img for _ in range(s)])
