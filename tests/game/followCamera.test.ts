import { describe, expect, it } from 'vitest';
import { createFollowCamera, followCamera, MIN_BOOM, type WallTest } from '../../src/game/followCamera';
import { stickToWorld } from '../../src/sim/abilities';
import type { Vec3 } from '../../src/render/thirdPersonCamera';

const ORIGIN: Vec3 = { x: 0, y: 0, z: 0 };
const forward = (p: { position: Vec3; lookAt: Vec3 }) => {
  const dx = p.lookAt.x - p.position.x, dz = p.lookAt.z - p.position.z;
  const l = Math.hypot(dx, dz);
  return { x: dx / l, z: dz / l };
};
const dist3 = (a: Vec3, b: Vec3) => Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);

describe('followCamera', () => {
  it('yawDelta 0.5 turns the yaw by 0.5, and a swipe to the right turns the view to the right', () => {
    const s = createFollowCamera(0);
    const before = followCamera(s, ORIGIN, { yawDelta: 0 }, 1 / 60);
    const after = followCamera(s, ORIGIN, { yawDelta: 0.5 }, 1 / 60);
    expect(Math.abs(after.yaw - before.yaw)).toBeCloseTo(0.5, 6);
    // Sign: positive yawDelta (swipe / drag right, E) decreases cameraYaw.
    expect(after.yaw).toBeCloseTo(-0.5, 6);
    // The view turned right: the new forward points to the right of the old one
    // (right of forward (fx, fz) is (-fz, fx) in x/z seen from above with +y up... i.e. (cos yaw, -sin yaw) at yaw 0 = +x).
    const f0 = forward(before), f1 = forward(after);
    const right0 = { x: -f0.z, z: f0.x };
    expect(right0.x).toBeCloseTo(1, 6); // yaw 0 looks along -z; its right is +x
    expect(f1.x * right0.x + f1.z * right0.z).toBeGreaterThan(0.4);
  });

  it('stick up always moves the hero away from the camera, whatever the yaw', () => {
    for (const yaw of [0, 0.7, Math.PI / 2, 2, -2.5, Math.PI]) {
      const s = createFollowCamera(yaw);
      const p = followCamera(s, ORIGIN, { yawDelta: 0 }, 1 / 60);
      const f = forward(p);
      const { dir } = stickToWorld({ x: 0, z: 1 }, p.yaw);
      expect(dir.x).toBeCloseTo(f.x, 6);
      expect(dir.z).toBeCloseTo(f.z, 6);
      // and stick right moves it to the right on screen
      const right = stickToWorld({ x: 1, z: 0 }, p.yaw).dir;
      expect(right.x).toBeCloseTo(-f.z, 6);
      expect(right.z).toBeCloseTo(f.x, 6);
    }
  });

  it('sits where cameraPose puts it: 6 m boom, 2.6 m up, looking at the shoulder', () => {
    const s = createFollowCamera(0);
    const p = followCamera(s, { x: 1, y: 2, z: 3 }, { yawDelta: 0 }, 1 / 60);
    expect(p.position.x).toBeCloseTo(1, 6);
    expect(p.position.y).toBeCloseTo(4.6, 6);
    expect(p.position.z).toBeCloseTo(3 + 6 * Math.cos(-0.28), 6);
    expect(p.lookAt).toEqual({ x: 1, y: 3.6, z: 3 });
  });

  it('a wall 3 m behind the hero pulls the camera in to between 2.5 and 3 m', () => {
    // Wall test stub: the plane z = 3 (behind the hero at yaw 0).
    const wall: WallTest = (from, to) => {
      if (to.z <= 3) return null;
      const t = (3 - from.z) / (to.z - from.z);
      return t * dist3(from, to);
    };
    const s = createFollowCamera(0, wall);
    const p = followCamera(s, ORIGIN, { yawDelta: 0 }, 1 / 60);
    const d = dist3(p.position, p.lookAt);
    expect(d).toBeLessThanOrEqual(3);
    expect(d).toBeGreaterThanOrEqual(MIN_BOOM);
    expect(MIN_BOOM).toBe(2.5);
    expect(p.position.z).toBeLessThan(3);
    // A wall closer than the minimum still leaves 2.5 m.
    const close: WallTest = () => 0.5;
    const q = followCamera(createFollowCamera(0, close), ORIGIN, { yawDelta: 0 }, 1 / 60);
    expect(dist3(q.position, q.lookAt)).toBeCloseTo(MIN_BOOM, 6);
  });

  it('after the wall is gone the camera eases back out instead of jumping', () => {
    let wallOn = true;
    const wall: WallTest = () => (wallOn ? 2.6 : null);
    const s = createFollowCamera(0, wall);
    const a = followCamera(s, ORIGIN, { yawDelta: 0 }, 1 / 60);
    wallOn = false;
    const b = followCamera(s, ORIGIN, { yawDelta: 0 }, 1 / 60);
    expect(dist3(b.position, b.lookAt)).toBeGreaterThan(dist3(a.position, a.lookAt));
    expect(dist3(b.position, b.lookAt)).toBeLessThan(3);
    for (let i = 0; i < 300; i++) followCamera(s, ORIGIN, { yawDelta: 0 }, 1 / 60);
    const c = followCamera(s, ORIGIN, { yawDelta: 0 }, 1 / 60);
    expect(dist3(c.position, c.lookAt)).toBeCloseTo(Math.hypot(6 * Math.cos(-0.28), 1), 6);
  });

  it('eases behind a running hero once the camera was left alone for 1.5 s, at most 1.5 rad/s', () => {
    const s = createFollowCamera(0);
    // Hero runs along +x at 4.5 m/s; behind him is yaw -pi/2. Camera starts 90 deg off... use 60 deg off.
    const heroYaw = Math.PI / 2 + Math.PI / 3; // facing: behind = heroYaw + pi
    const behind = heroYaw + Math.PI - 2 * Math.PI; // wrapped to (-pi, pi]
    const dt = 1 / 60;
    let p = followCamera(s, ORIGIN, { yawDelta: 0, heroYaw, heroSpeed: 4.5 }, dt);
    for (let t = dt; t < 1.45; t += dt) p = followCamera(s, ORIGIN, { yawDelta: 0, heroYaw, heroSpeed: 4.5 }, dt);
    expect(p.yaw).toBeCloseTo(0, 6); // not yet
    let prev = p.yaw;
    for (let t = 0; t < 0.5; t += dt) {
      p = followCamera(s, ORIGIN, { yawDelta: 0, heroYaw, heroSpeed: 4.5 }, dt);
      expect(Math.abs(p.yaw - prev)).toBeLessThanOrEqual(1.5 * dt + 1e-9);
      prev = p.yaw;
    }
    expect(Math.abs(p.yaw)).toBeGreaterThan(0.2);
    for (let t = 0; t < 3; t += dt) p = followCamera(s, ORIGIN, { yawDelta: 0, heroYaw, heroSpeed: 4.5 }, dt);
    expect(p.yaw).toBeCloseTo(behind, 3);
  });

  it('does not ease while the player turns the camera, nor for a standing hero, nor a hero running at the camera', () => {
    const dt = 1 / 60;
    const turning = createFollowCamera(0);
    let p = followCamera(turning, ORIGIN, { yawDelta: 0 }, dt);
    // A small turn every second keeps the 1.5 s timer from running out.
    for (let i = 1; i <= 180; i++) p = followCamera(turning, ORIGIN, { yawDelta: i % 60 === 0 ? 0.001 : 0, heroYaw: 1, heroSpeed: 4.5 }, dt);
    expect(p.yaw).toBeCloseTo(-0.003, 9);

    const standing = createFollowCamera(0);
    for (let t = 0; t < 3; t += dt) p = followCamera(standing, ORIGIN, { yawDelta: 0, heroYaw: 1, heroSpeed: 0 }, dt);
    expect(p.yaw).toBe(0);

    const towards = createFollowCamera(0); // camera at +z; hero runs to +z, i.e. at the camera
    for (let t = 0; t < 3; t += dt) p = followCamera(towards, ORIGIN, { yawDelta: 0, heroYaw: 0, heroSpeed: 4.5 }, dt);
    expect(p.yaw).toBe(0);
  });
});
