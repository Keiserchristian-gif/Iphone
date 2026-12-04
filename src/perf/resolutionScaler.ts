const SLOW_WINDOW = 60;
const FAST_FRAMES = 120;
const SLOW_MARGIN = 0.7;
const FAST_MARGIN = 2;
const STEP = 0.05;

/** Dynamic resolution: lowers the render scale when frames exceed the budget, recovers when well under it. */
export class ResolutionScaler {
  private readonly min: number;
  private readonly max: number;
  private readonly budgetMs: number;
  private readonly window = new Float64Array(SLOW_WINDOW);
  private filled = 0;
  private head = 0;
  private sum = 0;
  private fastStreak = 0;
  private current: number;

  constructor(o: { min?: number; max?: number; budgetMs?: number } = {}) {
    this.min = o.min ?? 0.6;
    this.max = o.max ?? 1;
    this.budgetMs = o.budgetMs ?? 16;
    this.current = this.max;
  }

  get scale(): number {
    return this.current;
  }

  update(frameMs: number): number {
    if (this.filled === SLOW_WINDOW) this.sum -= this.window[this.head];
    else this.filled++;
    this.window[this.head] = frameMs;
    this.sum += frameMs;
    this.head = (this.head + 1) % SLOW_WINDOW;

    if (this.filled < SLOW_WINDOW) return this.current;
    const avg = this.sum / SLOW_WINDOW;

    if (avg > this.budgetMs + SLOW_MARGIN) {
      this.step(-STEP);
    } else if (avg < this.budgetMs - FAST_MARGIN) {
      if (++this.fastStreak >= FAST_FRAMES) this.step(STEP);
    } else {
      this.fastStreak = 0;
    }
    return this.current;
  }

  private step(delta: number): void {
    // Round to 2 decimals so repeated 0.05 steps land exactly on min/max.
    const next = Math.round((this.current + delta) * 100) / 100;
    this.current = Math.min(this.max, Math.max(this.min, next));
    this.filled = 0;
    this.head = 0;
    this.sum = 0;
    this.fastStreak = 0;
  }
}
