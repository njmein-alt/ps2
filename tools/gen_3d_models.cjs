// gen_3d_models.cjs - phone-sized copies of the Tripo models for the game's 3D mode.
//
// The Tripo models (tripo/buildings, assets/gen2/tripo/party) have about 900,000 triangles and
// 8K textures each. For every one this writes, into unity/Assets/PhantasyStar2/Resources/Ps23D:
//   NAME.glb     the shape alone, cut down to TRIANGLES triangles (party: with its skeleton and
//                the walk and slash animations from anim/*.glb, matched to the bones by name)
// and into <work folder> NAME_c.jpg|png, its colour texture at full size, and NAME_n.jpg|png, its
// normal map, which tools/gen_3d_textures.py then resizes into the same Resources folder.
// With the environment's NORMALS_ONLY=1 it only takes the normal maps out (the models stay).
//
// Needs the glTF Transform tool, which is not kept in the repo:
//   mkdir gt && cd gt && npm init -y && npm install @gltf-transform/cli
//   set NODE_PATH=<gt>\node_modules && node tools/gen_3d_models.cjs <repo root> <work folder> [only]
const path = require('path');
const fs = require('fs');
const { NodeIO } = require('@gltf-transform/core');
const { ALL_EXTENSIONS } = require('@gltf-transform/extensions');
const { weld, simplify, prune, dequantize, mergeDocuments, normals, compactPrimitive } = require('@gltf-transform/functions');
const { MeshoptDecoder, MeshoptSimplifier } = require('meshoptimizer');

const root = path.resolve(process.argv[2]);
const work = path.resolve(process.argv[3]);      // the full-size colour textures go here
const only = process.argv[4];
const normalsOnly = process.env.NORMALS_ONLY === '1';
const out = path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps23D');
fs.mkdirSync(out, { recursive: true });
fs.mkdirSync(work, { recursive: true });

