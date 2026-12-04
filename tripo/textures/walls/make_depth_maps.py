# Height + normal maps for the 128 px tiles listed in tiles.csv. Filters wrap, like the tiles.
# Usage: python make_depth_maps.py <folder with tiles.csv and the tile PNGs> <out folder>
import sys,csv,os,numpy as np
from PIL import Image
D,O=sys.argv[1],sys.argv[2]; os.makedirs(O,exist_ok=True)
def strength(r):
  g,ts,b=r['group'],int(r['set']),int(r['block'])
  if 'walls' in g and ts in (5,6): return 6
  if ts==1: return 2.5 if b==0 else 6        # snow field / Skure metal
  if ts==3: return 3 if b in (5,6,7,8,68) else 5   # sand and flat / rock walls
  return 3                                    # grass, town tiles
def blur(a,s):
  h,w=a.shape; fy=np.fft.fftfreq(h)[:,None]; fx=np.fft.fftfreq(w)[None,:]
  return np.real(np.fft.ifft2(np.fft.fft2(a)*np.exp(-2*(np.pi*s)**2*(fx*fx+fy*fy))))
for r in csv.DictReader(open(os.path.join(D,'tiles.csv'))):
  n=r['file']; rgb=np.asarray(Image.open(os.path.join(D,n+'.png')).convert('RGB')).astype(float)/255
  L=rgb@[.299,.587,.114]; b=[blur(L,s) for s in (0.5,1.7,5,16)]
  h=.6*(b[0]-b[1])+(b[1]-b[2])+.6*(b[2]-b[3])
  h=np.clip((h-np.percentile(h,1))/(np.percentile(h,99)-np.percentile(h,1)+1e-6),0,1)
  Image.fromarray((h*255).astype(np.uint8)).save(os.path.join(O,n+'_height.png'),optimize=True)
  hs=blur(h,0.6)*strength(r)
  dx=(np.roll(hs,-1,1)-np.roll(hs,1,1))/2; dy=(np.roll(hs,-1,0)-np.roll(hs,1,0))/2
  nz=1/np.sqrt(dx*dx+dy*dy+1)
  Image.fromarray(((np.stack([-dx*nz,dy*nz,nz],-1)*.5+.5)*255).astype(np.uint8)).save(os.path.join(O,n+'_normal.png'),optimize=True)
