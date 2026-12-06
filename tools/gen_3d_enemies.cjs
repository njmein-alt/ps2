// gen_3d_enemies.cjs - phone-sized copies of the enemy models (tripo/enemies) for the 3D mode's fights.
//
// tripo/enemies/models (HD-view colours, with the Gen 2 graphics) and models-original (the Mega Drive
// sprites' colours, with the original graphics) hold 33 models: 12 shapes made by Tripo (a, a2, b, c,
// c2, f2, f3, i2, m, s2, p2, p3), the rest the same shapes in other colours (same geometry and UVs).
// This writes, into unity/Assets/PhantasyStar2/Resources/Ps23D:
//   e_SHAPE.glb   each shape cut down to TRIANGLES triangles (the twins use their shape's)
// and into <work folder>: e_ID_c.jpg|png (HD colours), e_ID_o.jpg|png (original colours), for
// every enemy, and e_SHAPE_n.jpg|png (the shape's normal map), at full size, which
// tools/gen_3d_textures.py then resizes into the same Resources folder.
//
//   set NODE_PATH=<gt>\node_modules && node tools/gen_3d_enemies.cjs <repo root> <work folder> [only]
const path = require('path');
const fs = require('fs');
const { NodeIO } = require('@gltf-transform/core');
const { ALL_EXTENSIONS } = require('@gltf-transform/extensions');
const { weld, simplify, prune, dequantize } = require('@gltf-transform/functions');
const { MeshoptDecoder, MeshoptSimplifier } = require('meshoptimizer');

const root = path.resolve(process.argv[2]);
const work = path.resolve(process.argv[3]);
const only = process.argv[4];
const TRIANGLES = 7000;
const SHAPES = ['a', 'a2', 'b', 'c', 'c2', 'f2', 'f3', 'i2', 'm', 's2', 'p2', 'p3'];
const src = path.join(root, 'tripo', 'enemies');
const out = path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps23D');
fs.mkdirSync(out, { recursive: true });
fs.mkdirSync(work, { recursive: true });

function triangles(doc) {
    let n = 0;
    for (const m of doc.getRoot().listMeshes())
        for (const p of m.listPrimitives()) n += (p.getIndices() ? p.getIndices().getCount() : p.getAttribute('POSITION').getCount()) / 3;
    return n;
}

(async () => {
    await MeshoptDecoder.ready;
    await MeshoptSimplifier.ready;
    const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ 'meshopt.decoder': MeshoptDecoder });
    const ids = fs.readdirSync(path.join(src, 'models')).filter(f => f.endsWith('.glb')).map(f => f.slice(0, -4)).sort();
    for (const id of ids) {
        if (only && id !== only) continue;
        for (const [suffix, folder] of [['c', 'models'], ['o', 'models-original']]) {
            const doc = await io.read(path.join(src, folder, id + '.glb'));
            const shape = SHAPES.includes(id);
            for (const mat of doc.getRoot().listMaterials()) {
                const tex = mat.getBaseColorTexture();
                if (tex) fs.writeFileSync(path.join(work, `e_${id}_${suffix}.${tex.getMimeType() === 'image/png' ? 'png' : 'jpg'}`), Buffer.from(tex.getImage()));
                const nt = mat.getNormalTexture();
                if (nt && shape && suffix === 'c') fs.writeFileSync(path.join(work, `e_${id}_n.${nt.getMimeType() === 'image/png' ? 'png' : 'jpg'}`), Buffer.from(nt.getImage()));
                mat.setBaseColorTexture(null).setNormalTexture(null).setMetallicRoughnessTexture(null)
                   .setOcclusionTexture(null).setEmissiveTexture(null);
            }
            if (!shape || suffix !== 'c') { console.log(`${id} ${suffix}: texture`); continue; }
            await doc.transform(dequantize());
            const before = triangles(doc);
            await doc.transform(weld(), simplify({ simplifier: MeshoptSimplifier, ratio: TRIANGLES / before, error: 0.02 }));
            if (triangles(doc) > TRIANGLES * 1.3)
                await doc.transform(simplify({ simplifier: MeshoptSimplifier, ratio: TRIANGLES / triangles(doc), error: 0.2, lockBorder: false }));
            await doc.transform(prune({ keepAttributes: true }));
            for (const e of doc.getRoot().listExtensionsUsed())
                if (/meshopt|quantization/.test(e.extensionName)) e.dispose();
            doc.getRoot().listBuffers().slice(1).forEach(b => b.dispose());
            const buf = doc.getRoot().listBuffers()[0];
            doc.getRoot().listAccessors().forEach(a => a.setBuffer(buf));
            await io.write(path.join(out, `e_${id}.glb`), doc);
            console.log(`${id}: ${before} -> ${triangles(doc)} triangles, ${(fs.statSync(path.join(out, `e_${id}.glb`)).size / 1024).toFixed(0)} KB`);
        }
    }
})();
