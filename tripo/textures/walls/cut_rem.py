# Cut the owner's faithful render of ps2_remaining_textures_and_walls.png into 128 px seamless tiles.
import sys,csv,re,numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS=None
F,S,KEY,BLK,OUT=sys.argv[1:6]
R=np.asarray(Image.open(F).convert('RGB')).astype(float); k=R.shape[1]/2400
def ratio(a):
  gx=np.abs(np.diff(a,axis=1)).mean()+1e-6; gy=np.abs(np.diff(a,axis=0)).mean()+1e-6
  return np.abs(a[:,0]-a[:,-1]).mean()/gx, np.abs(a[0]-a[-1]).mean()/gy
def blur1(v,s=3):
  kk=np.exp(-0.5*(np.arange(-3*s,3*s+1)/s)**2); kk/=kk.sum()
  pad=np.concatenate([v[-3*s:],v,v[:3*s]]); return np.stack([np.convolve(pad[:,c],kk,'valid') for c in range(v.shape[1])],1)
def ramp(a,axis):
  a=np.moveaxis(a,axis,1).copy(); W=a.shape[1]; d=blur1(a[:,0]-a[:,-1]); w=np.linspace(0,1,W)[None,:,None]
  return np.moveaxis(a+d[:,None,:]*w-d[:,None,:]/2,1,axis)
rows=list(csv.DictReader(open(KEY))); out=[]
for r in rows:
  x,y=int(r['x'])*k,int(r['y'])*k; q=48*k   # one block = 48 sheet px
  ts,b,p=int(r['set']),int(r['block']),int(r['palette'])
  best=None
  for qy in (0,q):
    for qx in (0,q):
      x0,y0=int(round(x+qx)),int(round(y+qy)); a=R[y0:y0+int(round(q)),x0:x0+int(round(q))]
      sx,sy=ratio(a); sc=sx+sy
      if best is None or sc<best[0]: best=(sc,a)
  ob=np.asarray(Image.open(f'{BLK}/blocks_{ts}_{p}.png').convert('RGB')).astype(float)[(b//16)*32:(b//16)*32+32,(b%16)*32:(b%16)*32+32]
  # does the original block repeat cleanly on each axis? (edge/corner pieces don't)
  ex=np.abs(ob[:,0]-ob[:,-1]).mean(); ey=np.abs(ob[0]-ob[-1]).mean()
  t=best[1]; fx=ex<25; fy=ey<25
  if fx: t=ramp(t,1)
  if fy: t=ramp(t,0)
  r['fix']=('x' if fx else '')+('y' if fy else '')
  img=Image.fromarray(np.clip(t,0,255).astype(np.uint8)).resize((128,128),Image.LANCZOS)
  area=re.sub(r'[^A-Za-z0-9]+','_',r['area']).strip('_')
  name=f's{ts}_b{b:03d}__{area}'
  img.save(f'{OUT}/{name}.png'); out.append([name,r['group'],ts,b,p,r['area'],r['fix'] or 'none'])
with open(f'{OUT}/../tiles.csv','w',newline='') as f:
  w=csv.writer(f); w.writerow(['file','group','set','block','palette','area','seam_fix']); w.writerows(out)
print(len(out),'tiles')
