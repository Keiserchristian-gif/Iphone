// Shared by the Higgsfield (Meshy) model builds: cuts Meshy animations into game clips.
import { Quaternion } from 'three';

export const FPS = 30;

function copy(output, i, size, outv) {
  for (let k = 0; k < size; k++) outv[k] = output[i * size + k];
  return outv;
}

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

/** Game time -> source time: linear, or through the key point. */
function warp(c, tau) {
  if (!c.key) return c.t0 + ((c.t1 - c.t0) * tau) / c.length;
  const [ks, kg] = c.key;
  return tau <= kg ? c.t0 + ((ks - c.t0) * tau) / kg : ks + ((c.t1 - ks) * (tau - kg)) / (c.length - kg);
}

/**
 * Builds the game clips into `doc` (whose idle file is the base) and drops the base's own animation.
 * clips: { name, file, t0, t1, length, key?: [source s, game s], loop? }; files are read from `dir`.
 * The root motion is taken out: Hips keeps its idle X/Z (the sim moves the figure).
 */
export async function buildClips(io, doc, dir, clips) {
  const root = doc.getRoot();
  const byName = new Map(root.listNodes().map((n) => [n.getName(), n]));
  const buffer = root.listBuffers()[0];
  const hips = byName.get('Hips');
  const idleAnim = root.listAnimations()[0];
  const hipsT = idleAnim.listChannels().find((c) => c.getTargetNode() === hips && c.getTargetPath() === 'translation');
  const hipsOut = hipsT.getSampler().getOutput().getArray();
  const hipsXZ = [hipsOut[0], hipsOut[2]];

  const sources = new Map();
  for (const c of clips) {
    if (!sources.has(c.file)) {
      const src = c.file === 'idle' ? doc : await io.read(`${dir}/${c.file}.glb`);
      sources.set(c.file, src.getRoot().listAnimations()[0]);
    }
  }
  const built = [];
  for (const c of clips) {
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
  return built;
}
