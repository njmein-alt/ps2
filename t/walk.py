import sys
sys.path.insert(0,sys.argv[1]); import ps2art as P
t,_=P.decomp(open('general/objects/art/character_sprite_sheets.bin','rb').read())
pal=P.pal(open('general/palettes/party.bin','rb').read())
print(len(t)//32,'tiles')
chars=[('Rolf',0x3000,0),('Nei',0x3900,1),('Rudo',0x5400,0),('Amy',0x4200,0),('Hugh',0x5D00,1),('Anna',0x4B00,0),('Kain',0x5D00,0),('Shir',0x4200,1)]
dirs=[('down',[0,8,0x10],0),('up',[0x18,0x20,0x28],0),('left',[0x30,0x38,0x40],0),('right',[0x30,0x38,0x40],1)]
G=4; CW,CH=24,40; S=4
W=len(dirs)*3*CW; H=len(chars)*CH
img=[[(200,200,210)]*W for _ in range(H)]
for r,(n,off,pl) in enumerate(chars):
    base=(off-0x3000)//32
    k=0
    for d,frs,flip in dirs:
        for f in frs:
            ox,oy=k*CW+4,r*CH+4; k+=1
            for cx in range(2):
                for cy in range(4):
                    tt=base+f+cx*4+cy
                    for py in range(8):
                        for px in range(8):
                            b=t[tt*32+py*4+px//2]; c=(b>>4) if px%2==0 else b&15
                            if not c: continue
                            dx=(1-cx)*8+7-px if flip else cx*8+px
                            img[oy+cy*8+py][ox+dx]=pal[pl*16+c]
P.png('../walk_all.png',W*S,H*S,[[p for p in row for _ in range(S)] for row in img for _ in range(S)])
