// Prints a motion profile of a Meshy clip: arm/spine angular speed per 0.1 s, to choose clip windows.
// usage: node tools/hf/motion.mjs file.glb [...]
import { NodeIO } from '@gltf-transform/core';
const BONES = ['LeftArm', 'LeftForeArm', 'RightArm', 'RightForeArm', 'Spine', 'Hips', 'LeftUpLeg', 'RightUpLeg'];
const io = new NodeIO();
for (const f of process.argv.slice(2)) {
  const anim = (await io.read(f)).getRoot().listAnimations()[0];
  const tracks = anim.listChannels().filter((c) => c.getTargetPath() === 'rotation' && BONES.includes(c.getTargetNode().getName()));
  const t = tracks[0].getSampler().getInput().getArray();
  const n = t.length, speed = new Float32Array(n);
  for (const c of tracks) {
    const q = c.getSampler().getOutput().getArray();
    for (let i = 1; i < n; i++) {
      const d = Math.abs(q[i*4]*q[i*4-4] + q[i*4+1]*q[i*4-3] + q[i*4+2]*q[i*4-2] + q[i*4+3]*q[i*4-1]);
      speed[i] += (2 * Math.acos(Math.min(1, d))) / (t[i] - t[i - 1]);
    }
  }
  const bins = []; const step = 0.1;
  for (let b = 0; b * step < t[n - 1]; b++) { let s = 0, k = 0; for (let i = 0; i < n; i++) if (t[i] >= b * step && t[i] < (b + 1) * step) { s += speed[i]; k++; } bins.push(Math.round(k ? s / k : 0)); }
  console.log(f.split('/').pop(), `frames=${n} dur=${t[n-1].toFixed(2)}`, bins.join(' '));
}
