import { cameraPose, type Vec3 } from '../render/thirdPersonCamera';
import { wrapPi } from '../sim/angles';

/** First hit on the walls along the segment `from` → `to`: distance from `from` in m, or null. */
export type WallTest = (from: Vec3, to: Vec3) => number | null;

/** Boom of the third-person camera (see `cameraPose`). */
const DISTANCE = 6;
const HEIGHT = 2.6;
const PITCH = -0.28;
/** Shoulder height the camera looks at (as in `cameraPose`). */
const SHOULDER = 1.6;
/** The camera never comes closer to the shoulder than this (m), even against a wall. */
export const MIN_BOOM = 2.5;
/** Space kept between the camera and a wall in front of it (m). */
const WALL_MARGIN = 0.3;
/** How fast a pulled-in boom grows back once the wall is gone (m/s). */
const BOOM_RELEASE = 4;
/** Seconds without a camera turn before the camera starts to swing behind a running hero. */
export const AUTO_FOLLOW_DELAY = 1.5;
/** Fastest swing behind the hero (rad/s), and how quickly it eases in (1/s of the remaining angle). */
export const AUTO_FOLLOW_RATE = 1.5;
const AUTO_FOLLOW_EASE = 2.5;
/** The hero counts as running from this speed (m/s; the run clip starts at 3 m/s). */
const AUTO_FOLLOW_SPEED = 3;
/** A hero running more than this far off the camera's view (rad) is not followed: running at the camera
 *  would otherwise swing it round and turn the camera-relative stick with it. */
const AUTO_FOLLOW_MAX_ANGLE = (100 * Math.PI) / 180;

export interface FollowCameraState {
  /** Camera yaw as the sim reads it (`Command.cameraYaw`): 0 = camera on +z looking towards -z. */
  yaw: number;
  /** Seconds since the player last turned the camera. */
  sinceTurn: number;
  /** Current boom length, shoulder to camera (m). */
  boom: number;
  walls: WallTest | null;
}

export interface FollowInput {
  /** Radians the player turned the camera this frame (InputFrame.cameraYawDelta; positive = swipe right). */
  yawDelta: number;
  /** Hero facing (sim yaw: facing = (sin, cos) in x/z). */
  heroYaw?: number;
  /** Hero speed as rendered (m/s). */
  heroSpeed?: number;
}

const FULL_BOOM = Math.hypot(DISTANCE * Math.cos(PITCH), HEIGHT - SHOULDER);

export function createFollowCamera(yaw: number, walls: WallTest | null = null): FollowCameraState {
  return { yaw: wrapPi(yaw), sinceTurn: 0, boom: FULL_BOOM, walls };
}

/**
 * The game camera for one frame. A swipe to the right turns the view to the right: positive `yawDelta`
 * decreases the yaw (with `cameraPose`, a larger yaw swings the camera towards +x, which turns the view
 * left). When the player has not turned the camera for 1.5 s and the hero runs, the yaw eases behind the
 * hero at up to 1.5 rad/s. A wall between the hero's shoulder and the camera pulls the camera in along the
 * boom (never closer than 2.5 m); it eases back out once the way is clear.
 */
export function followCamera(
  state: FollowCameraState,
  heroPos: Vec3,
  input: FollowInput,
  dt: number,
): { position: Vec3; lookAt: Vec3; yaw: number } {
  const step = dt > 0 ? dt : 0;
  if (input.yawDelta !== 0) {
    state.yaw = wrapPi(state.yaw - input.yawDelta);
    state.sinceTurn = 0;
  } else {
    state.sinceTurn += step;
  }

  if (state.sinceTurn >= AUTO_FOLLOW_DELAY && input.heroYaw !== undefined && (input.heroSpeed ?? 0) >= AUTO_FOLLOW_SPEED) {
    const diff = wrapPi(input.heroYaw + Math.PI - state.yaw);
    if (Math.abs(diff) <= AUTO_FOLLOW_MAX_ANGLE) {
      const rate = Math.min(AUTO_FOLLOW_RATE, AUTO_FOLLOW_EASE * Math.abs(diff));
      const turn = Math.min(Math.abs(diff), rate * step);
      state.yaw = wrapPi(state.yaw + Math.sign(diff) * turn);
    }
  }

  const full = cameraPose(heroPos, state.yaw, { distance: DISTANCE, height: HEIGHT, pitch: PITCH });
  const shoulder = full.lookAt;
  let allowed = FULL_BOOM;
  const hit = state.walls?.(shoulder, full.position) ?? null;
  if (hit !== null) allowed = Math.max(MIN_BOOM, Math.min(FULL_BOOM, hit - WALL_MARGIN));
  // In at once (never look through the wall), out gently.
  state.boom = allowed < state.boom ? allowed : Math.min(allowed, state.boom + BOOM_RELEASE * step);

  const k = state.boom / FULL_BOOM;
  return {
    position: {
      x: shoulder.x + (full.position.x - shoulder.x) * k,
      y: shoulder.y + (full.position.y - shoulder.y) * k,
      z: shoulder.z + (full.position.z - shoulder.z) * k,
    },
    lookAt: { x: shoulder.x, y: shoulder.y, z: shoulder.z },
    yaw: state.yaw,
  };
}
