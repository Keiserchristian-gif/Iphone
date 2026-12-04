import type { Vec2 } from '../sim/navGrid';
import type { AbilityId } from '../sim/types';

/** What the player asked for since the last read(). */
export interface InputFrame {
  /** x right, z up the screen (away from the camera); length <= 1. */
  move: Vec2;
  /** Radians gathered since the last read; positive = swipe/drag to the right. */
  cameraYawDelta: number;
  /** Abilities pressed since the last read, once per press. */
  pressed: AbilityId[];
  /** A short tap on the world (CSS px), once. */
  tap: { x: number; y: number } | null;
}

export interface InputSource {
  read(): InputFrame;
  dispose(): void;
}

/** Camera radians per CSS px of swipe or mouse drag. */
export const CAMERA_RAD_PER_PX = 0.006;

export const emptyFrame = (): InputFrame => ({ move: { x: 0, z: 0 }, cameraYawDelta: 0, pressed: [], tap: null });

export function isEmptyFrame(f: InputFrame): boolean {
  return f.move.x === 0 && f.move.z === 0 && f.cameraYawDelta === 0 && f.pressed.length === 0 && f.tap === null;
}

/** Combines two sources: moves add (length clamped to 1), the rest accumulates. */
export function mergeFrames(a: InputFrame, b: InputFrame): InputFrame {
  let x = a.move.x + b.move.x;
  let z = a.move.z + b.move.z;
  const len = Math.hypot(x, z);
  if (len > 1) {
    x /= len;
    z /= len;
  }
  return {
    move: { x, z },
    cameraYawDelta: a.cameraYawDelta + b.cameraYawDelta,
    pressed: [...a.pressed, ...b.pressed],
    tap: a.tap ?? b.tap,
  };
}