const B = path.join(root, 'tripo', 'buildings', 'motavia');
const P = path.join(root, 'assets', 'gen2', 'tripo', 'party');
const O = path.join(root, 'tripo', 'overland', 'motavia');
const jobs = [
    ['b_red_shop', path.join(B, '01_red_shop', 'model.glb'), 12000],
    ['b_blue_shop', path.join(B, '02_blue_shop', 'model.glb'), 12000],
    ['b_blue_house', path.join(B, '03_blue_house', 'model.glb'), 12000],
    ['b_clinic', path.join(B, '04_clinic', 'model.glb'), 12000],
    ['b_twin_tower', path.join(B, '05_twin_tower', 'model.glb'), 14000],
    ['b_cone_tower', path.join(B, '06_cone_tower', 'model.glb'), 14000],
    ['b_ribbed_tower', path.join(B, '07_ribbed_tower', 'model.glb'), 12000],
    ['b_central_tower', path.join(B, '08_central_tower', 'model.glb'), 16000],
    ['b_unit', path.join(B, '09_unit', 'model.glb'), 12000],
    ['b_flower_pot', path.join(B, '10_flower_pot', 'model.glb'), 10000],
    ['b_gravestone', path.join(B, '11_gravestone', 'model.glb'), 2000],   // (four a block)
    ['o_mountain', path.join(O, '01_mountain', 'model.glb'), 6000],   // (the overworld's tubes are made in Ps2World3D)
    ['o_pines', path.join(O, '02_pines', 'model.glb'), 2500],
    ['o_dome', path.join(O, '03_dome', 'model.glb'), 3000],        // (63 on the overworld)
    ['o_engine', path.join(O, '04_machine_engine', 'model.glb'), 5000],
    ['o_rack', path.join(O, '05_machine_rack', 'model.glb'), 5000],
    ['o_vent', path.join(O, '06_machine_vent', 'model.glb'), 5000],
    ['o_pod', path.join(O, '07_machine_pod', 'model.glb'), 5000],
    ['o_turret', path.join(O, '08_machine_turret', 'model.glb'), 5000],
    ['o_console', path.join(O, '09_machine_console', 'model.glb'), 6000],
    // the walkway bridge, one a walkway block: the careful cut, which keeps the texture's seams
    // (the sloppy one tore the deck's texture apart)
    ['b_walkway', path.join(root, 'tripo', 'textures', 'walkway', 'walkway.glb'), 8000],
    // the dungeons' wall-block models (tripo/textures/wall_models/tripo), one a block
    ['w_statue_gold', path.join(root, 'tripo', 'textures', 'wall_models', 'tripo', 'statue_gold__Noah.glb'), 2500],
    ['w_statue_red', path.join(root, 'tripo', 'textures', 'wall_models', 'tripo', 'statue_red__Noah.glb'), 2500],
    ['w_console', path.join(root, 'tripo', 'textures', 'wall_models', 'tripo', 's5_b060_console_bank__Blue_Dam_Roron.glb'), 3000],
    ['w_tanks', path.join(root, 'tripo', 'textures', 'wall_models', 'tripo', 's5_b064_tanks__Blue_Dam_Roron.glb'), 3000],
    ['w_robot', path.join(root, 'tripo', 'textures', 'wall_models', 'tripo', 's5_b065_robot__Blue_Dam_Roron.glb'), 3000],
    ['w_units', path.join(root, 'tripo', 'textures', 'wall_models', 'tripo', 's5_b066_twin_units__Blue_Dam_Roron.glb'), 3000],
    ['s_weapon', path.join(B, 'signs', 'sign_weapon.glb'), 0],
    ['s_item', path.join(B, 'signs', 'sign_item.glb'), 0],
    ['s_armor', path.join(B, 'signs', 'sign_armor.glb'), 0],
];
fs.readdirSync(P).filter(d => /^\d\d_/.test(d)).sort().forEach((d, i) =>
    jobs.push([`p_${i}`, path.join(P, d, 'rigged.glb'), 10000, path.join(P, d, 'anim')]));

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
    for (const [name, file, want, anims] of jobs) {
        if (only && !name.startsWith(only)) continue;
        const doc = await io.read(file);
        const before = triangles(doc);
        // the colour texture out, every texture off the materials
        for (const mat of doc.getRoot().listMaterials()) {
            const tex = mat.getBaseColorTexture();
            if (tex) {
                const ext = tex.getMimeType() === 'image/png' ? 'png' : 'jpg';
                if (!normalsOnly) fs.writeFileSync(path.join(work, `${name}_c.${ext}`), Buffer.from(tex.getImage()));
            }
            const nt = mat.getNormalTexture();
            if (nt) fs.writeFileSync(path.join(work, `${name}_n.${nt.getMimeType() === 'image/png' ? 'png' : 'jpg'}`), Buffer.from(nt.getImage()));
            mat.setBaseColorTexture(null).setNormalTexture(null).setMetallicRoughnessTexture(null)
               .setOcclusionTexture(null).setEmissiveTexture(null);
        }
        if (normalsOnly) { console.log(name, 'normal map', fs.existsSync(path.join(work, name + '_n.png')) || fs.existsSync(path.join(work, name + '_n.jpg'))); continue; }
        await doc.transform(dequantize());
        if (want > 0 && before > want) {
            // the towers and the flower pot came through Blender, which split every corner by its
            // normal: the normals off first, so the corners join again and the shape can be cut down
            const split = /tower|flower|pines/.test(name);
            if (split)
                for (const m of doc.getRoot().listMeshes())
                    for (const p of m.listPrimitives()) p.setAttribute('NORMAL', null);
            if (/pines/.test(name)) {
                // the pine clump: thousands of needles, each cut apart by the texture's seams, which
                // the careful cut keeps (15,000 at best); the sloppy one ignores them
                await doc.transform(weld());
                for (const m of doc.getRoot().listMeshes())
                    for (const p of m.listPrimitives()) {
                        const pos = p.getAttribute('POSITION'), idx = p.getIndices();
                        const ii = new Uint32Array(idx.getArray());
                        const share = want / before;
                        const [out] = MeshoptSimplifier.simplifySloppy(ii, new Float32Array(pos.getArray()), 3, null, Math.floor(ii.length * share / 3) * 3, 0.3);
                        idx.setArray(new Uint32Array(out));
                        compactPrimitive(p);
                    }
            } else
                await doc.transform(weld(), simplify({ simplifier: MeshoptSimplifier, ratio: want / before, error: 0.02 }));
            if (split) await doc.transform(normals({ overwrite: true }));
        }
        // the animations: same bone names in their own files
        if (anims) {
            const byName = new Map();
            for (const n of doc.getRoot().listNodes()) byName.set(n.getName(), n);
            for (const clip of ['walk', 'slash']) {
                const f = path.join(anims, clip + '.glb');
                if (!fs.existsSync(f)) { console.log(`  ${name}: no ${clip}`); continue; }
                const src = await io.read(f);
                const scenesBefore = new Set(doc.getRoot().listScenes());
                const nodesBefore = new Set(doc.getRoot().listNodes());
                const animsBefore = new Set(doc.getRoot().listAnimations());
                mergeDocuments(doc, src);
                for (const a of doc.getRoot().listAnimations()) {
                    if (animsBefore.has(a)) continue;
                    a.setName(clip);
                    for (const ch of a.listChannels()) {
                        const t = ch.getTargetNode();
                        const mine = t && byName.get(t.getName());
                        if (!mine) { a.removeChannel(ch); ch.dispose(); continue; }
                        ch.setTargetNode(mine);
                        // the walk goes forward (along x) as it plays: kept on the spot, the game moves the figure
                        if (clip === 'walk' && t && t.getName() === 'Hips' && ch.getTargetPath() === 'translation') {
                            const o = ch.getSampler().getOutput(), v = [0, 0, 0];
                            const x0 = o.getElement(0, v)[0];
                            console.log(`  ${name}: walk covers ${(o.getElement(o.getCount() - 1, v)[0] - x0).toFixed(4)} in ${ch.getSampler().getInput().getScalar(o.getCount() - 1).toFixed(4)} s`);
                            for (let i = 0; i < o.getCount(); i++) { o.getElement(i, v); v[0] = x0; o.setElement(i, v); }
                        }
                    }
                }
                for (const s of doc.getRoot().listScenes()) if (!scenesBefore.has(s)) s.dispose();
                for (const n of doc.getRoot().listNodes()) if (!nodesBefore.has(n)) n.dispose();
            }
        }
        await doc.transform(prune({ keepAttributes: true }));    // the texture places stay, though no texture is on
        for (const e of doc.getRoot().listExtensionsUsed())      // written plain: no compression to undo in the game
            if (/meshopt|quantization/.test(e.extensionName)) e.dispose();
        doc.getRoot().listBuffers().slice(1).forEach(b => b.dispose());
        const buf = doc.getRoot().listBuffers()[0];
        doc.getRoot().listAccessors().forEach(a => a.setBuffer(buf));
        await io.write(path.join(out, name + '.glb'), doc);
        console.log(`${name}: ${before} -> ${triangles(doc)} triangles, ${doc.getRoot().listAnimations().length} animations, ` +
                    `${(fs.statSync(path.join(out, name + '.glb')).size / 1024).toFixed(0)} KB`);
    }
})();
