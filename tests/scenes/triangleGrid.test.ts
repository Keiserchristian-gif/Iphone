import { describe, expect, it } from 'vitest';
import { TriangleGrid } from '../../src/scenes/triangleGrid';

/** A vertical wall in the plane z = 3, x in [-5, 5], y in [0, 4] (two triangles). */
const wall = () =>
  TriangleGrid.build(new Float32Array([-5, 0, 3, 5, 0, 3, 5, 4, 3, -5, 4, 3]), [0, 1, 2, 0, 2, 3], 1);

describe('TriangleGrid', () => {
  it('finds the first hit along a segment, as a distance from its start', () => {
    const d = wall().raycast({ x: 0, y: 1, z: 0 }, { x: 0, y: 2, z: 6 });
    expect(d).not.toBeNull();
    expect(d!).toBeCloseTo(Math.hypot(0.5, 3), 6);
  });

  it('misses segments that stop short, pass beside or above it', () => {
    const g = wall();
    expect(g.raycast({ x: 0, y: 1, z: 0 }, { x: 0, y: 1, z: 2.9 })).toBeNull();
    expect(g.raycast({ x: 6, y: 1, z: 0 }, { x: 6, y: 1, z: 6 })).toBeNull();
    expect(g.raycast({ x: 0, y: 5, z: 0 }, { x: 0, y: 5, z: 6 })).toBeNull();
  });

  it('finds the triangle under a point with its barycentric weights', () => {
    // floor quad x, z in [0, 2], y = 0
    const g = TriangleGrid.build(new Float32Array([0, 0, 0, 2, 0, 0, 2, 0, 2, 0, 0, 2]), [0, 1, 2, 0, 2, 3], 0.5);
    const hit = g.triangleAt(1.5, 0.5);
    expect(hit).not.toBeNull();
    expect(hit!.a + hit!.b + hit!.c).toBe(3); // triangle 0 = vertices 0,1,2
    expect(hit!.wa + hit!.wb + hit!.wc).toBeCloseTo(1, 9);
    expect(g.triangleAt(3, 3)).toBeNull();
  });
});
