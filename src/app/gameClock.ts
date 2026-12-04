/** Longest step the game takes in one frame, in seconds; a longer gap (slow frame, hidden tab) is cut to this. */
const MAX_DT = 0.1;

/**
 * Game time as the simulation sees it: seconds that advance with the frames that were shown, and
 * stand still while the game is paused (hidden tab, "rotate your phone" overlay). Pure TypeScript.
 */
export class GameClock {
  private previous: number | null = null;
  private paused = false;
  private seconds = 0;

  /** Accumulated game seconds; does not jump over a pause. */
  get time(): number {
    return this.seconds;
  }

  /** Seconds (0..0.1) since the previous tick for the frame ending at `nowMs`; 0 for the first frame and while paused. */
  tick(nowMs: number): number {
    if (this.paused) return 0;
    const previous = this.previous;
    this.previous = nowMs;
    if (previous === null) return 0;
    const dt = Math.min(MAX_DT, Math.max(0, (nowMs - previous) / 1000));
    this.seconds += dt;
    return dt;
  }

  pause(): void {
    this.paused = true;
  }

  /** Continues from `nowMs`: the time spent paused is not part of the next step. */
  resume(nowMs: number): void {
    this.paused = false;
    this.previous = nowMs;
  }
}
