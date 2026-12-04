const SLOW_WINDOW = 60;
const CALM_FRAMES = 120;
const SLOW_MARGIN = 0.7;
const STEP = 0.05;

/**
 * Dynamic resolution: lowers the render scale when frames exceed the budget and tries the next higher
 * scale again after a calm stretch. Under vsync a frame never gets faster than the display interval,
 * so "calm" means "not slow", not "faster than the budget". Each time a step up has to be taken back
 * straight away, the calm stretch required before the next try doubles, so the scale settles instead
 * of flipping between two values.
 */
export class ResolutionScaler {
  private readonly min: number;
  private readonly max: number;
  private readonly budgetMs: number;
  private readonly window = new Float64Array(SLOW_WINDOW);
  private filled = 0;
  private head = 0;
  private sum = 0;
  private calmStreak = 0;
  private calmNeeded = CALM_FRAMES;
  private lastStepWasUp = false;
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
      if (this.lastStepWasUp) this.calmNeeded *= 2; // the higher scale did not hold: wait longer next time
      this.step(-STEP);
    } else if (this.current < this.max && ++this.calmStreak >= this.calmNeeded) {
      this.step(STEP);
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
    this.calmStreak = 0;
    this.lastStepWasUp = delta > 0;
  }
}
