/** Frames judged together. Blocks do not overlap. */
const BLOCK = 60;
const STEP = 0.05;
/** The game never aims above 60 fps, even on a 120 Hz display. */
const FASTEST_REFRESH_MS = 1000 / 60;
/** A frame this much longer than the display interval missed at least one refresh. */
const SLOW_FRAME = 1.25;
/** Slow frames in a block that make it a slow block. One or two are hiccups, not load. */
const SLOW_FRAMES = 3;
/** Or the block's mean is this much above the display interval (steady load without vsync). */
const SLOW_MEAN = 1.06;
/** Calm blocks before the next higher scale is tried. */
const CALM_BLOCKS = 2;
/** The wait between tries doubles after a failed one, up to this many blocks (about a minute at 60 Hz). */
const MAX_CALM_BLOCKS = 64;
/** A raised scale that lasts this many blocks has held; a step down sooner means the try failed. */
const HOLD_BLOCKS = 4;
/** A block is steady when its fast frames are this close to its median: a frame rate, not a struggle. */
const STEADY = 0.9;

/**
 * Dynamic resolution. Lowers the render scale while the GPU misses the display's refresh and tries
 * the next higher scale again after a calm stretch.
 *
 * - "Slow" is measured against the display interval, not a fixed 16 ms: under vsync no frame is
 *   faster than the interval, and in iOS Low Power Mode the interval is 33 ms. The interval comes
 *   from the caller (`refreshMs`, measured before the scene exists) and is corrected here: frames
 *   clearly faster than it lower it, and a steady slow rate that the lowest scale cannot change
 *   raises it, because resolution is then not the cause.
 * - Single dropped frames do not count; a block is slow with three of them or a raised mean.
 * - If a step up is taken back within a few blocks, the wait before the next try doubles, up to a
 *   cap. A raised scale that holds resets the wait.
 */
export class ResolutionScaler {
  private readonly min: number;
  private readonly max: number;
  private readonly block = new Float64Array(BLOCK);
  private filled = 0;
  private refresh: number;
  private calmBlocks = 0;
  private calmNeeded = CALM_BLOCKS;
  /** Blocks since the last step up, or -1 when no try is being judged. */
  private trying = -1;
  private current: number;

  constructor(o: { min?: number; max?: number; refreshMs?: number } = {}) {
    this.min = o.min ?? 0.6;
    this.max = o.max ?? 1;
    this.refresh = Math.max(FASTEST_REFRESH_MS, o.refreshMs ?? FASTEST_REFRESH_MS);
    this.current = this.max;
  }

  get scale(): number {
    return this.current;
  }

  /** The display interval the scaler currently judges frames by, in ms. */
  get refreshMs(): number {
    return this.refresh;
  }

  /** Feed one measured frame time; returns the scale to render the next frame at. */
  update(frameMs: number): number {
    this.block[this.filled++] = frameMs;
    if (this.filled === BLOCK) {
      this.filled = 0;
      this.judge();
    }
    return this.current;
  }

  private judge(): void {
    const sorted = Float64Array.from(this.block).sort();
    const fast = sorted[Math.floor(BLOCK * 0.1)];
    const median = sorted[BLOCK >> 1];
    let sum = 0;
    for (let i = 0; i < BLOCK; i++) sum += sorted[i];

    // The display got faster (Low Power Mode ended), or the interval was overestimated.
    if (fast < this.refresh * 0.8) this.refresh = Math.max(FASTEST_REFRESH_MS, fast);

    let slowFrames = 0;
    for (let i = 0; i < BLOCK; i++) if (sorted[i] > this.refresh * SLOW_FRAME) slowFrames++;
    const slow = slowFrames >= SLOW_FRAMES || sum / BLOCK > this.refresh * SLOW_MEAN;

    if (!slow) {
      if (this.trying >= 0 && ++this.trying >= HOLD_BLOCKS) {
        this.trying = -1;
        this.calmNeeded = CALM_BLOCKS;
      }
      if (this.current < this.max && ++this.calmBlocks >= this.calmNeeded) {
        this.step(STEP);
        this.trying = 0;
      }
      return;
    }

    this.calmBlocks = 0;
    if (this.current <= this.min) {
      // Nothing left to lower. A steady rate here is the display's own: judge by it from now on.
      if (fast >= median * STEADY) this.refresh = median;
      return;
    }
    if (this.trying >= 0) {
      this.trying = -1;
      this.calmNeeded = Math.min(MAX_CALM_BLOCKS, this.calmNeeded * 2);
    }
    this.step(-STEP);
  }

  private step(delta: number): void {
    // Round to 2 decimals so repeated 0.05 steps land exactly on min/max.
    const next = Math.round((this.current + delta) * 100) / 100;
    this.current = Math.min(this.max, Math.max(this.min, next));
    this.calmBlocks = 0;
  }
}

/**
 * Estimates the display's refresh interval from frame times taken while nothing is rendered.
 * Hitches only make frames longer, so a low percentile is the interval.
 */
export class RefreshEstimator {
  private readonly samples: number[] = [];

  push(frameMs: number): void {
    if (this.samples.length < 240) this.samples.push(frameMs);
  }

  /** Interval in ms, or `undefined` with too few frames to tell. */
  get intervalMs(): number | undefined {
    if (this.samples.length < 10) return undefined;
    const sorted = [...this.samples].sort((a, b) => a - b);
    return sorted[Math.floor(sorted.length * 0.25)];
  }
}
