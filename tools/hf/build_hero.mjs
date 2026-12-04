#!/usr/bin/env node
// Builds src/assets/models/hero_demon_hunter.glb from the Higgsfield (Meshy) files:
//   <dir>/idle.glb            the rigged character with its idle clip (the base: mesh, skin, idle)
//   <dir>/<clip>.glb          the same character rigged again, each with one Meshy animation
//   <glaive>                  the glaive mesh (image-to-3D), put into both hands
// The Meshy clips are cut to a window and time-warped so the blow lands at the time the sim expects
// (src/data/demonHunter.ts HERO_CLIP_LENGTH), the root motion is taken out (the sim moves the hero),
// the textures are shrunk to WebP and the meshes compressed with meshopt.
//
// usage: node tools/hf/build_hero.mjs <dir> <glaive.glb> <out.glb>
import { Document, NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS, EXTMeshoptCompression, KHRMaterialsEmissiveStrength } from '@gltf-transform/extensions';
import { dedup, meshopt, prune, resample, textureCompress, mergeDocuments, unpartition } from '@gltf-transform/functions';
import { MeshoptDecoder, MeshoptEncoder } from 'meshoptimizer';
import sharp from 'sharp';
import { Euler, Quaternion } from 'three';

const [dir, glaivePath, out] = process.argv.slice(2);
if (!out) throw new Error('usage: build_hero.mjs <dir> <glaive.glb> <out.glb>');

const FPS = 30;
/**
 * name: clip in the game; file: source; [t0, t1]: the source window (s); length: seconds in the game;
 * key: [source s, game s] the moment that must line up (impact, release); loop: a cycle (no warp).
 */
const CLIPS = [
  { name: 'idle', file: 'idle', t0: 0, t1: 1.7, length: 1.7, loop: true },
  { name: 'run', file: 'run', t0: 0, t1: 0.5667, length: 0.5667, loop: true },
  { name: 'walk', file: 'walk', t0: 0, t1: 4.2, length: 4.2, loop: true },
  { name: 'attack_1', file: 'attack_1', t0: 0.45, t1: 1.05, length: 0.4, key: [0.7, 0.13] },
  { name: 'attack_2', file: 'attack_2', t0: 0.25, t1: 0.95, length: 0.4, key: [0.55, 0.13] },
  { name: 'attack_3', file: 'attack_1', t0: 1.0, t1: 1.7, length: 0.433, key: [1.3, 0.17] },
  { name: 'spin', file: 'spin', t0: 0.3, t1: 1.8, length: 1.1 },
  { name: 'dash', file: 'dash', t0: 0, t1: 0.6, length: 0.4 },
  { name: 'leap_slam', file: 'attack_3', t0: 0.3, t1: 1.8, length: 0.8, key: [1.4, 0.5] },
  { name: 'throw_glaive', file: 'throw', t0: 0.8, t1: 1.6, length: 0.5, key: [1.2, 0.17] },
  { name: 'hit', file: 'hit', t0: 0, t1: 0.8, length: 0.35 },
  { name: 'death', file: 'death', t0: 0.2, t1: 1.7, length: 1.2 },
  { name: 'drink', file: 'drink', t0: 2.0, t1: 4.0, length: 0.8 },
];

/** Glaive in the hand: metres, degrees (XYZ, in the hand bone's frame), overall length in metres. */
const GLAIVE = {
  length: Number(process.env.GL_LEN ?? 1.15),
  offset: (process.env.GL_OFF ?? '0,0.09,0.02').split(',').map(Number),
  rot: (process.env.GL_ROT ?? '0,0,90').split(',').map(Number),
};

await MeshoptDecoder.ready;
await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({
  'meshopt.decoder': MeshoptDecoder,
  'meshopt.encoder': MeshoptEncoder,
});

