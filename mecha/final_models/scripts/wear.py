# painted-wear materials for add-on parts, baked into one texture (models are about 1 unit long)
import bpy,os
E=lambda k,d: float(os.environ.get(k,d))
def paint(name,c,dark=False):
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; N=t.nodes.new; L=t.links.new; b=t.nodes['Principled BSDF']; c=list(c)[:3]; g=N('ShaderNodeNewGeometry')
    def math(op,x,y=None):
        q=N('ShaderNodeMath'); q.operation=op
        for i,v in enumerate((x,y)):
            if v is None: continue
            if isinstance(v,(int,float)): q.inputs[i].default_value=v
            else: L(v,q.inputs[i])
        return q.outputs[0]
    def rng(x,a0,a1,b0=0,b1=1):
        q=N('ShaderNodeMapRange'); L(x,q.inputs[0]); q.inputs[1].default_value=a0; q.inputs[2].default_value=a1; q.inputs[3].default_value=b0; q.inputs[4].default_value=b1; return q.outputs[0]
    def noise(sc,det,rot=None,scl=None):
        q=N('ShaderNodeTexNoise'); q.inputs['Scale'].default_value=sc; q.inputs['Detail'].default_value=det
        if rot: mp=N('ShaderNodeMapping'); mp.inputs['Rotation'].default_value=rot; mp.inputs['Scale'].default_value=scl; L(g.outputs['Position'],mp.inputs[0]); L(mp.outputs[0],q.inputs['Vector'])
        else: L(g.outputs['Position'],q.inputs['Vector'])
        return q.outputs[0]
    ao=N('ShaderNodeAmbientOcclusion'); ao.inputs['Distance'].default_value=E('AOD','.05'); ao.samples=16
    rp=N('ShaderNodeValToRGB'); rp.color_ramp.elements[0].position=.3; rp.color_ramp.elements[1].position=.95; rp.color_ramp.elements[0].color=[x*.12 for x in c]+[1]; rp.color_ramp.elements[1].color=c+[1]; L(ao.outputs['AO'],rp.inputs[0])
    # hand-painted look: broad light/dark patches and fine mottling
    var=math('MULTIPLY',rng(noise(E('PV','9'),3),.3,.7,.72,1.12),rng(noise(E('PF','70'),2),.3,.7,.9,1.06))
    pm=N('ShaderNodeMix'); pm.data_type='RGBA'; pm.blend_type='MULTIPLY'; pm.inputs[0].default_value=1; L(rp.outputs[0],pm.inputs[6]); L(var,pm.inputs[7])
    # sharp wear: chipped paint along edges and thin scratches, bare metal colour
    bv=N('ShaderNodeBevel'); bv.samples=4; bv.inputs['Radius'].default_value=E('WR','.006'); d=N('ShaderNodeVectorMath'); d.operation='DOT_PRODUCT'; L(bv.outputs[0],d.inputs[0]); L(g.outputs['Normal'],d.inputs[1])
    edge=rng(d.outputs['Value'],.998,.93,0,.62); CS=E('CS','150'); SS=E('SS','300')
    chip=rng(math('ADD',edge,math('MULTIPLY',math('SUBTRACT',noise(CS,4),.5),1.3)),.5,.53)
    s1=math('MULTIPLY',rng(math('ABSOLUTE',math('SUBTRACT',noise(1,2,(.9,.5,.3),(SS,SS,SS/40)),.5)),.012,.008),rng(noise(CS/9,2),.56,.6))
    s2=math('MULTIPLY',rng(math('ABSOLUTE',math('SUBTRACT',noise(1,2,(-.6,1.2,.8),(SS,SS/40,SS)),.47)),.012,.008),rng(noise(CS/7,2,(1,2,3),(1,1,1)),.58,.62))
    w=math('MULTIPLY',math('MAXIMUM',chip,math('MULTIPLY',math('MAXIMUM',s1,s2),.85)),.25 if dark else 1)
    mx=N('ShaderNodeMix'); mx.data_type='RGBA'; L(w,mx.inputs[0]); L(pm.outputs[2],mx.inputs[6]); mx.inputs[7].default_value=[min(1,x*.35+.5) for x in c]+[1]; L(mx.outputs[2],b.inputs['Base Color'])
    b.inputs['Roughness'].default_value=.65; b.inputs['Metallic'].default_value=0; return m
def plain(name,c,r=.7,two_sided=False):
    m=bpy.data.materials.new(name); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=tuple(c)[:3]+(1,); b.inputs['Roughness'].default_value=r; b.inputs['Metallic'].default_value=0; m.use_backface_culling=not two_sided; return m
def bake(objs,base,name='addon'):
    size=int(E('BAKE','2048')); sc=bpy.context.scene; bpy.ops.object.select_all(action='DESELECT')
    for q in objs: q.select_set(True)
    bpy.context.view_layer.objects.active=objs[0]; bpy.ops.object.convert(target='MESH'); bpy.ops.object.join(); a=bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.004); bpy.ops.object.mode_set(mode='OBJECT')
    img=bpy.data.images.new(name,size,size)
    for m in a.data.materials: n=m.node_tree.nodes.new('ShaderNodeTexImage'); n.image=img; m.node_tree.nodes.active=n
    sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=int(E('BSAMP','24')); sc.cycles.use_denoising=False; sc.render.bake.margin=8
    bpy.ops.object.bake(type='DIFFUSE',pass_filter={'COLOR'}); img.pack(); print('BAKED',name,size,flush=True)
    m=bpy.data.materials.new(name); m.use_nodes=True; t=m.node_tree; b=t.nodes['Principled BSDF']; n=t.nodes.new('ShaderNodeTexImage'); n.image=img; t.links.new(n.outputs[0],b.inputs['Base Color']); b.inputs['Roughness'].default_value=.65; b.inputs['Metallic'].default_value=0
    a.data.materials.clear(); a.data.materials.append(m)
    for p in a.data.polygons: p.material_index=0
    a.data.uv_layers[0].name=base.data.uv_layers[0].name; return a
def join(parts,base):
    bpy.ops.object.select_all(action='DESELECT')
    for q in parts: q.select_set(True)
    base.select_set(True); bpy.context.view_layer.objects.active=base; bpy.ops.object.join()
