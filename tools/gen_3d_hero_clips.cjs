// gen_3d_hero_clips.cjs - adds the heroes' fight animations to their game models.
//
// tools/gen_3d_models.cjs makes Resources/Ps23D/p_N.glb with the walk and slash clips. This adds
// the Tripo preset clips made later for the 3D fights (assets/gen2/tripo/party/NN_name/anim/
// idle, cast, fall, shoot .glb: skeleton only, same bone names), without making the model
// again. A clip already in the model is replaced. The hips stay over the spot (the game places
// the figure); they still go up and down.
//
//   set NODE_PATH=<gt>\node_modules && node tools/gen_3d_hero_clips.cjs <repo root>
const path = require('path');
const fs = require('fs');
const { NodeIO } = require('@gltf-transform/core');
const { ALL_EXTENSIONS } = require('@gltf-transform/extensions');
const { mergeDocuments, prune } = require('@gltf-transform/functions');
const { MeshoptDecoder } = require('meshoptimizer');

const root = path.resolve(process.argv[2]);
const out = path.join(root, 'unity', 'Assets', 'PhantasyStar2', 'Resources', 'Ps23D');
const P = path.join(root, 'assets', 'gen2', 'tripo', 'party');
const CLIPS = ['idle', 'cast', 'fall', 'shoot'];   // (Tripo's 'hurt' sits down: not used)

(async () => {
    await MeshoptDecoder.ready;
    const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ 'meshopt.decoder': MeshoptDecoder });
    const folders = fs.readdirSync(P).filter(f => /^\d\d_/.test(f)).sort();
    for (let n = 0; n < folders.length; n++) {
        const file = path.join(out, `p_${n}.glb`);
        if (!fs.existsSync(file)) continue;
        const doc = await io.read(file);
        const byName = new Map();
        for (const node of doc.getRoot().listNodes()) byName.set(node.getName(), node);
        let added = [];
        for (const clip of CLIPS) {
            const f = path.join(P, folders[n], 'anim', clip + '.glb');
            if (!fs.existsSync(f)) continue;
            for (const a of doc.getRoot().listAnimations()) if (a.getName() === clip) a.dispose();
            const src = await io.read(f);
            const scenesBefore = new Set(doc.getRoot().listScenes());
            const nodesBefore = new Set(doc.getRoot().listNodes());
            const animsBefore = new Set(doc.getRoot().listAnimations());
            mergeDocuments(doc, src);
            for (const a of doc.getRoot().listAnimations()) {
                if (animsBefore.has(a)) continue;
                a.setName(clip);
                let len = 0;
                for (const ch of a.listChannels()) {
                    const t = ch.getTargetNode();
                    const mine = t && byName.get(t.getName());
                    if (!mine) { a.removeChannel(ch); ch.dispose(); continue; }
                    ch.setTargetNode(mine);
                    const input = ch.getSampler().getInput();
                    len = Math.max(len, input.getScalar(input.getCount() - 1));
                    if (t.getName() === 'Hips' && ch.getTargetPath() === 'translation') {
                        const o = ch.getSampler().getOutput(), v = [0, 0, 0];
                        const first = o.getElement(0, [0, 0, 0]);
                        for (let i = 0; i < o.getCount(); i++) { o.getElement(i, v); v[0] = first[0]; v[2] = first[2]; o.setElement(i, v); }
                    }
                }
                added.push(`${clip} ${len.toFixed(2)} s`);
            }
            for (const s of doc.getRoot().listScenes()) if (!scenesBefore.has(s)) s.dispose();
            for (const node of doc.getRoot().listNodes()) if (!nodesBefore.has(node)) node.dispose();
        }
        if (added.length === 0) continue;
        await doc.transform(prune({ keepAttributes: true }));
        for (const e of doc.getRoot().listExtensionsUsed())
            if (/meshopt|quantization/.test(e.extensionName)) e.dispose();
        doc.getRoot().listBuffers().slice(1).forEach(b => b.dispose());
        const buf = doc.getRoot().listBuffers()[0];
        doc.getRoot().listAccessors().forEach(a => a.setBuffer(buf));
        await io.write(file, doc);
        console.log(`p_${n} (${folders[n]}): ${added.join(', ')}; ${doc.getRoot().listAnimations().map(a => a.getName()).join(' ')}; ${(fs.statSync(file).size / 1024).toFixed(0)} KB`);
    }
})();
