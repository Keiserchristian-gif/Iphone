import { describe, expect, it } from 'vitest';
import { HeightField } from '../../src/scenes/heightField';

/** Vertices of the plane y = 0.5 * x on a 0.5 m grid over x 0..4, z 0..2, with a hole around (2, 1). */
function slope(): Float32Array {
  const out: number[] = [];
  for (let x = 0; x <= 4; x += 0.5) {
    for (let z = 0; z <= 2; z += 0.5) {
      if (x === 2 && z === 1) continue;
      out.push(x, 0.5 * x, z);
    }
  }
  return new Float32Array(out);
}

describe('HeightField', () => {
  const field = HeightField.fromPositions(slope(), 0.5);

  it('returns the height at and between vertices', () => {
    expect(field.heightAt(1, 1)).toBeCloseTo(0.5, 5);
    expect(field.heightAt(3.25, 0.5)).toBeCloseTo(1.625, 5);
  });

  it('fills cells without a vertex from their neighbours', () => {
    expect(field.heightAt(2, 1)).toBeCloseTo(1, 1);
  });

  it('clamps outside the covered area', () => {
    expect(field.heightAt(-10, 1)).toBeCloseTo(0, 5);
    expect(field.heightAt(99, 1)).toBeCloseTo(2, 5);
  });

  it('reports the slope as an upward unit normal', () => {
    const n = field.normalAt(2, 1);
    expect(Math.hypot(n.x, n.y, n.z)).toBeCloseTo(1, 5);
    expect(n.x / n.y).toBeCloseTo(-0.5, 1);
    expect(n.z).toBeCloseTo(0, 5);
  });

  it('packs heights into bytes that decode back with the stated range', () => {
    const { data, width, height, min, max } = field.toBytes();
    expect(data).toHaveLength(width * height);
    expect(min).toBeCloseTo(0, 5);
    expect(max).toBeCloseTo(2, 5);
    const col = Math.round((4 - field.originX) / field.cell);
    expect(min + (data[col] / 255) * (max - min)).toBeCloseTo(2, 1);
  });
});
