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
  /** `?gamecam=overview`: the game's fixed debug camera over all enemies (budget test). */
  gamecam: 'overview' | null;
  /** `?debug=1`: test hooks (`window.__gameDebug`). */
  debug: boolean;
  /** `?simspeed=N`: runs N times as many sim ticks per frame; only honoured together with `?debug=1`. */
  simspeed: number | null;
  /** `?seed=N`: the sim's random seed (else a random one). */
  seed: number | null;
}

/** `?shot=N` and `?bench=1` run the look-dev benchmark scene; everything else is the game. */
export function useLookdev(flags: Flags): boolean {
  return flags.shot !== null || flags.bench;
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
    gamecam: p.get('gamecam') === 'overview' ? 'overview' : null,
    debug: p.get('debug') === '1',
    simspeed: /^\d+(\.\d+)?$/.test(p.get('simspeed') ?? '') && Number(p.get('simspeed')) >= 1 ? Math.min(64, Number(p.get('simspeed'))) : null,
    seed: /^\d+$/.test(p.get('seed') ?? '') ? Number(p.get('seed')) : null,
  };
}