const doc = await io.read(`${dir}/idle.glb`);
const root = doc.getRoot();
const byName = new Map(root.listNodes().map((n) => [n.getName(), n]));
const buffer = root.listBuffers()[0];
const hips = byName.get('Hips');
const idleAnim = root.listAnimations()[0];
const hipsT = idleAnim.listChannels().find((c) => c.getTargetNode() === hips && c.getTargetPath() === 'translation');
const hipsXZ = [hipsT.getSampler().getOutput().getArray()[0], hipsT.getSampler().getOutput().getArray()[2]];

// ---------------------------------------------------------------- animation
function sampleAt(input, output, size, path, s, outv) {
  const n = input.length;
  if (s <= input[0]) return copy(output, 0, size, outv);
  if (s >= input[n - 1]) return copy(output, n - 1, size, outv);
  let i = 1;
  while (input[i] < s) i++;
  const a = i - 1, t = (s - input[a]) / (input[i] - input[a]);
  if (path === 'rotation') {
    const q = new Quaternion().fromArray(output, a * 4).slerp(new Quaternion().fromArray(output, i * 4), t);
    q.toArray(outv);
    return outv;
  }
  for (let k = 0; k < size; k++) outv[k] = output[a * size + k] * (1 - t) + output[i * size + k] * t;
  return outv;
}
function copy(output, i, size, outv) {
  for (let k = 0; k < size; k++) outv[k] = output[i * size + k];
  return outv;
}
/** Game time -> source time: linear, or through the key point. */
function warp(c, tau) {
  if (!c.key) return c.t0 + ((c.t1 - c.t0) * tau) / c.length;
  const [ks, kg] = c.key;
  return tau <= kg ? c.t0 + ((ks - c.t0) * tau) / kg : ks + ((c.t1 - ks) * (tau - kg)) / (c.length - kg);
}

const sources = new Map();
for (const c of CLIPS) {
  if (!sources.has(c.file)) {
    const src = c.file === 'idle' ? doc : await io.read(`${dir}/${c.file}.glb`);
    sources.set(c.file, src.getRoot().listAnimations()[0]);
  }
}
const built = [];
for (const c of CLIPS) {
  const srcAnim = sources.get(c.file);
  const anim = doc.createAnimation(c.name);
  const frames = Math.max(2, Math.round(c.length * FPS) + 1);
  const times = new Float32Array(frames).map((_, i) => (c.length * i) / (frames - 1));
  const input = doc.createAccessor().setType('SCALAR').setArray(times).setBuffer(buffer);
  for (const ch of srcAnim.listChannels()) {
    const path = ch.getTargetPath();
    if (path === 'scale') continue; // Meshy keys scale 1 everywhere
    const node = byName.get(ch.getTargetNode().getName());
    if (!node) continue;
    const sIn = ch.getSampler().getInput().getArray();
    const sOut = ch.getSampler().getOutput().getArray();
    const size = path === 'rotation' ? 4 : 3;
    const data = new Float32Array(frames * size);
    const v = new Array(size);
    for (let i = 0; i < frames; i++) {
      sampleAt(sIn, sOut, size, path, warp(c, times[i]), v);
      if (node === hips && path === 'translation') { v[0] = hipsXZ[0]; v[2] = hipsXZ[1]; }
      data.set(v, i * size);
    }
    // Loops end where they start.
    if (c.loop && path === 'rotation') {
      const first = data.slice(0, 4), last = data.slice((frames - 1) * 4);
      if (first[0] * last[0] + first[1] * last[1] + first[2] * last[2] + first[3] * last[3] < 0) for (let k = 0; k < 4; k++) first[k] = -first[k];
    }
    const output = doc.createAccessor().setType(size === 4 ? 'VEC4' : 'VEC3').setArray(data).setBuffer(buffer);
    const sampler = doc.createAnimationSampler().setInput(input).setOutput(output).setInterpolation('LINEAR');
    anim.addSampler(sampler).addChannel(doc.createAnimationChannel().setTargetNode(node).setTargetPath(path).setSampler(sampler));
  }
  built.push(anim);
}
idleAnim.dispose();

