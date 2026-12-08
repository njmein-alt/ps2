"""gen_orig_views.py - the four Tripo views (front/back/left/right, 1024 px, see-through) of a hero for the
m_N map models, cut from the owner's repaint of the original sprites
(Documents/Codex/2026-12-03/create-high-quality-renders-of-each/ps2-3d-people-rerendered-4x.png, not in git).
    python -I tools/gen_orig_views.py <that png> <row 0-7: rolf nei rudo amy hugh anna kain shir> <name> <out dir>
"""
import sys,os
from PIL import Image
import numpy as np
from PIL import ImageFilter
Image.MAX_IMAGE_PIXELS=None
src=np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(int)
row=int(sys.argv[2]); name=sys.argv[3]; out=sys.argv[4]; os.makedirs(out,exist_ok=True)
y=[1068,2076,3072,4096,5100,6108,7116,8136][row]
# tripo naming: front, back, left(view from char's left -> faces image right), right
cols={'front':150,'back':1010,'right':1900,'left':2780}
crops={}
for v,x0 in cols.items():
    a=src[y-40:y+420, x0:x0+280]
    bg=np.median(np.concatenate([a[:4].reshape(-1,3),a[-4:].reshape(-1,3)]),0)
    near=(np.abs(a-bg).sum(2)<45)
    bgm=np.zeros_like(near); bgm[0]=near[0]; bgm[-1]=near[-1]; bgm[:,0]=near[:,0]; bgm[:,-1]=near[:,-1]
    while True:
        g=bgm.copy(); g[1:]|=bgm[:-1]; g[:-1]|=bgm[1:]; g[:,1:]|=bgm[:,:-1]; g[:,:-1]|=bgm[:,1:]
        g&=near
        if (g==bgm).all(): break
        bgm=g
    fg=~bgm
    ys,xs=np.where(fg)
    crops[v]=(a,fg,ys.min(),ys.max(),xs.min(),xs.max())
H=max(c[3]-c[2] for c in crops.values())
s=900/H
for v,(a,fg,y0,y1,x0,x1) in crops.items():
    alpha=np.asarray(Image.fromarray((fg*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.7))).astype(float)/255
    rgba=np.dstack([a,alpha*255]).clip(0,255).astype(np.uint8)
    im=Image.fromarray(rgba,'RGBA').crop((x0,y0,x1+1,y1+1))
    im=im.resize((round(im.width*s),round(im.height*s)),Image.LANCZOS)
    can=Image.new('RGBA',(1024,1024),(0,0,0,0))
    can.paste(im,((1024-im.width)//2, 62+900-im.height),im)
    can.save(f'{out}/{name}_{v}.png')
