import type { Vec3 } from '../render/thirdPersonCamera';

/**
 * Runenmark's camera: a fixed 3/4 view from above, never turned. Yaw 0 puts the camera on the +z side
 * looking towards -z, so the grotto's long axis (x, from the beach to the camp) runs across the screen
 * and the stick is screen-relative: stick right = +x = right on screen.
 */
export const CAMERA_YAW = 0;
const OV = (globalThis as any).__camOverride ?? {};
/** Downward tilt of the view (rad, 42°): low enough to see the hero's figure and what lies ahead. */
export const CAMERA_PITCH = ((OV.pitch ?? 42) * Math.PI) / 180;
/** Vertical field of view (deg). With CAMERA_DISTANCE the hero is about a quarter of the screen's height. */
export const CAMERA_FOV = OV.fov ?? 45;
/** From the camera to the point it looks at (m). */
export const CAMERA_DISTANCE = OV.dist ?? 7.2;
/** The point looked at is this far above the hero's feet (m): the hero sits in the middle of the screen. */
export const LOOK_HEIGHT = OV.look ?? 1.0;
/** The view leads the hero by up to this far (m) in the direction he runs, eased by LOOK_AHEAD_RATE. */
export const LOOK_AHEAD = OV.ahead ?? 1.2;
const LOOK_AHEAD_RATE = 3;
/** Below this speed (m/s) the look-ahead shrinks in proportion; at or above it, it is full. */
const LOOK_AHEAD_SPEED = 3;
/** The look-at point follows the hero with `1 - exp(-FOLLOW_RATE * dt)` per frame. */
export const FOLLOW_RATE = 10;
/** Shake: trauma (0..1) falls by this per second; the offset is trauma² × SHAKE_AMPLITUDE (m). */
const SHAKE_DECAY = 3.2;
const SHAKE_AMPLITUDE = 0.32;
/** Zoom punch: the boom is shortened by `punch` × this share, the punch falling by PUNCH_DECAY per second. */
const PUNCH_SHARE = 0.07;
const PUNCH_DECAY = 6;
/** The boom eases to `zoomTarget` × CAMERA_DISTANCE at this rate (1/s): pulled back for the boss. */
const ZOOM_RATE = 1.8;

export interface TopDownCameraState {
  /** The smoothed point the camera looks at (hero's feet + LOOK_HEIGHT). */
  focus: Vec3;
  /** Shake, 0..1. */
  trauma: number;
  /** Zoom punch, 0..1. */
  punch: number;
  /** Seconds the camera has run (drives the shake noise). */
  time: number;
  /** The smoothed look-ahead offset (m, on the ground plane). */
  ahead: { x: number; z: number };
  /** The hero's position at the last frame (for his speed). */
  last: { x: number; z: number };
  /** Boom length factor (1 = CAMERA_DISTANCE), easing to `zoomTarget` (set it; the boss fight pulls back). */
  zoom: number;
  zoomTarget: number;
}

export function createTopDownCamera(hero: Vec3): TopDownCameraState {
  return {
    focus: { x: hero.x, y: hero.y + LOOK_HEIGHT, z: hero.z }, trauma: 0, punch: 0, time: 0, ahead: { x: 0, z: 0 }, last: { x: hero.x, z: hero.z },
    zoom: 1, zoomTarget: 1,
  };
}

/** Puts the camera on the hero at once (start, respawn, restart). */
export function snapTopDownCamera(state: TopDownCameraState, hero: Vec3): void {
  state.focus = { x: hero.x, y: hero.y + LOOK_HEIGHT, z: hero.z };
  state.trauma = 0;
  state.punch = 0;
  state.ahead.x = state.ahead.z = 0;
  state.last.x = hero.x;
  state.last.z = hero.z;
  state.zoom = state.zoomTarget;
}

/** Adds shake (a hit lands: ~0.15, a crit ~0.3, the hero is hit ~0.35); capped at 1. */
export function shakeCamera(state: TopDownCameraState, amount: number): void {
  state.trauma = Math.min(1, state.trauma + amount);
}

/** A short zoom towards the hero (crits, the demon slam). */
export function punchCamera(state: TopDownCameraState, amount: number): void {
  state.punch = Math.max(state.punch, Math.min(1, amount));
}

/** Smooth noise in -1..1 from a few sines (no allocation, deterministic in `t`). */
const wobble = (t: number, seed: number): number =>
  (Math.sin(t * 37.1 + seed * 1.7) * 0.6 + Math.sin(t * 61.7 + seed * 4.3) * 0.4) * (0.75 + 0.25 * Math.sin(t * 13.3 + seed));

/**
 * The camera for one frame: the look-at point eases towards the hero's feet + LOOK_HEIGHT, the camera
 * stands CAMERA_DISTANCE behind it along the fixed yaw and pitch (shortened by a zoom punch), and a
 * shake offsets both by the same small amount (the view shifts, it does not swing).
 */
export function topDownCamera(state: TopDownCameraState, hero: Vec3, dt: number): { position: Vec3; lookAt: Vec3 } {
  const step = dt > 0 ? dt : 0;
  state.time += step;
  const k = 1 - Math.exp(-FOLLOW_RATE * step);
  // Look-ahead: the way the hero ran this frame, scaled by his speed, eased in and out.
  if (step > 0) {
    const vx = (hero.x - state.last.x) / step, vz = (hero.z - state.last.z) / step;
    const speed = Math.hypot(vx, vz);
    const lead = speed > 1e-3 && speed < 40 ? (LOOK_AHEAD * Math.min(1, speed / LOOK_AHEAD_SPEED)) / speed : 0; // >40 m/s: a teleport
    const ka = 1 - Math.exp(-LOOK_AHEAD_RATE * step);
    state.ahead.x += (vx * lead - state.ahead.x) * ka;
    state.ahead.z += (vz * lead - state.ahead.z) * ka;
  }
  state.last.x = hero.x;
  state.last.z = hero.z;
  const f = state.focus;
  f.x += (hero.x + state.ahead.x - f.x) * k;
  f.y += (hero.y + LOOK_HEIGHT - f.y) * k;
  f.z += (hero.z + state.ahead.z - f.z) * k;

  const shake = state.trauma * state.trauma * SHAKE_AMPLITUDE;
  const sx = shake * wobble(state.time, 1), sy = shake * wobble(state.time, 2) * 0.5, sz = shake * wobble(state.time, 3);
  state.trauma = Math.max(0, state.trauma - SHAKE_DECAY * step);

  state.zoom += (state.zoomTarget - state.zoom) * (1 - Math.exp(-ZOOM_RATE * step));
  const boom = CAMERA_DISTANCE * state.zoom * (1 - PUNCH_SHARE * state.punch);
  state.punch = Math.max(0, state.punch - PUNCH_DECAY * step);
  const ground = boom * Math.cos(CAMERA_PITCH);
  return {
    position: {
      x: f.x + Math.sin(CAMERA_YAW) * ground + sx,
      y: f.y + boom * Math.sin(CAMERA_PITCH) + sy,
      z: f.z + Math.cos(CAMERA_YAW) * ground + sz,
    },
    lookAt: { x: f.x + sx, y: f.y + sy, z: f.z + sz },
  };
}