// ---------------------------------------------------------------- glaives
const gdoc = await io.read(glaivePath);
const gmeshSrc = gdoc.getRoot().listMeshes()[0];
const gmeshName = gmeshSrc.getName();
mergeDocuments(doc, gdoc);
const extraScenes = root.listScenes().slice(1);
const gmesh = root.listMeshes().find((m) => m.getName() === gmeshName && m !== root.listMeshes()[0]);
for (const s of extraScenes) {
  for (const n of s.listChildren()) n.dispose();
  s.dispose();
}
{
  const pos = gmesh.listPrimitives()[0].getAttribute('POSITION');
  const min = pos.getMin([]), max = pos.getMax([]);
  const size = Math.max(max[0] - min[0], max[1] - min[1], max[2] - min[2]);
  for (const [side, bone] of [['L', 'LeftHand'], ['R', 'RightHand']]) {
    const hand = byName.get(bone);
    const world = hand.getWorldMatrix();
    const ws = Math.hypot(world[0], world[1], world[2]); // the armature's cm scale
    const q = new Quaternion().setFromEuler(new Euler(...GLAIVE.rot.map((d) => (d * Math.PI) / 180))).toArray();
    const s = GLAIVE.length / size / ws;
    const node = doc.createNode(`glaive${side}`)
      .setMesh(gmesh)
      .setTranslation(GLAIVE.offset.map((x) => x / ws))
      .setRotation(q)
      .setScale([s, s, s]);
    hand.addChild(node);
  }
  // The fel-green edge glows: an emissive mask from the base colour (green over red and blue).
  const mat = gmesh.listPrimitives()[0].getMaterial();
  mat.setName('GlaiveFel');
  const base = mat.getBaseColorTexture();
  const { data, info } = await sharp(Buffer.from(base.getImage())).resize(1024, 1024).raw().toBuffer({ resolveWithObject: true });
  const mask = Buffer.alloc(info.width * info.height * 3);
  for (let i = 0, j = 0; i < data.length; i += info.channels, j += 3) {
    const r = data[i], g = data[i + 1], b = data[i + 2];
    const k = Math.max(0, Math.min(1, (g - Math.max(r, b) * 1.15) / 60));
    mask[j] = r * k; mask[j + 1] = g * k; mask[j + 2] = b * k;
  }
  const png = await sharp(mask, { raw: { width: info.width, height: info.height, channels: 3 } }).png().toBuffer();
  const emissive = doc.createTexture('GlaiveEmissive').setImage(png).setMimeType('image/png');
  mat.setEmissiveTexture(emissive).setEmissiveFactor([1, 1, 1]);
  const strength = doc.createExtension(KHRMaterialsEmissiveStrength).createEmissiveStrength().setEmissiveStrength(2.5);
  mat.setExtension('KHR_materials_emissive_strength', strength);
  mat.setDoubleSided(false);
}
const heroMat = root.listMeshes()[0].listPrimitives()[0].getMaterial();
heroMat.setName('DemonHunter');

// ---------------------------------------------------------------- optimize
await doc.transform(
  resample({ tolerance: 1e-4 }),
  prune(),
  dedup(),
  textureCompress({ encoder: sharp, targetFormat: 'webp', resize: [1024, 1024], quality: 82 }),
  textureCompress({ encoder: sharp, targetFormat: 'webp', resize: [512, 512], slots: /metallicRoughness|occlusion/ }),
  unpartition(),
  meshopt({ encoder: MeshoptEncoder, level: 'medium' }),
);
await io.write(out, doc);

const tris = root.listMeshes().reduce((s, m) => s + m.listPrimitives().reduce((q, p) => q + p.getIndices().getCount() / 3, 0), 0);
console.log(`wrote ${out}: ${tris} triangles in ${root.listMeshes().length} meshes, clips ${built.map((a) => a.getName()).join(', ')}`);
