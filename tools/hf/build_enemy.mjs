#!/usr/bin/env node
// Builds a humanoid enemy (src/assets/models/enemy_<name>.glb) from the Higgsfield (Meshy) files:
//   <dir>/idle.glb     the rigged character with its idle clip (the base: mesh, skin, idle)
//   <dir>/<clip>.glb   the same character rigged again, each with one Meshy animation
// The clips are cut and time-warped to the sim's timings (src/data/enemies.ts ENEMY_CLIP_LENGTH, the blow
// at ENEMY_ATTACK_CLIP_IMPACT), teal/cyan parts of the texture glow, and the file is compressed.
//
// usage: node tools/hf/build_enemy.mjs <name> <dir> <out.glb>
import { NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS, KHRMaterialsEmissiveStrength } from '@gltf-transform/extensions';
import { dedup, meshopt, prune, resample, textureCompress, unpartition } from '@gltf-transform/functions';
import { MeshoptDecoder, MeshoptEncoder } from 'meshoptimizer';
import sharp from 'sharp';
import { buildClips } from './clips.mjs';

const [name, dir, out] = process.argv.slice(2);
if (!out) throw new Error('usage: build_enemy.mjs <name> <dir> <out.glb>');

/** See tools/hf/build_hero.mjs for the clip fields; every attack lands its blow at 0.35 s of 0.8 s. */
const ENEMIES = {
  /**
   * Schmuggler-Schläger. Meshy clips: idle Combat_Stance, walk Monster_Walk (one stride of its three),
   * attack Heavy_Hammer_Swing, hit Hit_Reaction, death Fall_Dead_from_Abdominal_Injury.
   */
  thug: {
    material: 'Thug',
    clips: [
      { name: 'idle', file: 'idle', t0: 0, t1: 1.7, length: 1.7, loop: true },
      { name: 'walk', file: 'walk', t0: 0, t1: 1.3667, length: 1.0, loop: true },
      { name: 'attack', file: 'attack', t0: 0.6, t1: 1.85, length: 0.8, key: [1.55, 0.35] },
      { name: 'hit', file: 'hit', t0: 0, t1: 0.9, length: 0.35 },
      { name: 'death', file: 'death', t0: 0.1, t1: 2.2, length: 1.2 },
    ],
  },
  /**
   * Ertrunkener Akolyth (the flooded cloister). Meshy clips: idle Combat_Stance, walk Injured_Walk (one
   * stride), attack Left_Slash (the sickle crosses at 1.15 s), hit Hit_Reaction_1, death
   * Shot_and_Fall_Backward.
   */
  acolyte: {
    material: 'Acolyte',
    glow: false, // his robe is teal all over; the faint runes on the texture are too dim to mask
    clips: [
      { name: 'idle', file: 'idle', t0: 0, t1: 1.7, length: 1.7, loop: true },
      { name: 'walk', file: 'walk', t0: 0, t1: 1.3667, length: 1.1, loop: true },
      { name: 'attack', file: 'attack', t0: 0.4, t1: 1.7, length: 0.8, key: [1.15, 0.35] },
      { name: 'hit', file: 'hit', t0: 0, t1: 0.8, length: 0.35 },
      { name: 'death', file: 'death', t0: 0.3, t1: 3.0, length: 1.2 },
    ],
  },
};
const enemy = ENEMIES[name];
if (!enemy) throw new Error(`unknown enemy ${name}; known: ${Object.keys(ENEMIES).join(', ')}`);
const CLIPS = enemy.clips;

await MeshoptDecoder.ready;
await MeshoptEncoder.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({
  'meshopt.decoder': MeshoptDecoder,
  'meshopt.encoder': MeshoptEncoder,
});

const doc = await io.read(`${dir}/idle.glb`);
const root = doc.getRoot();
const built = await buildClips(io, doc, dir, CLIPS);

// Teal and cyan parts glow (the thug's barnacles, the acolyte's runes): an emissive mask where green and blue beat red.
const mat = root.listMeshes()[0].listPrimitives()[0].getMaterial();
mat.setName(enemy.material);
const base = mat.getBaseColorTexture();
if (base && enemy.glow !== false) {
  const { data, info } = await sharp(Buffer.from(base.getImage())).resize(1024, 1024).raw().toBuffer({ resolveWithObject: true });
  const mask = Buffer.alloc(info.width * info.height * 3);
  let lit = 0;
  for (let i = 0, j = 0; i < data.length; i += info.channels, j += 3) {
    const r = data[i], g = data[i + 1], b = data[i + 2];
    const k = Math.max(0, Math.min(1, (Math.min(g, b) - r * 1.05 - 4) / 30));
    if (k > 0) lit++;
    mask[j] = r * k; mask[j + 1] = g * k; mask[j + 2] = b * k;
  }
  if (lit > 0) {
    const png = await sharp(mask, { raw: { width: info.width, height: info.height, channels: 3 } }).png().toBuffer();
    mat.setEmissiveTexture(doc.createTexture(`${enemy.material}Emissive`).setImage(png).setMimeType('image/png')).setEmissiveFactor([1, 1, 1]);
    mat.setExtension('KHR_materials_emissive_strength', doc.createExtension(KHRMaterialsEmissiveStrength).createEmissiveStrength().setEmissiveStrength(2));
  }
  console.log(`glow mask: ${((100 * lit) / (info.width * info.height)).toFixed(2)} % of the texture`);
}

await doc.transform(
  resample({ tolerance: 1e-4 }),
  prune(),
  dedup(),
  textureCompress({ encoder: sharp, targetFormat: 'webp', resize: [1024, 1024], quality: 80 }),
  textureCompress({ encoder: sharp, targetFormat: 'webp', resize: [512, 512], slots: /metallicRoughness|occlusion|normal/ }),
  unpartition(),
  meshopt({ encoder: MeshoptEncoder, level: 'medium' }),
);
await io.write(out, doc);
const tris = root.listMeshes().reduce((s, m) => s + m.listPrimitives().reduce((q, p) => q + p.getIndices().getCount() / 3, 0), 0);
console.log(`wrote ${out}: ${tris} triangles, clips ${built.map((a) => a.getName()).join(', ')}`);
