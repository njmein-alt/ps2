# Height + normal maps for the 192 px dungeon tiles. Filters wrap, so the maps tile like the colour images.
import sys,glob,os,numpy as np
from PIL import Image,ImageDraw
S=sys.argv[1]; D=f'{S}/dun/hq'; O=f'{S}/dun/maps'; os.makedirs(O,exist_ok=True)
ST={'plank':5,'pipe':7,'orange':6,'octagon':7,'pool':2,'machine':7,'brick':6,'cracked':6,'ice':2.5,'crevice':3}
def blur(a,s):
  h,w=a.shape; fy=np.fft.fftfreq(h)[:,None]; fx=np.fft.fftfreq(w)[None,:]
  return np.real(np.fft.ifft2(np.fft.fft2(a)*np.exp(-2*(np.pi*s)**2*(fx*fx+fy*fy))))
l=np.array([-.6,.5,.62]); l/=np.linalg.norm(l); prev={}
for f in sorted(glob.glob(D+'/*.png')):
  n=os.path.basename(f)[:-4]; st=ST[n.split('_')[0]]
  rgb=np.asarray(Image.open(f).convert('RGB')).astype(float)/255; L=rgb@[.299,.587,.114]
  b=[blur(L,s) for s in (0.7,2.5,8,24)]
  h=.6*(b[0]-b[1])+1*(b[1]-b[2])+.6*(b[2]-b[3])
  h=np.clip((h-np.percentile(h,1))/(np.percentile(h,99)-np.percentile(h,1)),0,1)
  Image.fromarray((h*255).astype(np.uint8)).save(f'{O}/{n}_height.png',optimize=True)
  hs=blur(h,0.8)*st
  dx=(np.roll(hs,-1,1)-np.roll(hs,1,1))/2; dy=(np.roll(hs,-1,0)-np.roll(hs,1,0))/2
  nz=1/np.sqrt(dx*dx+dy*dy+1); nm=np.stack([-dx*nz,dy*nz,nz],-1)
  Image.fromarray(((nm*.5+.5)*255).astype(np.uint8)).save(f'{O}/{n}_normal.png',optimize=True)
  k=n.split('__')[0]
  if k not in prev:
    lit=np.clip(rgb*(.35+.9*np.clip(nm@l,0,1)[...,None]),0,1); prev[k]=(rgb,lit,h)
C=192; im=Image.new('RGB',(3*C*2+20,5*(C+18)),(24,24,24)); d=ImageDraw.Draw(im)
for i,(k,(a,b,h)) in enumerate(prev.items()):
  x=(i%2)*(3*C+20); y=(i//2)*(C+18)
  for j,z in enumerate([a,b,np.stack([h]*3,-1)]): im.paste(Image.fromarray((z*255).astype(np.uint8)),(x+j*C,y+16))
  d.text((x+2,y+2),k+'   flat | lit | height',fill=(255,255,255))
im.save(f'{S}/dun/dungeon_lit.jpg',quality=90); print(len(os.listdir(O)),'maps')
