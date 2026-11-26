import sys, glob, zlib, struct
sys.path.insert(0, sys.argv[1]); from ps2lib import fastpng
def readpng(p, s):
    d = open(p, 'rb').read(); i = 8; idat = b''
    while i < len(d):
        n = struct.unpack('>I', d[i:i+4])[0]; t = d[i+4:i+8]; c = d[i+8:i+8+n]
        if t == b'IHDR': w, h = struct.unpack('>II', c[:8])
        if t == b'IDAT': idat += c
        i += 12 + n
    raw = zlib.decompress(idat); st = w*3 + 1
    return [[tuple(raw[y*st+1+x*3:y*st+4+x*3]) for x in range(0, w, s)] for y in range(0, h, s)]
files = sys.argv[3:]; s = int(sys.argv[2]) ; ims = [readpng(f, s) for f in files]
W = max(len(i[0]) for i in ims); H = sum(len(i) + 4 for i in ims)
img = [[(255, 255, 255)]*W for _ in range(H)]; y = 0
for im in ims:
    for r in im:
        img[y][:len(r)] = r; y += 1
    y += 4
fastpng('../contact.png', img, 1)
