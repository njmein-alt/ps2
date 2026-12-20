# blender -b -P roof.py -- <red|blue> in.glb out.glb   supply truck (front = +X): add the sprite's roof markings as thin plates
import bpy,bmesh,sys,os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import wear
from mathutils import Vector as V, Matrix as MT
col,src,dst=sys.argv[-3:]; assert not os.path.exists(dst),'exists'; R=col=='red'
E=lambda k,d: float(os.environ.get(k,d))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o=[x for x in bpy.data.objects if x.type=='MESH'][0]; bpy.context.view_layer.update()
c=[o.matrix_world@V(b) for b in o.bound_box]; lo=V([min(v[i] for v in c) for i in range(3)]); hi=V([max(v[i] for v in c) for i in range(3)]); L=hi-lo
dg=bpy.context.evaluated_depsgraph_get(); mi=o.matrix_world.inverted()
def top(x,y):
    h,p,n,i=o.ray_cast(mi@V((x,y,hi.z+1)),mi.to_3x3()@V((0,0,-1)),depsgraph=dg); return (o.matrix_world@p).z if h else lo.z
# roof rectangle (fractions of the bounding box, measured from the top view)
X0=lo.x+E('RX0','.055')*L.x; X1=lo.x+E('RX1','.62')*L.x; YC=(lo.y+hi.y)/2; HW=E('RHW','.43')*L.y
import statistics
zr=statistics.median([top(X0+(X1-X0)*(i+.5)/12,YC+HW*(j/4-.875+ .0)) for i in range(12) for j in range(8)]); print('roof',round(X0,3),round(X1,3),'half width',round(HW,3),'height',round(zr,3),flush=True)
def mat(n,c,r=.6): return wear.paint(n,c,dark=n in('black','groove','rim'))
M=dict(olive=mat('olive',(.12,.13,.04)),tan=mat('tan',(.36,.35,.2)),black=mat('black',(.006,.006,.006),.9),yel=mat('yel',(1,.72,0)),
       acc=mat('acc',(0,.02,.9) if R else (.9,.02,.02)),strip=mat('strip',(1,.22,0) if R else (0,.3,1)),rim=mat('rim',(.05,.05,.03)))
def plate(k,u0,u1,v0,v1,lift,bev=.004):
    # u: 0 rear .. 1 front along the roof; v: -1..1 across (fraction of half width); lift: height above the roof
    x0=X0+(X1-X0)*u0; x1=X0+(X1-X0)*u1; y0=YC+HW*v0; y1=YC+HW*v1; z1=zr+lift; z0=zr-.03
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1,matrix=MT.Translation(((x0+x1)/2,(y0+y1)/2,(z0+z1)/2))@MT.Diagonal((x1-x0,y1-y0,z1-z0,1)))
    me=bpy.data.meshes.new(k); bm.to_mesh(me); bm.free(); q=bpy.data.objects.new(k,me); bpy.context.scene.collection.objects.link(q); me.materials.append(M[k])
    b=q.modifiers.new('b','BEVEL'); b.width=bev; b.segments=2; b.limit_method='ANGLE'
H=E('H','.012')
M.update(steel=mat('steel',(.42,.43,.42),.45),dkteam=mat('dkteam',(.22,.0,.0) if R else (0,0,.22)),team=mat('team',(.75,.02,.02) if R else (.02,.05,.8)),groove=mat('groove',(.035,.04,.015),.9),hatch=mat('hatch',(.5,.5,.47),.5),tand=mat('tand',(.2,.19,.1)))
def xy(u,v): return X0+(X1-X0)*u, YC+HW*v
def bolt(u,v,lift,r=.007):
    x,y=xy(u,v); bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=10,radius1=r,radius2=r*.8,depth=.008,matrix=MT.Translation((x,y,zr+lift+.003)))
    me=bpy.data.meshes.new('bolt'); bm.to_mesh(me); bm.free(); q=bpy.data.objects.new('bolt',me); bpy.context.scene.collection.objects.link(q); me.materials.append(M['steel'])
def bolts(u0,u1,v0,v1,lift,n=2,m=2,inset=.025):
    du=inset; dv=inset*(X1-X0)/HW
    for i in range(n):
        for j in range(m):
            if 0<i<n-1 and 0<j<m-1: continue
            bolt(u0+du+(u1-u0-2*du)*i/(n-1),v0+dv+(v1-v0-2*dv)*j/(m-1),lift)
# olive rear deck with seams, bolts and the two hatches it covers
plate('olive',0,.36,-1,1,H); bolts(0,.36,-1,1,H,4,7,.02)
for v in(-.36,.36): plate('groove',.075,.36,v-.012,v+.012,H+.0015,.001)
plate('groove',.2,.212,-1,-.36,H+.0015,.001); plate('groove',.2,.212,.36,1,H+.0015,.001)
for s in(1,-1):
    a,b=sorted((s*.5,s*.8)); plate('rim',.225,.335,a,b,H+.004,.003); plate('hatch',.24,.32,a+.04,b-.04,H+.008,.003); plate('steel',.27,.29,(a+b)/2-.07,(a+b)/2+.07,H+.012,.002)
# dark team-colour rear edge and the two posts sticking out behind
plate('dkteam',0,.07,-.85,.85,H+.005); bolts(0,.07,-.85,.85,H+.005,2,6,.012)
for s in(1,-1):
    x0=X0-E('POST','.075')*(X1-X0); y=YC+HW*s*.2
    for k,(w,z1,z0,xa) in enumerate(((.04,zr-.01,zr-.06,x0),(.055,zr+.0,zr-.07,X0-.012))):
        bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1,matrix=MT.Translation(((xa+X0+.02)/2,y,(z0+z1)/2))@MT.Diagonal((X0+.02-xa,HW*w*2,z1-z0,1)))
        me=bpy.data.meshes.new('post'); bm.to_mesh(me); bm.free(); q=bpy.data.objects.new('post',me); bpy.context.scene.collection.objects.link(q); me.materials.append(M['team' if k==0 else 'dkteam']); bv=q.modifiers.new('b','BEVEL'); bv.width=.004; bv.segments=2
for s in(1,-1):
    a,b=sorted((s*.86,s*1)); plate('strip',.36,1,a,b,H)                 # team-colour side strips, with bolts
    for i in range(6): bolt(.4+i*.11,(a+b)/2,H,.006)
    a,b=sorted((s*.42,s*.82)); plate('rim',.41,.64,a,b,H+.004); plate('acc',.43,.62,a+.03,b-.03,H+.009); bolts(.41,.64,a,b,H+.004,2,2,.008)   # big square
    a,b=sorted((s*.6,s*.86)); plate('yel',.86,.93,a,b,H)               # yellow bar on the white front part, clear of the lamps
# tan centre panel: frame, two halves, bolts, two black slots with frames
plate('tand',.09,.77,-.38,.38,H+.004); plate('tan',.1,.76,-.36,.36,H+.007); plate('tand',.425,.435,-.36,.36,H+.0085,.001); bolts(.1,.76,-.36,.36,H+.007,5,2,.018)
for u in(.29,.5): plate('tand',u-.012,u+.082,-.29,.29,H+.009,.002); plate('black',u,u+.07,-.26,.26,H+.0105,.002)
a=wear.bake([q for q in bpy.data.objects if q.type=='MESH' and q is not o],o,'roof'); wear.join([a],o)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.gltf(filepath=dst,export_format='GLB'); print('SAVED',dst,flush=True)
