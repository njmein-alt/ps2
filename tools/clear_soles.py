"""clear_soles.py - paints the black soles of an m_N map hero (made from the original sprite renders,
whose outline left the soles black) in the boot colour (owner 0.127).
    NODE_PATH=<gt>/node_modules node tools/uv_heights.cjs Resources/Ps23D/m_0.glb uv.json
    python -I tools/clear_soles.py uv.json m_0_c.jpg m_0_c.jpg 0.065
(the last number: up to which part of the height the soles go). Run after tools/gen_3d_textures.py."""
import json,sys
from PIL import Image, ImageDraw
import numpy as np
tris=json.load(open(sys.argv[1])); tex=Image.open(sys.argv[2]).convert('RGB'); W,H=tex.size
cut=float(sys.argv[4])
mask=Image.new('L',(W,H),0); d=ImageDraw.Draw(mask)
ring=Image.new('L',(W,H),0); r=ImageDraw.Draw(ring)
for t in tris:
    pts=[(t[1]*W,t[2]*H),(t[3]*W,t[4]*H),(t[5]*W,t[6]*H)]
    if t[0]<=cut: d.polygon(pts,fill=255)
    elif t[0]<=cut*2.5: r.polygon(pts,fill=255)
from PIL import ImageFilter
mask=mask.filter(ImageFilter.MaxFilter(9))
a=np.asarray(tex).astype(float); m=np.asarray(mask)>0; rg=np.asarray(ring)>0
lum=a.mean(2)
print('sole px',m.sum(),'dark in sole',(m&(lum<90)).sum())
# boot colour: bright pixels just above the sole
mx=a.max(2)
ref=a[rg&(mx>=70)]; col=np.median(ref,0) if len(ref) else np.array([200,200,205.]); print('boot',col)
dark=m&(mx<60)               # near black only: dark boots (Nei's purple) stay
# keep a little shading: scale by brightness relative
k=(0.82+0.18*(mx/60)).clip(0,1)[...,None]
a[dark]=(col*k)[dark]
Image.fromarray(a.clip(0,255).astype(np.uint8)).save(sys.argv[3],quality=92)
