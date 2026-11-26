import sys, struct, zlib
def decomp(d):
    out=bytearray(); i=0
    while i<len(d) and d[i]!=0xFF:
        n=d[i]; i+=1; chunk=[None]*32
        for _ in range(n):
            v=d[i]; bits=int.from_bytes(d[i+1:i+5],'big'); i+=5
            for p in range(32):
                if bits>>(31-p)&1: chunk[p]=v
        for p in range(32):
            if chunk[p] is None: chunk[p]=d[i]; i+=1
        out+=bytes(chunk)
    return bytes(out), i
def pal(b):
    cols=[]
    for k in range(0,len(b),2):
        w=struct.unpack('>H',b[k:k+2])[0]
        cols.append(tuple(((w>>s)&0xE)*255//14 for s in (0,4,8)))
    return cols
def png(path,w,h,rows):
    raw=b''.join(b'\0'+bytes(sum(r,())) for r in rows)
    c=lambda t,x:struct.pack('>I',len(x))+t+x+struct.pack('>I',zlib.crc32(t+x))
    open(path,'wb').write(b'\x89PNG\r\n\x1a\n'+c(b'IHDR',struct.pack('>IIBBBBB',w,h,8,2,0,0,0))+c(b'IDAT',zlib.compress(raw))+c(b'IEND',b''))
def render(tiles,cols,out,per_row=16,scale=3,colmajor_h=None):
    nt=len(tiles)//32; W=per_row; H=(nt+W-1)//W
    img=[[(40,40,40)]*(W*8) for _ in range(H*8)]
    for t in range(nt):
        if colmajor_h:  # sprite pieces stored column-major
            tx,ty=t//colmajor_h,t%colmajor_h
        else: tx,ty=t%W,t//W
        if tx>=W or ty>=H: continue
        for y in range(8):
            for x in range(8):
                b=tiles[t*32+y*4+x//2]; c=(b>>4) if x%2==0 else b&15
                img[ty*8+y][tx*8+x]=cols[c]
    big=[[p for p in row for _ in range(scale)] for row in img for _ in range(scale)]
    png(out,W*8*scale,H*8*scale,big)
if __name__=='__main__':
    art,palf,palidx,out=sys.argv[1],sys.argv[2],int(sys.argv[3]),sys.argv[4]
    per=int(sys.argv[5]) if len(sys.argv)>5 else 16
    cm=int(sys.argv[6]) if len(sys.argv)>6 else None
    t,used=decomp(open(art,'rb').read())
    p=pal(open(palf,'rb').read())[palidx*16:palidx*16+16]
    print(art,len(t)//32,'tiles, consumed',used)
    render(t,p,out,per,colmajor_h=cm)
