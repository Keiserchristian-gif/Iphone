const MAX_FRAME_MS = 100;

/**
 * Frame time as the perf code should see it: never negative and capped, so one long frame cannot
 * dominate an average.
 */
export function clampFrameMs(ms: number, max = MAX_FRAME_MS): number {
  return Math.min(max, Math.max(0, ms));
}

/**
 * Turns animation-frame timestamps into frame times that are fit to judge performance by.
 * Frames that say nothing about the steady state are reported as `null` and must not reach the
 * frame statistics or the resolution scaler: the first frame, the frame after a pause (tab or app
 * in the background, portrait overlay) and the warm-up frames after a scene was built, in which
 * shaders compile and textures upload.
 */
export class FrameClock {
  private previous: number | null = null;
  private skip = 0;

  /**
   * Forget the last timestamp: the next frame only sets a new baseline, and `warmupFrames` further
   * frames are not measured either. Call on resume and after building a scene.
   */
  restart(warmupFrames = 0): void {
    this.previous = null;
    this.skip = Math.max(this.skip, warmupFrames);
  }

  /** Frame time in ms (clamped) for the frame ending at `now`, or `null` if it should not be measured. */
  tick(now: number): number | null {
    const previous = this.previous;
    this.previous = now;
    if (previous === null) return null;
    if (this.skip > 0) {
      this.skip--;
      return null;
    }
    return clampFrameMs(now - previous);
  }
}
