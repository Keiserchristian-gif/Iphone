#!/usr/bin/env node
// Usage: node tools/check_budget.mjs <glb> --max-tris N --max-prims N [--anims a,b,c]
// Exit 0 when within budget (and all required animations exist), else 1.
import { NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS } from '@gltf-transform/extensions';
import { MeshoptDecoder } from 'meshoptimizer';

function parseArgs(argv) {
  const opts = { file: null, maxTris: Infinity, maxPrims: Infinity, anims: [] };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--max-tris') opts.maxTris = Number(argv[++i]);
    else if (a === '--max-prims') opts.maxPrims = Number(argv[++i]);
    else if (a === '--anims') opts.anims = argv[++i].split(',').filter(Boolean);
    else if (!a.startsWith('--') && !opts.file) opts.file = a;
    else throw new Error(`unknown argument: ${a}`);
  }
  if (!opts.file) throw new Error('missing <glb> argument');
  return opts;
}

function primitiveTriangles(prim) {
  const indices = prim.getIndices();
  const count = indices ? indices.getCount() : prim.getAttribute('POSITION').getCount();
  const mode = prim.getMode();
  if (mode === 4) return count / 3; // TRIANGLES
  if (mode === 5 || mode === 6) return Math.max(0, count - 2); // STRIP / FAN
  return 0; // points, lines
}

async function main() {
  const o = parseArgs(process.argv.slice(2));
  await MeshoptDecoder.ready;
  const io = new NodeIO()
    .registerExtensions(ALL_EXTENSIONS)
    .registerDependencies({ 'meshopt.decoder': MeshoptDecoder });
  const doc = await io.read(o.file);
  const root = doc.getRoot();

  let tris = 0;
  let prims = 0;
  for (const mesh of root.listMeshes()) {
    for (const prim of mesh.listPrimitives()) {
      prims++;
      tris += primitiveTriangles(prim);
    }
  }
  const animNames = root.listAnimations().map((a) => a.getName());
  const missing = o.anims.filter((n) => !animNames.includes(n));

  const failures = [];
  if (tris > o.maxTris) failures.push(`triangles ${tris} > ${o.maxTris}`);
  if (prims > o.maxPrims) failures.push(`primitives ${prims} > ${o.maxPrims}`);
  if (missing.length) failures.push(`missing animations: ${missing.join(', ')}`);

  console.log(`${o.file}: tris=${tris} prims=${prims} anims=[${animNames.join(',')}]`);
  if (failures.length) {
    console.error(`BUDGET FAIL: ${failures.join('; ')}`);
    process.exit(1);
  }
  console.log('BUDGET OK');
}

main().catch((e) => {
  console.error(`check_budget error: ${e.message}`);
  process.exit(1);
});
