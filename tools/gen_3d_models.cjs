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
const { weld, simplify, prune, dequantize, mergeDocuments, normals, compactPrimitive, transformPrimitive } = require('@gltf-transform/functions');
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
const D = path.join(root, 'tripo', 'buildings', 'dezolis');
const G = path.join(root, 'tripo', 'buildings', 'gen2');
const GO = path.join(root, 'tripo', 'objects', 'gen2');
const O = path.join(root, 'tripo', 'overland', 'motavia');
// the renderfix models (tripo/textures/renderfix): the weakest twenty made again, facing as the
// older ones did (the console bank, the robot panel and the statues came a quarter turn off)
const R = path.join(root, 'tripo', 'textures', 'renderfix');
const jobs = [
    ['b_red_shop', path.join(R, '06_red_shop.glb'), 12000],
    ['b_blue_shop', path.join(R, '07_blue_shop.glb'), 12000],
    ['b_blue_house', path.join(R, '08_blue_house.glb'), 12000],
    ['b_clinic', path.join(R, '05_clinic.glb'), 12000],
    ['b_twin_tower', path.join(B, '05_twin_tower', 'model.glb'), 14000],
    ['b_cone_tower', path.join(B, '06_cone_tower', 'model.glb'), 14000],
    ['b_ribbed_tower', path.join(B, '07_ribbed_tower', 'model.glb'), 12000],
    ['b_central_tower', path.join(B, '08_central_tower', 'model.glb'), 16000],
    ['b_unit', path.join(R, '09_unit.glb'), 12000],
    ['b_flower_pot', path.join(R, '15_flower_pot.glb'), 6000],
    ['b_gravestone', path.join(B, '11_gravestone', 'model.glb'), 2000],   // (four a block)
    // Dezolis (tripo/buildings/dezolis: ChatGPT's four views of each, then Tripo multiview), one for
    // each graphics mode: the original's colours and the Gen 2 repaint's
    ['b_dome_orig', path.join(D, 'dome_orig.glb'), 12000],
    ['b_dome_gen2', path.join(D, 'dome_gen2.glb'), 12000],
    // (2026-12-09: the owner's own four renders of the original's dome, Tripo multiview)
    ['b_dome_owner', path.join(D, 'dome_owner.glb'), 12000],
    ['o_snowpine_orig', path.join(D, 'pine_orig.glb'), 6000],
    ['o_snowpine_gen2', path.join(D, 'pine_gen2.glb'), 6000],
    // the Gen 2 towns' own buildings (2026-12-12, tripo/buildings/gen2: ChatGPT's four views of each
    // building cut from gen2's town pictures, then Tripo multiview), for the 3D mode on gen2's maps
    ['g2_red_shop', path.join(G, 'g2_01.glb'), 12000],
    ['g2_blue_shop', path.join(G, 'g2_02.glb'), 12000],
    ['g2_blue_shop_tanks', path.join(G, 'g2_03.glb'), 12000],
    ['g2_blue_house', path.join(G, 'g2_04.glb'), 12000],
    ['g2_clinic', path.join(G, 'g2_05.glb'), 12000],
    ['g2_beige_house', path.join(G, 'g2_06.glb'), 12000],
    ['g2_beige_ruin', path.join(G, 'g2_07.glb'), 12000],
    ['g2_teal_house', path.join(G, 'g2_08.glb'), 12000],
    ['g2_dome_house', path.join(G, 'g2_09.glb'), 12000],
    ['g2_cone_tower', path.join(G, 'g2_10.glb'), 14000],
    ['g2_stacked_tower', path.join(G, 'g2_11.glb'), 14000],
    ['g2_ribbed_tower', path.join(G, 'g2_12.glb'), 12000],
    ['g2_central_tower', path.join(G, 'g2_13.glb'), 16000],
    // the Gen 2 dungeon and overworld objects (2026-12-12, tripo/objects/gen2: ChatGPT's four views of
    // each object cut from gen2's maps, then Tripo multiview), g2o_NN_name, NN = the object sheet's number
    ['g2o_01_biodome', path.join(GO, 'g2o_01.glb'), 8000],
    ['g2o_02_mountain', path.join(GO, 'g2o_02.glb'), 6000],
    ['g2o_03_forest', path.join(GO, 'g2o_03.glb'), 6000],
    ['g2o_04_fin_machine', path.join(GO, 'g2o_04.glb'), 8000],
    ['g2o_05_chimney_station', path.join(GO, 'g2o_05.glb'), 8000],
    ['g2o_06_tank_towers', path.join(GO, 'g2o_06.glb'), 8000],
    ['g2o_09_snow_mountain', path.join(GO, 'g2o_09.glb'), 6000],
    ['g2o_10_snow_pine', path.join(GO, 'g2o_10.glb'), 3000],
    ['g2o_11_snow_rock', path.join(GO, 'g2o_11.glb'), 3000],
    ['g2o_12_ice_spike', path.join(GO, 'g2o_12.glb'), 2000],
    ['g2o_13_ice_pillar', path.join(GO, 'g2o_13.glb'), 3000],
    ['g2o_14_big_pine', path.join(GO, 'g2o_14.glb'), 5000],
    ['g2o_16_cyan_pad', path.join(GO, 'g2o_16.glb'), 2000],
    ['g2o_18_altar', path.join(GO, 'g2o_18.glb'), 4000],
    ['g2o_19_red_post', path.join(GO, 'g2o_19.glb'), 2000],
    ['g2o_20_boulder', path.join(GO, 'g2o_20.glb'), 1500],
    ['g2o_21_crystal_rock', path.join(GO, 'g2o_21.glb'), 1500],
    ['g2o_22_pylon', path.join(GO, 'g2o_22.glb'), 4000],
    ['g2o_24_green_pad', path.join(GO, 'g2o_24.glb'), 2000],
    ['g2o_25_pink_column', path.join(GO, 'g2o_25.glb'), 4000],
    ['g2o_26_dead_tree', path.join(GO, 'g2o_26.glb'), 4000],
    ['g2o_29_water_tank', path.join(GO, 'g2o_29.glb'), 5000],
    ['g2o_30_capsule', path.join(GO, 'g2o_30.glb'), 4000],
    ['g2o_31_ice_column', path.join(GO, 'g2o_31.glb'), 3000],
    ['g2o_34_terminal', path.join(GO, 'g2o_34.glb'), 3000],
    ['g2o_39_scrap', path.join(GO, 'g2o_39.glb'), 5000],
    ['g2o_40_diamond_pillar', path.join(GO, 'g2o_40.glb'), 3000],
    ['g2o_35_pipe_rack', path.join(GO, 'g2o_35.glb'), 3000],
    ['g2o_41_console', path.join(GO, 'g2o_41.glb'), 6000],
    ['g2o_42_twin_columns', path.join(GO, 'g2o_42.glb'), 5000],
    ['g2o_45_dais', path.join(GO, 'g2o_45.glb'), 6000],
    ['g2o_46_machine_wall', path.join(GO, 'g2o_46.glb'), 6000],
    ['g2o_47_dragon', path.join(GO, 'g2o_47.glb'), 6000],
    // (2026-12-13: the third set; 25 and 39 redone)
    ['g2o_07_engine_block', path.join(GO, 'g2o_07.glb'), 6000],
    ['g2o_08_spaceship', path.join(GO, 'g2o_08.glb'), 6000],
    ['g2o_15_stone_pillar', path.join(GO, 'g2o_15.glb'), 4000],
    ['g2o_17_stone_post', path.join(GO, 'g2o_17.glb'), 3000],
    ['g2o_23_machine_block', path.join(GO, 'g2o_23.glb'), 6000],
    ['g2o_27_cabinet', path.join(GO, 'g2o_27.glb'), 4000],
    ['g2o_28_steel_column', path.join(GO, 'g2o_28.glb'), 4000],
    ['g2o_32_twin_capsules', path.join(GO, 'g2o_32.glb'), 6000],
    ['g2o_33_generator', path.join(GO, 'g2o_33.glb'), 6000],
    ['g2o_36_twin_pipes', path.join(GO, 'g2o_36.glb'), 4000],
    ['g2o_37_red_column', path.join(GO, 'g2o_37.glb'), 4000],
    ['g2o_38_hatch_column', path.join(GO, 'g2o_38.glb'), 4000],
    ['g2o_43_capsule_column', path.join(GO, 'g2o_43.glb'), 5000],
    ['g2o_44_pipe_junction', path.join(GO, 'g2o_44.glb'), 6000],
    // (2026-12-14: the towns' round leafy tree)
    ['g2o_tr_tree', path.join(GO, 'g2o_tr.glb'), 8000],
    ['g2o_rc_reactor', path.join(GO, 'g2o_rc.glb'), 12000],
    ['g2o_ch_closed', path.join(GO, 'g2o_ch_closed.glb'), 4000],
    ['g2o_ch_open', path.join(GO, 'g2o_ch_open.glb'), 4000],
    ['o_mountain', path.join(O, '01_mountain', 'model.glb'), 6000],   // (the overworld's tubes are made in Ps2World3D)
    ['o_pines', path.join(R, '01_pines.glb'), 3000],
    ['o_dome', path.join(R, '10_dome.glb'), 4000],        // (63 on the overworld)
    ['o_engine', path.join(R, '02_engine.glb'), 6000],
    ['o_rack', path.join(R, '03_rack.glb'), 6000],
    ['o_vent', path.join(R, '11_vent.glb'), 6000],
    ['o_pod', path.join(R, '14_pod.glb'), 6000],
    ['o_turret', path.join(R, '13_turret.glb'), 6000],
    ['o_console', path.join(O, '09_machine_console', 'model.glb'), 6000],
    // (the walkway bridge, tripo/textures/walkway, is not used: the walkways are the flat striped texture, as the original's)
    // the dungeons' wall-block models (tripo/textures/wall_models/tripo), one a block
    ['w_statue_gold', path.join(R, '17_statue_gold.glb'), 3000, null, -90],
    ['w_statue_red', path.join(R, '17_statue_red.glb'), 3000, null, -90],
    ['w_console', path.join(R, '04_console.glb'), 4000, null, -90],
    ['w_tanks', path.join(R, '20_tanks.glb'), 4000, null, 0],
    ['w_robot', path.join(R, '12_robot.glb'), 4000, null, -90],
    ['w_units', path.join(R, '20_units.glb'), 4000, null, 0],
    ['s_weapon', path.join(B, 'signs', 'sign_weapon.glb'), 0],
    ['s_item', path.join(B, 'signs', 'sign_item.glb'), 0],
    ['s_armor', path.join(B, 'signs', 'sign_armor.glb'), 0],
];
fs.readdirSync(P).filter(d => /^\d\d_/.test(d)).sort().forEach((d, i) =>
    jobs.push([`p_${i}`, path.join(P, d, 'rigged.glb'), 10000, path.join(P, d, 'anim')]));
