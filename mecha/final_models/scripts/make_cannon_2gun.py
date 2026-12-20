# blender -b -P twogun.py -- in.glb out.glb   cannon turret (front = +X): cut off the lower pair of barrels and close the cut, leaving two guns
import bpy,bmesh,sys,os
src,dst=sys.argv[-2:]; assert not os.path.exists(dst),'exists'
E=lambda k,d: float(os.environ.get(k,d)); XF=E('XF','.52'); ZF=E('ZF','.603')
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=src)
o=[x for x in bpy.data.objects if x.type=='MESH'][0]; me=o.data
bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-6); uv=bm.loops.layers.uv.active
lo=[min(v.co[i] for v in bm.verts) for i in range(3)]; hi=[max(v.co[i] for v in bm.verts) for i in range(3)]; F=lambda v,i:(v.co[i]-lo[i])/(hi[i]-lo[i])
b0=len([e for e in bm.edges if e.is_boundary])
inm=lambda v: F(v,0)>XF and .35<F(v,2)<ZF and abs(F(v,1)-.5)<.2
kill=[f for f in bm.faces if all(inm(v) for v in f.verts)]; n0=len(bm.faces); bmesh.ops.delete(bm,geom=kill,context='FACES')
be=[e for e in bm.edges if e.is_boundary and all(F(v,0)>XF-.05 and .3<F(v,2)<ZF+.05 and abs(F(v,1)-.5)<.25 for v in e.verts)]
r=bmesh.ops.holes_fill(bm,edges=be,sides=0); new=set(r['faces'])
cm=bpy.data.materials.new('cap'); cm.use_nodes=True; cb=cm.node_tree.nodes['Principled BSDF']; cb.inputs['Base Color'].default_value=((.3,.3,.31,1) if 'blue' in os.path.basename(src) else (.2,.18,.15,1)); cb.inputs['Roughness'].default_value=.7; cb.inputs['Metallic'].default_value=0; me.materials.append(cm); ci=len(me.materials)-1
for f in new:
    f.smooth=False; f.material_index=ci
    s=[x for l in f.loops for x in l.vert.link_loops if x.face not in new]
    if s:
        for l in f.loops: l[uv].uv=s[0][uv].uv
bmesh.ops.triangulate(bm,faces=list(new)); b1=len([e for e in bm.edges if e.is_boundary])
print('faces',n0,'removed',len(kill),'cap faces',len(new),'open edges before',b0,'after',b1,flush=True)
bm.to_mesh(me); bm.free()
bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.gltf(filepath=dst,export_format='GLB'); print('SAVED',dst,flush=True)
