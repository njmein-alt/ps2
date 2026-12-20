# blender -b -P domes.py -- in.glb out.glb   small base: four small round domes, two black pits (clean straight cuts), big dome on the blue base; painted wear baked on the new parts
import bpy,bmesh,sys,os,math,statistics
from mathutils import Vector as V, Matrix as MT
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import wear
src,dst=sys.argv[-2:]; assert not os.path.exists(dst),'exists'; BLUE='blue' in os.path.basename(src)
E=lambda k,d: float(os.environ.get(k,d)); FX=E('FX','.3'); FY=E('FY','.24'); R=E('R','.048')
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o=[x for x in bpy.data.objects if x.type=='MESH'][0]; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
if o.parent: bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True); bpy.context.view_layer.update()
c=[V(b) for b in o.bound_box]; lo=V([min(v[i] for v in c) for i in range(3)]); hi=V([max(v[i] for v in c) for i in range(3)]); L=hi-lo; ce=(lo+hi)/2
dg=bpy.context.evaluated_depsgraph_get()
def top(x,y):
    h,p,n,i=o.ray_cast(V((x,y,hi.z+1)),V((0,0,-1)),depsgraph=dg); return p.z if h else lo.z
M4=wear.paint('frame',(.5,.42,.3)); M1=wear.paint('dome',(.3,.32,.14)); M2=wear.paint('collar',(.24,.2,.14)); M3=wear.plain('void',(.003,.003,.003),1,True); parts=[]
def add(n,bm,m,loc=(0,0,0),smooth=False):
    if smooth:
        for f in bm.faces: f.smooth=True
    me=bpy.data.meshes.new(n); bm.to_mesh(me); bm.free(); q=bpy.data.objects.new(n,me); q.location=loc; bpy.context.scene.collection.objects.link(q); me.materials.append(m); return q
def dome(x,y,z,r,flat,seg=40):
    bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=seg,v_segments=seg//2,radius=r); bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.z<-1e-6],context='VERTS')
    for v in bm.verts: v.co.z*=flat
    parts.append(add('dome',bm,M1,(x,y,z),True))
def cone(x,y,z0,z1,r0,r1,seg=40):
    bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=seg,radius1=r0,radius2=r1,depth=z1-z0,matrix=MT.Translation((x,y,(z0+z1)/2))); parts.append(add('collar',bm,M2))
for sx in(1,-1):
    for sy in(1,-1):
        x=ce.x+sx*FX*L.x; y=ce.y+sy*FY*L.y; s=[top(x+R*.8*math.cos(k*math.pi/4),y+R*.8*math.sin(k*math.pi/4)) for k in range(8)]+[top(x,y)]; z0=min(s); z1=max(s)+R*.12
        cone(x,y,z0,z1,R*1.18,R*1.12); dome(x,y,z1,R,.8)
if BLUE:   # the blue base's Tripo model has no big dome: add one like the red base's
    RB=E('RB','.18')*L.y; zt=max(top(ce.x+RB*.5*math.cos(k*math.pi/6),ce.y+RB*.5*math.sin(k*math.pi/6)) for k in range(12)); zt=max(zt,top(ce.x,ce.y))
    cone(ce.x,ce.y,zt-.05,zt+.004,RB*.5,RB*.62,48); cone(ce.x,ce.y,zt+.004,zt+.02,RB*1.03,RB*1.03,64); dome(ce.x,ce.y,zt+.02,RB,.55,64); print('big dome at',round(zt,3),'radius',round(RB,3),flush=True)
# pits
VX0=E('VX0','-.2'); VX1=E('VX1','.14'); VW=E('VW','.045'); boxes=[]
for sy in(1,-1):
    x0=ce.x+VX0*L.x; x1=ce.x+VX1*L.x; y=ce.y+sy*FY*L.y; y0=y-VW*L.y; y1=y+VW*L.y
    hs=[top(x0+(x1-x0)*i/10,yy) for i in range(11) for yy in(y0-.004,y1+.004)]+[top(xx,y0+(y1-y0)*j/3) for j in range(4) for xx in(x0-.004,x1+.004)]
    boxes.append((x0,x1,y0,y1,statistics.median(hs)))
me0=o.data; bm=bmesh.new(); bm.from_mesh(me0); ZC=ce.z-.02; removed=0
for x0,x1,y0,y1,zr in boxes:
    for co,no in ((V((x0,0,0)),V((1,0,0))),(V((x1,0,0)),V((1,0,0))),(V((0,y0,0)),V((0,1,0))),(V((0,y1,0)),V((0,1,0)))):
        fs=[f for f in bm.faces if any(x0-.03<v.co.x<x1+.03 and y0-.03<v.co.y<y1+.03 and v.co.z>ZC-.02 for v in f.verts)]
        geom=set(fs)
        for f in fs: geom.update(f.edges); geom.update(f.verts)
        bmesh.ops.bisect_plane(bm,geom=list(geom),dist=1e-7,plane_co=co,plane_no=no)
    kill=[]
    for f in bm.faces:
        p=f.calc_center_median()
        if x0<p.x<x1 and y0<p.y<y1 and p.z>ZC: kill.append(f)
    removed+=len(kill); bmesh.ops.delete(bm,geom=kill,context='FACES')
bm.to_mesh(me0); bm.free(); me0.update(); print('roof faces removed',removed,flush=True)
voids=[]
def box(n,m,x0,x1,y0,y1,z0,z1,open_top=False,bev=0):
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1,matrix=MT.Translation(((x0+x1)/2,(y0+y1)/2,(z0+z1)/2))@MT.Diagonal((x1-x0,y1-y0,z1-z0,1)))
    if open_top: bmesh.ops.delete(bm,geom=[f for f in bm.faces if f.normal.z>.5],context='FACES')
    q=add(n,bm,m)
    if bev: b=q.modifiers.new('b','BEVEL'); b.width=bev; b.segments=2; b.limit_method='ANGLE'
    return q
T=E('FT','.014')
for x0,x1,y0,y1,zr in boxes:
    hs=sorted(top(x0-T+(x1-x0+2*T)*i/14,yy) for i in range(15) for yy in(y0-T,y1+T)); zt=hs[int(len(hs)*E('FP','.4'))]+.004; zf=zt-E('FD','.07')
    voids.append(box('void',M3,x0-.001,x1+.001,y0-.001,y1+.001,zt-E('VD','.1'),zt-.003,True))
    for a in((x0-T,x1+T,y0-T,y0,zf,zt),(x0-T,x1+T,y1,y1+T,zf,zt),(x0-T,x0,y0,y1,zf,zt),(x1,x1+T,y0,y1,zf,zt)): parts.append(box('frame',M4,*a,bev=.003))
    print('pit frame top',round(zt,3),flush=True)
a=wear.bake(parts,o,'domes'); wear.join([a]+voids,o)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.gltf(filepath=dst,export_format='GLB'); print('SAVED',dst,flush=True)
