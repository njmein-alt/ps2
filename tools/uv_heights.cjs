// uv_heights.cjs - each triangle of a model: its highest point (0 = feet, 1 = top) and its UVs, as JSON,
// for tools/clear_soles.py.
const { NodeIO } = require('@gltf-transform/core');
const { ALL_EXTENSIONS } = require('@gltf-transform/extensions');
const { MeshoptDecoder } = require('meshoptimizer');
(async () => {
  await MeshoptDecoder.ready;
  const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ 'meshopt.decoder': MeshoptDecoder });
  const doc = await io.read(process.argv[2]);
  const out = [];
  for (const m of doc.getRoot().listMeshes()) for (const p of m.listPrimitives()) {
    const P = p.getAttribute('POSITION'), U = p.getAttribute('TEXCOORD_0'), I = p.getIndices();
    let lo = 1e9, hi = -1e9; for (let i = 0; i < P.getCount(); i++) { const y = P.getElement(i, [])[1]; lo = Math.min(lo, y); hi = Math.max(hi, y); }
    const n = I ? I.getCount() : P.getCount();
    for (let t = 0; t < n; t += 3) {
      const ids = [0, 1, 2].map(k => I ? I.getScalar(t + k) : t + k);
      const ys = ids.map(i => (P.getElement(i, [])[1] - lo) / (hi - lo));
      out.push([Math.max(...ys), ...ids.flatMap(i => U.getElement(i, []))]);
    }
  }
  require('fs').writeFileSync(process.argv[3], JSON.stringify(out));
  console.log(out.length);
})();
