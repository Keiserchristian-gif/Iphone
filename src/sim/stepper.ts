import { TICK, type Command } from './types';
import type { World } from './world';

/** Runs whole fixed ticks for a frame delta; remainder beyond maxSteps is discarded. */
export class Stepper {
  private acc = 0;
  constructor(private world: World, private maxSteps = 5) {}

  /** Returns interpolation alpha in [0, 1). */
  advance(dt: number, cmd: Command): number {
    if (!(dt > 0)) dt = 0; // also covers NaN
    this.acc += dt;
    let n = 0;
    while (this.acc >= TICK - 1e-9 && n < this.maxSteps) {
      this.world.step(cmd);
      this.acc -= TICK;
      n++;
    }
    if (this.acc >= TICK - 1e-9) this.acc = 0;
    this.acc = Math.max(0, this.acc);
    return Math.min(this.acc / TICK, 0.999999);
  }
}
