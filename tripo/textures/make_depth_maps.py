# Height + normal maps from a seamless albedo tile. All filtering wraps, so maps stay seamless.
import sys,numpy as np
from PIL import Image
S=sys.argv[1]; G=f'{S}/tex/g'; O=f'{S}/tex/d'
import os; os.makedirs(O,exist_ok=True)
# strength of normal map, and weights of (fine, medium, coarse) detail in the height
P={'t_grass':(4,(1,.6,.2)),'t_drygrass':(4,(1,.6,.3)),'t_paving':(6,(.4,1,.6)),'t_ruinpaving':(6,(.5,1,.6)),
   't_snow':(3,(.6,1,.5)),'t_walkway':(6,(.4,1,.5)),'t_river':(1.5,(1,.5,.2)),'o_grass':(4,(1,.6,.2)),
   'o_grassdirt':(4,(1,.7,.4)),'o_desert':(6,(.6,1,.4)),'o_sea':(1.5,(1,.5,.2)),'o_deepwater':(1.5,(1,.6,.3))}
def blur(a,s):
  h,w=a.shape; fy=np.fft.fftfreq(h)[:,None]; fx=np.fft.fftfreq(w)[None,:]
  return np.real(np.fft.ifft2(np.fft.fft2(a)*np.exp(-2*(np.pi*s)**2*(fx*fx+fy*fy))))
for n,(st,(wf,wm,wc)) in P.items():
  rgb=np.asarray(Image.open(f'{G}/{n}.png').convert('RGB')).astype(float)/255
  L=rgb@[.299,.587,.114]
  b1,b2,b3,b4=blur(L,1),blur(L,4),blur(L,16),blur(L,64)
  h=wf*(b1-b2)+wm*(b2-b3)+wc*(b3-b4)
  h=(h-np.percentile(h,1))/(np.percentile(h,99)-np.percentile(h,1)); h=np.clip(h,0,1)
  Image.fromarray((h*255).astype(np.uint8)).save(f'{O}/{n}_height.png',optimize=True)
  hs=blur(h,1.0)*st
  dx=(np.roll(hs,-1,1)-np.roll(hs,1,1))/2; dy=(np.roll(hs,-1,0)-np.roll(hs,1,0))/2
  nz=1/np.sqrt(dx*dx+dy*dy+1); nm=np.stack([-dx*nz,dy*nz,nz],-1)   # OpenGL / Unity (Y+) convention
  Image.fromarray(((nm*.5+.5)*255).astype(np.uint8)).save(f'{O}/{n}_normal.png',optimize=True)
  print(n,'ok')
