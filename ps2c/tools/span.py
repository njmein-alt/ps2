from asmsrc import *
BS=blocks()
IDX={b[0]:i for i,b in enumerate(BS)}
def span(start, end=None, cfg=None, nbytes=None):
    bs=BS if cfg is None else blocks(cfg)
    idx=IDX if cfg is None else {b[0]:i for i,b in enumerate(bs)}
    i=idx[start];items=[]
    while i<len(bs):
        if end and bs[i][0]==end: break
        items+= [x for x in bs[i][2] if x[0]!='code']
        if nbytes and len(to_bytes(items))>=nbytes: break
        i+=1
    return items
def after(label,n=3):
    i=IDX[label]; return [b[0] for b in BS[i:i+n]]
