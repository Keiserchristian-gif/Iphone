import { describe, expect, it } from 'vitest';
import { cameraPose } from '../../src/render/thirdPersonCamera';

describe('cameraPose', () => {
  it('sits behind and above the hero and looks at shoulder height', () => {
    const p = cameraPose({ x: 0, y: 0, z: 0 }, 0);
    expect(p.position.z).toBeCloseTo(6 * Math.cos(-0.28), 1); // hinter dem Helden (+z)
    expect(p.position.y).toBeGreaterThan(2);
    expect(p.lookAt.y).toBeCloseTo(1.6, 1); // Blick auf Schulterhöhe
    const q = cameraPose({ x: 0, y: 0, z: 0 }, Math.PI / 2);
    expect(q.position.x).toBeCloseTo(6 * Math.cos(-0.28), 1);
  });

  it('follows the target and honours the options', () => {
    const p = cameraPose({ x: 3, y: 1, z: -2 }, 0, { distance: 4, height: 2, pitch: 0 });
    expect(p.position).toEqual({ x: 3, y: 3, z: 2 });
    expect(p.lookAt).toEqual({ x: 3, y: 2.6, z: -2 });
  });
});
