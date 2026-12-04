export type Backend = 'webgpu' | 'webgl2';

export function chooseBackend(o: { hasWebGPU: boolean; forceWebGL: boolean }): Backend {
  return o.hasWebGPU && !o.forceWebGL ? 'webgpu' : 'webgl2';
}

export function clampPixelRatio(dpr: number, max = 2): number {
  return Math.min(dpr, max);
}

export interface Flags {
  webgl: boolean;
  shot: number | null;
  perf: boolean;
  /** `?asset=name` loads `name.glb` as the environment instead of the grotto (`missing` exercises the error path). */
  asset: string | null;
  /** `?scale=1` keeps the render scale at 1 (no dynamic resolution), to compare against. */
  fixedScale: boolean;
  /** `?bench=1` runs the look-dev benchmark scene (also what `?shot=N` does). */
  bench: boolean;
}

export function readFlags(search: string): Flags {
  const p = new URLSearchParams(search);
  const shotRaw = p.get('shot');
  const shot = shotRaw !== null && shotRaw !== '' && Number.isFinite(Number(shotRaw)) ? Number(shotRaw) : null;
  const assetRaw = p.get('asset');
  const asset = assetRaw !== null && /^[\w-]+$/.test(assetRaw) ? assetRaw : null;
  return {
    webgl: p.get('webgl') === '1',
    shot,
    perf: p.get('perf') === '1',
    asset,
    fixedScale: p.get('scale') === '1',
    bench: p.get('bench') === '1',
  };
}
