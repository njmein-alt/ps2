"""Nemesis decompressor (standard console format)."""
class Bits:
    def __init__(s, d, p): s.d = d; s.p = p * 8
    def read(s, n):
        v = 0
        for _ in range(n):
            byte = s.d[s.p >> 3]; v = (v << 1) | ((byte >> (7 - (s.p & 7))) & 1); s.p += 1
        return v
def nemesis(d):
    hdr = (d[0] << 8) | d[1]; xor = hdr & 0x8000; ntiles = hdr & 0x7FFF
    i = 2; codes = {}; nyb = 0
    while d[i] != 0xFF:
        if d[i] & 0x80:
            nyb = d[i] & 0x0F; i += 1; continue
        b = d[i]; cnt = ((b >> 4) & 7) + 1; ln = b & 0x0F; code = d[i+1]; i += 2
        codes[(ln, code)] = (nyb, cnt)
    i += 1
    bs = Bits(d, i); out = []; total = ntiles * 64
    while len(out) < total:
        v = 0; ln = 0
        while True:
            v = (v << 1) | bs.read(1); ln += 1
            if ln == 6 and v == 0x3F:
                nyb2 = bs.read(7); cnt = ((nyb2 >> 4) & 7) + 1; out += [nyb2 & 0xF] * cnt; break
            if (ln, v) in codes:
                n, c = codes[(ln, v)]; out += [n] * c; break
            if ln > 8: raise ValueError('bad code at bit %d' % bs.p)
    out = out[:total]
    res = bytearray()
    prev = 0
    for k in range(0, total, 8):
        row = 0
        for n in out[k:k+8]: row = (row << 4) | n
        if xor: row ^= prev; prev = row
        res += row.to_bytes(4, 'big')
    return bytes(res)
