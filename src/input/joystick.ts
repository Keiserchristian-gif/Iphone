import type { Vec2 } from '../sim/navGrid';

/** Finger travel, in CSS px, that counts as full deflection (Runenmark's 52 px ring). */
export const FULL_DEFLECTION_PX = 52;
/** Finger travel, in CSS px, below which the stick reads zero (0.14 of full deflection). */
export const DEAD_ZONE_PX = 0.14 * FULL_DEFLECTION_PX;

/**
 * Floating virtual stick: the base sits wherever the finger landed. `value` is x right, z up on the
 * screen (up = +z, "away from the camera"; the camera never turns, so the stick is screen-relative), length <= 1.
 */
export class Joystick {
  private originX = 0;
  private originY = 0;
  private dx = 0;
  private dy = 0;
  private down = false;

  get active(): boolean {
    return this.down;
  }

  start(x: number, y: number): void {
    this.originX = x;
    this.originY = y;
    this.dx = 0;
    this.dy = 0;
    this.down = true;
  }

  move(x: number, y: number): void {
    if (!this.down) return;
    this.dx = x - this.originX;
    this.dy = y - this.originY;
  }

  end(): void {
    this.down = false;
    this.dx = 0;
    this.dy = 0;
  }

  /** Where the base was put down, in the coordinates given to start(). */
  get origin(): { x: number; y: number } {
    return { x: this.originX, y: this.originY };
  }

  /** The finger's offset from the base, clamped to the full-deflection radius (for drawing the knob). */
  get offset(): { x: number; y: number } {
    const len = Math.hypot(this.dx, this.dy);
    const k = len > FULL_DEFLECTION_PX ? FULL_DEFLECTION_PX / len : 1;
    return { x: this.dx * k, y: this.dy * k };
  }

  get value(): Vec2 {
    const len = Math.hypot(this.dx, this.dy);
    if (!this.down || len < DEAD_ZONE_PX) return { x: 0, z: 0 };
    const m = Math.min(1, len / FULL_DEFLECTION_PX);
    return { x: (this.dx / len) * m + 0, z: (-this.dy / len) * m + 0 };
  }
}
