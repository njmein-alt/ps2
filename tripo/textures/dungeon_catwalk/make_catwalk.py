# Blender: pipe catwalk block (1 x 1 unit = one 32 px map block), X along the pipe, Y across, Z up.
# Usage: blender -b -P make_catwalk.py -- <tile dir> <out dir>
import bpy, bmesh, sys, os, glob, math
argv = sys.argv[sys.argv.index('--')+1:]; TD, OUT = argv[0], argv[1]; os.makedirs(OUT, exist_ok=True)

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def box(name, x0, x1, y0, y1, z0, z1, bev=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.object; o.name = name
    o.scale = ((x1-x0), (y1-y0), (z1-z0)); o.location = ((x0+x1)/2, -(y0+y1)/2, (z0+z1)/2)
    bpy.ops.object.transform_apply(scale=True)
    if bev:
        m = o.modifiers.new('b', 'BEVEL'); m.width = bev; m.segments = 3
        bpy.ops.object.modifier_apply(modifier='b')
    return o

def cyl(name, x0, x1, yc, zc, r, seg=32):
    bpy.ops.mesh.primitive_cylinder_add(vertices=seg, radius=r, depth=x1-x0, location=((x0+x1)/2, -yc, zc), rotation=(0, math.pi/2, 0))
    o = bpy.context.object; o.name = name
    bpy.ops.object.transform_apply(rotation=True)
    return o

def top_uv(o):
    """Project UVs straight down, so every face shows the tile pixel above it."""
    me = o.data
    if not me.uv_layers: me.uv_layers.new()
    uv = me.uv_layers.active.data
    for poly in me.polygons:
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            w = o.matrix_world @ v
            uv[li].uv = (min(max(w.x, 0.002), 0.998), 1 - min(max(-w.y, 0.002), 0.998))

def build(tile):
    clear()
    img = bpy.data.images.load(tile)
    mat = bpy.data.materials.new('catwalk'); mat.use_nodes = True
    nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img; tex.interpolation = 'Closest' if False else 'Linear'
    tex.extension = 'EXTEND'
    nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    bsdf.inputs['Metallic'].default_value = 0.5; bsdf.inputs['Roughness'].default_value = 0.45
    glow = bpy.data.materials.new('light'); glow.use_nodes = True
    gb = glow.node_tree.nodes['Principled BSDF']
    gb.inputs['Base Color'].default_value = (0.35, 1.0, 0.45, 1)
    gb.inputs['Emission Color'].default_value = (0.35, 1.0, 0.45, 1); gb.inputs['Emission Strength'].default_value = 3.0

    parts = []
    parts.append(box('base', 0, 1, 0, 1, -0.04, 0))                               # dark floor under the catwalk (hide for a void)
    parts.append(box('conduit', 0.285, 0.965, 0.075, 0.345, 0, 0.22, bev=0.025))   # the long housing
    parts.append(cyl('core', 0.0, 0.29, 0.21, 0.11, 0.095))                          # pipe between housings
    for i, (a, b) in enumerate([(0.0, 0.07), (0.095, 0.155), (0.185, 0.265), (0.97, 1.0)]):
        parts.append(cyl(f'ring{i}', a, b, 0.21, 0.11, 0.125))                       # coupling rings
    parts.append(box('rail', 0.0, 1.0, 0.755, 0.83, 0, 0.06, bev=0.01))            # thin rail
    for o in parts:
        o.data.materials.append(mat); top_uv(o)
    lights = [box(f'light{i}', a, b, 0.265, 0.31, 0.22, 0.232) for i, (a, b) in enumerate([(0.53, 0.6), (0.65, 0.72)])]
    for o in lights: o.data.materials.append(glow)
    for o in bpy.context.scene.objects: o.select_set(o.name != 'base')
    bpy.context.view_layer.objects.active = bpy.data.objects['conduit']
    bpy.ops.object.join()
    bpy.context.object.name = 'catwalk'
    bpy.ops.object.shade_auto_smooth() if hasattr(bpy.ops.object, 'shade_auto_smooth') else None

for tile in sorted(glob.glob(os.path.join(TD, 'pipe_catwalk__*.png'))):
    name = os.path.basename(tile)[:-4]
    build(tile)
    out = os.path.join(OUT, name + '.glb')
    bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', export_image_format='AUTO')
    print('wrote', out)
