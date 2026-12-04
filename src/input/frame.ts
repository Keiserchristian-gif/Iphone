import type { Vec2 } from '../sim/navGrid';
import type { AbilityId } from '../sim/types';

/** What the player asked for since the last read(). */
export interface InputFrame {
  /** x right, z up the screen (away from the camera); length <= 1. */
  move: Vec2;
  /** The basic attack is held now, or was pressed since the last read (a tap still swings once). */
  attack: boolean;
  /** Abilities pressed since the last read, once per press. */
  pressed: AbilityId[];
}

export interface InputSource {
  read(): InputFrame;
  dispose(): void;
}

export const emptyFrame = (): InputFrame => ({ move: { x: 0, z: 0 }, attack: false, pressed: [] });

export function isEmptyFrame(f: InputFrame): boolean {
  return f.move.x === 0 && f.move.z === 0 && !f.attack && f.pressed.length === 0;
}

/** Combines two sources: moves add (length clamped to 1), attack is held when either holds it, presses add up. */
export function mergeFrames(a: InputFrame, b: InputFrame): InputFrame {
  let x = a.move.x + b.move.x;
  let z = a.move.z + b.move.z;
  const len = Math.hypot(x, z);
  if (len > 1) {
    x /= len;
    z /= len;
  }
  return { move: { x, z }, attack: a.attack || b.attack, pressed: [...a.pressed, ...b.pressed] };
}
