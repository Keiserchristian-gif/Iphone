import { describe, expect, it } from 'vitest';
import { PerspectiveCamera } from 'three';
import { pickEntity } from '../../src/game/picking';

function camera(): PerspectiveCamera {
  const c = new PerspectiveCamera(50, 2, 0.1, 100);
  c.position.set(0, 1, 10);
  c.lookAt(0, 1, 0);
  c.updateMatrixWorld(true);
  return c;
}

describe('pickEntity', () => {
  const near = { id: 7, pos: { x: 0, y: 0, z: 0 }, radius: 0.6, height: 1.8 };
  const far = { id: 9, pos: { x: 0, y: 0, z: -5 }, radius: 0.6, height: 1.8 };

  it('a ray through the centre hits the nearer of two cylinders', () => {
    expect(pickEntity({ x: 0, y: 0 }, camera(), [far, near])).toBe(7);
    expect(pickEntity({ x: 0, y: 0 }, camera(), [near, far])).toBe(7);
  });

  it('a ray past both returns null', () => {
    expect(pickEntity({ x: 0.9, y: 0.9 }, camera(), [near, far])).toBeNull();
    expect(pickEntity({ x: 0, y: 0 }, camera(), [])).toBeNull();
  });

  it('respects the height and the radius of the cylinder', () => {
    const short = { id: 3, pos: { x: 0, y: 0, z: 0 }, radius: 0.6, height: 0.5 }; // top at 0.5, ray at y = 1
    expect(pickEntity({ x: 0, y: 0 }, camera(), [short])).toBeNull();
    const aside = { id: 4, pos: { x: 1.5, y: 0, z: 0 }, radius: 0.6, height: 2 };
    expect(pickEntity({ x: 0, y: 0 }, camera(), [aside])).toBeNull();
    const wide = { id: 5, pos: { x: 1.5, y: 0, z: 0 }, radius: 1.6, height: 2 };
    expect(pickEntity({ x: 0, y: 0 }, camera(), [wide])).toBe(5);
  });

  it('hits a cylinder through its top when looking down at it', () => {
    const c = new PerspectiveCamera(50, 2, 0.1, 100);
    c.position.set(0, 10, 0.01);
    c.lookAt(0, 0, 0);
    c.updateMatrixWorld(true);
    expect(pickEntity({ x: 0, y: 0 }, c, [{ id: 1, pos: { x: 0, y: 0, z: 0 }, radius: 0.5, height: 1 }])).toBe(1);
  });

  it('ignores cylinders behind the camera', () => {
    const behind = { id: 8, pos: { x: 0, y: 0, z: 14 }, radius: 0.6, height: 1.8 };
    expect(pickEntity({ x: 0, y: 0 }, camera(), [behind])).toBeNull();
  });
});
