import { describe, expect, it } from 'vitest';
import {
  CAMERA_DISTANCE, CAMERA_FOV, CAMERA_PITCH, CAMERA_YAW, LOOK_HEIGHT, createTopDownCamera, punchCamera, shakeCamera, snapTopDownCamera,
  topDownCamera,
} from '../../src/game/followCamera';
import { stickToWorld } from '../../src/sim/abilities';
import type { Vec3 } from '../../src/render/thirdPersonCamera';

const ORIGIN: Vec3 = { x: 0, y: 0, z: 0 };
const dist3 = (a: Vec3, b: Vec3) => Math.hypot(a.x - b.x, a.y - b.y, a.z - b.z);

describe('top-down camera', () => {
  it('looks down at 55° from ~10.6 m, centred on the hero', () => {
    const s = createTopDownCamera(ORIGIN);
    const p = topDownCamera(s, ORIGIN, 1 / 60);
    expect(p.lookAt).toEqual({ x: 0, y: LOOK_HEIGHT, z: 0 });
    expect(dist3(p.position, p.lookAt)).toBeCloseTo(CAMERA_DISTANCE, 6);
    const pitch = Math.atan2(p.position.y - p.lookAt.y, Math.hypot(p.position.x - p.lookAt.x, p.position.z - p.lookAt.z));
    expect((pitch * 180) / Math.PI).toBeCloseTo(55, 4);
    expect(p.position.z).toBeGreaterThan(0); // on the +z side, looking towards -z
    expect(Math.abs(p.position.x)).toBeLessThan(1e-9);
  });

  it('shows about 15-16 m of ground across on a phone in landscape', () => {
    const aspect = 932 / 430;
    const across = 2 * CAMERA_DISTANCE * Math.tan(((CAMERA_FOV / 2) * Math.PI) / 180) * aspect;
    expect(across).toBeGreaterThan(15);
    expect(across).toBeLessThan(16.5);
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
