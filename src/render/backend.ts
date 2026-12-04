export type Backend = 'webgpu' | 'webgl2';

export function chooseBackend(o: { hasWebGPU: boolean; forceWebGL: boolean }): Backend {
  return o.hasWebGPU && !o.forceWebGL ? 'webgpu' : 'webgl2';
}

export function clampPixelRatio(dpr: number, max = 2): number {
  return Math.min(dpr, max);
}

export function readFlags(search: string): { webgl: boolean; shot: number | null; perf: boolean } {
  const p = new URLSearchParams(search);
  const shotRaw = p.get('shot');
  const shot = shotRaw !== null && shotRaw !== '' && Number.isFinite(Number(shotRaw)) ? Number(shotRaw) : null;
  return { webgl: p.get('webgl') === '1', shot, perf: p.get('perf') === '1' };
}