// the heroes made from the original's map sprites (owner 2026-12-08: shaped as the original's walking
// figures), m_N, for the 3D map with the original graphics; only those made so far
const M = path.join(root, 'assets', 'orig', 'tripo', 'party');
if (fs.existsSync(M))
    fs.readdirSync(M).filter(d => /^\d\d_/.test(d) && fs.existsSync(path.join(M, d, 'rigged.glb'))).sort().forEach(d =>
        jobs.push([`m_${parseInt(d, 10) - 1}`, path.join(M, d, 'rigged.glb'), 10000, path.join(M, d, 'anim')]));
// the townspeople made the same way (owner 2026-12-08), t_<key> (young_man, child, ...)
const T = path.join(root, 'assets', 'orig', 'tripo', 'people');
if (fs.existsSync(T))
    fs.readdirSync(T).filter(d => /^\d\d_/.test(d) && fs.existsSync(path.join(T, d, 'rigged.glb'))).sort().forEach(d =>
        jobs.push([`t_${d.slice(3)}`, path.join(T, d, 'rigged.glb'), 10000, path.join(T, d, 'anim')]));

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
    for (const [name, file, want, anims, yaw] of jobs) {
        if (only && !name.startsWith(only)) continue;
        const doc = await io.read(file);
        if (yaw) {
            // turned about the up axis, in the shape itself (the game sets a model's own turn)
            const a = yaw * Math.PI / 180, c = Math.cos(a), sn = Math.sin(a);
            await doc.transform(dequantize());
            for (const m of doc.getRoot().listMeshes())
                for (const p of m.listPrimitives())
                    transformPrimitive(p, [c, 0, -sn, 0, 0, 1, 0, 0, sn, 0, c, 0, 0, 0, 0, 1]);
        }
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
            const split = /tower/.test(name);
            if (split)
                for (const m of doc.getRoot().listMeshes())
                    for (const p of m.listPrimitives()) p.setAttribute('NORMAL', null);
            if (false) {   // (the first pine clump's needles needed the sloppy cut; the renderfix one is solid)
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
                {
                await doc.transform(weld(), simplify({ simplifier: MeshoptSimplifier, ratio: want / before, error: 0.02 }));
                // leaves and flowers: the texture's seams stop the careful cut early; the rest of the
                // way with the seams let go
                if (triangles(doc) > want * 1.3)
                    await doc.transform(simplify({ simplifier: MeshoptSimplifier, ratio: want / triangles(doc), error: 0.2, lockBorder: false }));
            }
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
