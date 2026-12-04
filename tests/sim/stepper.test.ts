import { describe, expect, it } from 'vitest';
import { Stepper } from '../../src/sim/stepper';
import { World } from '../../src/sim/world';
import type { Command } from '../../src/sim/types';
import { testGrid } from './fixtures';

const idle: Command = { move: { x: 0, z: 0 }, cameraYaw: 0, ability: null, target: null };
const mk = () => {
  const w = new World(testGrid(), 1, { pos: { x: -6, z: 6 }, yaw: 0 });
  let n = 0;
  const orig = w.step.bind(w);
  w.step = (c) => { n++; orig(c); };
  return { w, s: new Stepper(w), count: () => n };
};

describe('Stepper', () => {
  it('advance(0.05) runs 1 tick, alpha ~0.5', () => {
    const { s, count } = mk();
    const a = s.advance(0.05, idle);
    expect(count()).toBe(1);
    expect(a).toBeCloseTo(0.5, 5);
  });
  it('clamps catch-up after a long frame', () => {
    const { s, count } = mk();
    const a = s.advance(5, idle);
    expect(count()).toBe(5);
    expect(a).toBeGreaterThanOrEqual(0);
    expect(a).toBeLessThan(1);
  });
});
