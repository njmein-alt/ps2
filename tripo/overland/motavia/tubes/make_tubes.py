import bpy, bmesh, math, sys
out = sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True)
R = 0.16; ZC = R + 0.02; RB = R * 1.18   # tube radius, centre height, band radius
def srgb(r,g,b): return tuple((c/255)**2.2 for c in (r,g,b)) + (1,)
def mat(n, col, rough, metal):
    m = bpy.data.materials.new(n); m.use_nodes = True
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = srgb(*col); p.inputs["Roughness"].default_value = rough; p.inputs["Metallic"].default_value = metal
    return m
TUBE = mat("tube", (120, 196, 200), 0.4, 0.3)
BAND = mat("band", (40, 70, 78), 0.4, 0.8)
SUP = mat("support", (60, 80, 88), 0.5, 0.6)
def cyl(r, depth, loc, rot, m, v=48):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=depth, location=loc, rotation=rot, vertices=v)
    o = bpy.context.active_object; o.data.materials.append(m); bpy.ops.object.shade_smooth(); return o
def arm(d):  # straight half from centre to edge, direction d in (+x,-x,+y,-y)
    dx, dy = d; rot = (0, math.pi/2, 0) if dx else (math.pi/2, 0, 0)
    parts = [cyl(R, 0.5, (dx*0.25, dy*0.25, ZC), rot, TUBE)]
    parts.append(cyl(RB, 0.04, (dx*0.48, dy*0.48, ZC), rot, BAND))   # joint flange at the edge
    return parts
def support(x, y):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, ZC/2 - 0.005))
    o = bpy.context.active_object; o.scale = (0.08, 0.22, ZC - 0.01); o.data.materials.append(SUP); return [o]
def elbow():
    # quarter torus from +x edge to +y edge, centred on corner (0.5,0.5)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.5, minor_radius=R, major_segments=96, minor_segments=32,
                                     location=(0.5, 0.5, ZC))
    t = bpy.context.active_object
    bm = bmesh.new(); bm.from_mesh(t.data)
    dead = [v for v in bm.verts if not (v.co.x <= 0.0001 and v.co.y <= 0.0001)]
    bmesh.ops.delete(bm, geom=dead, context="VERTS"); bm.to_mesh(t.data); bm.free()
    t.data.materials.append(TUBE); bpy.ops.object.shade_smooth()
    rot_x = (0, math.pi/2, 0); rot_y = (math.pi/2, 0, 0)
    return [t, cyl(RB, 0.04, (0.48, 0, ZC), rot_x, BAND), cyl(RB, 0.04, (0, 0.48, ZC), rot_y, BAND)]
def hub():
    bpy.ops.mesh.primitive_uv_sphere_add(radius=R*1.02, location=(0, 0, ZC), segments=48, ring_count=24)
    o = bpy.context.active_object; o.data.materials.append(TUBE); bpy.ops.object.shade_smooth()
    return [o, cyl(RB*1.05, 0.14, (0,0,ZC), (0,0,0), BAND)]
def export(name, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join(); objs[0].name = name
    bpy.context.scene.cursor.location = (0, 0, 0); bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.export_scene.gltf(filepath=f"{out}/{name}.glb", export_format="GLB", use_selection=True)
    bpy.ops.object.delete()
export("tube_straight", arm((1,0)) + arm((-1,0)) + support(0.3, 0) + support(-0.3, 0))
export("tube_elbow", elbow() + support(0.35, 0) + support(0, 0.35))
export("tube_tee", arm((1,0)) + arm((-1,0)) + arm((0,1)) + hub() + support(0,0))
export("tube_cross", arm((1,0)) + arm((-1,0)) + arm((0,1)) + arm((0,-1)) + hub() + support(0,0))
export("tube_end", arm((1,0)) + [cyl(R*1.1, 0.06, (0.0, 0, ZC), (0, math.pi/2, 0), BAND)] + support(0.25, 0))
print("DONE")
