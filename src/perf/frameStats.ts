const WINDOW = 120;
const MAX_FRAME_MS = 100;

/**
 * Frame time as the perf code should see it. A tab that was in the background reports its whole
 * absence as one frame; capped, it cannot trigger a resolution drop or skew the average.
 */
export function clampFrameMs(ms: number, max = MAX_FRAME_MS): number {
  return Math.min(max, Math.max(0, ms));
}

/** Rolling window over the last 120 frame times (ms). */
export class FrameStats {
  private readonly buf = new Float64Array(WINDOW);
  private count = 0;
  private head = 0;

  push(ms: number): void {
    this.buf[this.head] = ms;
    this.head = (this.head + 1) % WINDOW;
    if (this.count < WINDOW) this.count++;
  }

  get avgMs(): number {
    if (this.count === 0) return 0;
    let sum = 0;
    for (let i = 0; i < this.count; i++) sum += this.buf[i];
    return sum / this.count;
  }

  get fps(): number {
    const avg = this.avgMs;
    return avg > 0 ? 1000 / avg : 0;
  }

  get worstMs(): number {
    let worst = 0;
    for (let i = 0; i < this.count; i++) if (this.buf[i] > worst) worst = this.buf[i];
    return worst;
  }
}
