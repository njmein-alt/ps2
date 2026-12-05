# Blender: big-pipe blocks (set 5 blocks 73/74) and Skure hatch plates (set 1 blocks 17, 24-27).
# 1 x 1 unit = one 32 px map block, origin at the block corner, X right, -Y down the map, Z up.
# Pipe layout is read from the tile itself: bright runs across the pipes become cylinders,
# dark dips along them become coupling rings. Hatches are a height field: red frame high,
# grey plate by brightness. Every face shows the tile pixel above it (top projection).
# Usage: blender -b -P make_pipes_hatches.py -- <tile dir> <out dir>
import bpy, sys, os, glob, math
import numpy as np
argv = sys.argv[sys.argv.index('--')+1:]; TD, OUT = argv[0], argv[1]; os.makedirs(OUT, exist_ok=True)

def clear(): bpy.ops.wm.read_factory_settings(use_empty=True)

def material(path, metal=0.6, rough=0.4):
    img = bpy.data.images.load(path)
    m = bpy.data.materials.new('tile'); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img; t.extension = 'EXTEND'
    nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    return m, img

def pixels(img):
    w, h = img.size
    a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1, :, :3]  # row 0 = top
    return a

def top_uv(o):
    me = o.data
    if not me.uv_layers: me.uv_layers.new()
    uv = me.uv_layers.active.data
    for p in me.polygons:
        for li in p.loop_indices:
            w = o.matrix_world @ me.vertices[me.loops[li].vertex_index].co
            uv[li].uv = (min(max(w.x, 0.002), 0.998), 1 - min(max(-w.y, 0.002), 0.998))

def cyl(r, c, z, a0, a1, along_x):
    L = a1 - a0; m = (a0 + a1) / 2
    if along_x:
        bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=r, depth=L, location=(m, -c, z), rotation=(0, math.pi/2, 0))
    else:
        bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=r, depth=L, location=(c, -m, z), rotation=(math.pi/2, 0, 0))
    o = bpy.context.object; bpy.ops.object.transform_apply(rotation=True); return o

def plate(z0=-0.04):
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0.5, -0.5, z0/2)); o = bpy.context.object
    o.scale = (1, 1, -z0); bpy.ops.object.transform_apply(scale=True); o.name = 'base'; return o

def runs(p, thr):
    """bright runs (pipes) in a 0..255 profile, as (start, end) fractions"""
    on = p > thr; out = []; i = 0; n = len(p)
    while i < n:
        if on[i]:
            j = i
            while j < n and on[j]: j += 1
            if j - i >= 6: out.append((i / n, j / n))
            i = j
        else: i += 1
    return out

def pipes(path):
    clear(); mat, img = material(path)
    a = pixels(img).mean(2) * 255
    along_x = a.std(0).mean() > a.std(1).mean()     # pipes along X: brightness changes down the tile, not across
    across = a.mean(1) if along_x else a.mean(0)    # profile across the pipes
    along = a.mean(0) if along_x else a.mean(1)     # profile along them
    parts = [plate()]
    for s, e in runs(across, 30):
        r = (e - s) / 2; c = (s + e) / 2; z = r
        parts.append(cyl(r, c, z, 0, 1, along_x))
        dips = [k / len(along) for k in range(len(along)) if along[k] < np.median(along) - 6]
        groups = []
        for d in dips:
            if groups and d - groups[-1][-1] < 0.03: groups[-1].append(d)
            else: groups.append([d])
        for g in groups:
            g0, g1 = min(g) - 0.01, max(g) + 0.02
            parts.append(cyl(r * 1.12, c, z, max(g0, 0), min(g1, 1), along_x))
    for o in parts: o.data.materials.append(mat); top_uv(o)
    for o in bpy.context.scene.objects: o.select_set(o.name != 'base')
    bpy.context.view_layer.objects.active = parts[1]; bpy.ops.object.join(); bpy.context.object.name = 'pipes'
    bpy.ops.object.shade_smooth()

def hatch(path, N=96):
    clear(); mat, img = material(path, metal=0.7, rough=0.35)
    a = pixels(img); h0 = a.shape[0]
    idx = (np.arange(N) * h0 / N).astype(int)
    s = a[idx][:, idx]
    red = (s[..., 0] - s[..., 1]) > 0.25
    lum = s.mean(2)
    H = np.where(red, 0.07, 0.015 + 0.035 * np.round(np.clip(lum, 0, 1) * 4) / 4)  # 5 grey steps keep the mesh small
    verts, faces = [], []
    # one raised square column per cell, so steps stay sharp like the pixel art
    for y in range(N):
        for x in range(N):
            z = float(H[y, x]); x0, x1, y0, y1 = x / N, (x + 1) / N, y / N, (y + 1) / N
            b = len(verts)
            verts += [(x0, -y0, z), (x1, -y0, z), (x1, -y1, z), (x0, -y1, z)]
            faces.append((b, b + 3, b + 2, b + 1))
            for nx, ny, e0, e1 in ((x + 1, y, 1, 2), (x, y + 1, 2, 3)):
                if nx < N and ny < N:
                    z2 = float(H[ny, nx])
                    if abs(z2 - z) > 1e-4:
                        p0, p1 = verts[b + e0], verts[b + e1]
                        c = len(verts)
                        verts += [p0, p1, (p1[0], p1[1], z2), (p0[0], p0[1], z2)]
                        faces.append((c, c + 1, c + 2, c + 3) if z > z2 else (c, c + 3, c + 2, c + 1))
    me = bpy.data.meshes.new('hatch'); me.from_pydata(verts, [], faces); me.update()
    o = bpy.data.objects.new('hatch', me); bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.mesh.dissolve_limited(angle_limit=0.01); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
    o.data.materials.append(mat); top_uv(o)
    b = plate(); b.data.materials.append(mat); top_uv(b)

for path in sorted(glob.glob(os.path.join(TD, '*.png'))):
    n = os.path.basename(path)[:-4]
    if n.startswith('s5_b073') or n.startswith('s5_b074'): pipes(path)
    elif n.startswith('s1_'): hatch(path)
    else: continue
    out = os.path.join(OUT, n + '.glb')
    bpy.ops.export_scene.gltf(filepath=out, export_format='GLB')
    print('wrote', out)
