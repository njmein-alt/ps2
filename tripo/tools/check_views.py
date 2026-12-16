"""Check four Tripo multiview inputs before generating. Args: folder (front.png left.png right.png back.png)
Reports size, background, figure box (top/feet as a fraction of height) and dark-pixel share, and flags problems."""
import sys, os, numpy as np
from PIL import Image
F=sys.argv[1]; rows=[]; bad=[]
for v in ('front','left','right','back'):
    p=os.path.join(F,v+'.png')
    if not os.path.exists(p): bad.append(f'{v}: missing {p}'); continue
    im=Image.open(p); a=np.asarray(im.convert('RGB')).astype(int); H,W=a.shape[:2]
    bg=np.median(np.concatenate([a[0],a[-1],a[:,0],a[:,-1]]),axis=0); m=np.abs(a-bg).sum(2)>30; ys,xs=np.where(m)
    L=(a@np.array([.299,.587,.114]))[m]; top,feet=ys.min()/H,ys.max()/H; dark=100*(L<35).mean()
    rows.append((v,top,feet)); print(f'{v:6s} {im.size} background {bg.astype(int).tolist()} figure x {xs.min()}-{xs.max()} top {top:.3f} feet {feet:.3f} dark {dark:.1f}%')
    if min(im.size)<1024: bad.append(f'{v}: small ({im.size}); use at least 2048 px')
    if bg.min()<235: bad.append(f'{v}: background is not white ({bg.astype(int).tolist()})')
    if dark>15: bad.append(f'{v}: {dark:.0f}% near-black figure pixels; lighting too dark for Tripo')
if rows:
    tops=[r[1] for r in rows]; feet=[r[2] for r in rows]
    if max(tops)-min(tops)>0.02 or max(feet)-min(feet)>0.02: bad.append(f'scale differs between views: tops {[round(t,3) for t in tops]}, feet {[round(f,3) for f in feet]}')
print('PROBLEMS:' if bad else 'OK: sizes, white background, lighting and matched scale look right.')
for b in bad: print(' -',b)
print('Still check by eye: same pose and details in all views (weapons!), same paint, Left view faces image-left.')
