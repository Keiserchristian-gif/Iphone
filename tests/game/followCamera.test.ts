import { describe, expect, it } from 'vitest';
import {
  CAMERA_DISTANCE, CAMERA_FOV, CAMERA_PITCH, CAMERA_YAW, FOLLOW_RATE, LOOK_AHEAD, LOOK_HEIGHT, createTopDownCamera, punchCamera, shakeCamera, snapTopDownCamera,
  topDownCamera,
} from '../../src/game/followCamera';
import { stickToWorld } from '../../src/sim/abilities';
import type { Vec3 } from '../../src/render/thirdPersonCamera';

const ORIGIN: Vec3 = { x: 0, y: 0, z: 0 };
const dist3 = (a: Vec3, b: Vec3) => Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);

describe('top-down camera', () => {
  it('looks down at 42° from ~7.2 m, centred on the hero', () => {
    const s = createTopDownCamera(ORIGIN);
    const p = topDownCamera(s, ORIGIN, 1 / 60);
    expect(p.lookAt).toEqual({ x: 0, y: LOOK_HEIGHT, z: 0 });
    expect(dist3(p.position, p.lookAt)).toBeCloseTo(CAMERA_DISTANCE, 6);
    const pitch = Math.atan2(p.position.y - p.lookAt.y, Math.hypot(p.position.x - p.lookAt.x, p.position.z - p.lookAt.z));
    expect((pitch * 180) / Math.PI).toBeCloseTo(42, 4);
    expect(p.position.z).toBeGreaterThan(0); // on the +z side, looking towards -z
    expect(Math.abs(p.position.x)).toBeLessThan(1e-9);
  });

  it('shows about 12-14 m across on a phone in landscape, so the hero is big enough to read', () => {
    const aspect = 932 / 430;
    const across = 2 * CAMERA_DISTANCE * Math.tan(((CAMERA_FOV / 2) * Math.PI) / 180) * aspect;
    expect(across).toBeGreaterThan(12);
    expect(across).toBeLessThan(14);
  });

  it('leads the hero by LOOK_AHEAD in the way he runs, and not after a teleport', () => {
    const s = createTopDownCamera(ORIGIN);
    let p = topDownCamera(s, ORIGIN, 1 / 60);
    for (let i = 1; i <= 180; i++) p = topDownCamera(s, { x: (i * 6) / 60, y: 0, z: 0 }, 1 / 60);
    // At a steady 6 m/s the focus trails its target by speed / FOLLOW_RATE.
    expect(p.lookAt.x - 18).toBeCloseTo(LOOK_AHEAD - 6 / FOLLOW_RATE, 1);
    const t = createTopDownCamera(ORIGIN);
    const q = topDownCamera(t, { x: 30, y: 0, z: 0 }, 1 / 60);
    expect(t.ahead.x).toBe(0);
    expect(q.lookAt.x).toBeLessThan(30);
  });

  it('follows with 1 - exp(-10 dt) and never turns', () => {
    const s = createTopDownCamera(ORIGIN);
    const p = topDownCamera(s, { x: 4, y: 0, z: 0 }, 0.1);
    expect(p.lookAt.x).toBeCloseTo(4 * (1 - Math.exp(-1)), 6);
    for (let i = 0; i < 120; i++) topDownCamera(s, { x: 4, y: 0, z: -3 }, 1 / 60);
    const q = topDownCamera(s, { x: 4, y: 0, z: -3 }, 1 / 60);
    expect(q.lookAt.x).toBeCloseTo(4, 3);
    expect(q.lookAt.z).toBeCloseTo(-3, 3);
    expect(q.position.x - q.lookAt.x).toBeCloseTo(0, 6);
    expect(q.position.z - q.lookAt.z).toBeCloseTo(CAMERA_DISTANCE * Math.cos(CAMERA_PITCH), 6);
  });

  it('the stick is screen-relative: up = away from the camera (-z), right = +x', () => {
    expect(stickToWorld({ x: 0, z: 1 }, CAMERA_YAW).dir.z).toBeCloseTo(-1, 6);
    expect(stickToWorld({ x: 1, z: 0 }, CAMERA_YAW).dir.x).toBeCloseTo(1, 6);
  });

  it('snap puts the focus on the hero at once', () => {
    const s = createTopDownCamera(ORIGIN);
    snapTopDownCamera(s, { x: -9, y: 1, z: 2 });
    const p = topDownCamera(s, { x: -9, y: 1, z: 2 }, 1 / 60);
    expect(p.lookAt).toEqual({ x: -9, y: 1 + LOOK_HEIGHT, z: 2 });
  });

  it('a shake offsets the view and dies out within half a second; a punch moves the camera in and back', () => {
    const s = createTopDownCamera(ORIGIN);
    shakeCamera(s, 0.6);
    let moved = 0;
    for (let i = 0; i < 6; i++) moved = Math.max(moved, Math.abs(topDownCamera(s, ORIGIN, 1 / 60).lookAt.x));
    expect(moved).toBeGreaterThan(0.01);
    for (let i = 0; i < 30; i++) topDownCamera(s, ORIGIN, 1 / 60);
    const calm = topDownCamera(s, ORIGIN, 1 / 60);
    expect(calm.lookAt.x).toBeCloseTo(0, 9);

    punchCamera(s, 1);
    const near = topDownCamera(s, ORIGIN, 1 / 60);
    expect(dist3(near.position, near.lookAt)).toBeLessThan(CAMERA_DISTANCE * 0.96);
    for (let i = 0; i < 30; i++) topDownCamera(s, ORIGIN, 1 / 60);
    const back = topDownCamera(s, ORIGIN, 1 / 60);
    expect(dist3(back.position, back.lookAt)).toBeCloseTo(CAMERA_DISTANCE, 6);
  });
});
