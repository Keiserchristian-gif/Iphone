import { describe, expect, it } from 'vitest';
import { Stepper } from '../../src/sim/stepper';
import { World } from '../../src/sim/world';
import type { Command } from '../../src/sim/types';
import { testGrid } from './fixtures';

const idle: Command = { move: { x: 0, z: 0 }, cameraYaw: 0, attack: false, ability: null };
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
  it('dt = 0 runs nothing', () => {
    const { s, count } = mk();
    expect(s.advance(0, idle)).toBe(0);
    expect(count()).toBe(0);
  });
  it('negative dt keeps accumulated time', () => {
    const { s, count } = mk();
    s.advance(0.02, idle);
    const a = s.advance(-1, idle);
    expect(count()).toBe(0);
    expect(a).toBeCloseTo(0.6, 5);
  });
  it('NaN dt does not poison the stepper', () => {
    const { s, count } = mk();
    const a = s.advance(NaN, idle);
    expect(Number.isFinite(a)).toBe(true);
    const b = s.advance(0.05, idle);
    expect(count()).toBe(1);
    expect(b).toBeGreaterThanOrEqual(0);
    expect(b).toBeLessThan(1);
  });
});

describe('Stepper per-tick hooks', () => {
  it('asks for a command before every tick and reports after it', () => {
    const { s, count } = mk();
    const asked: number[] = [];
    const after: number[] = [];
    const a = s.advance(
      0.1,
      (i) => {
        asked.push(i);
        return idle;
      },
      (i) => after.push(i),
    );
    expect(count()).toBe(3);
    expect(asked).toEqual([0, 1, 2]);
    expect(after).toEqual([0, 1, 2]);
    expect(a).toBeGreaterThanOrEqual(0);
  });
  it('asks nothing when no tick runs', () => {
    const { s } = mk();
    let asked = 0;
    s.advance(0.01, () => (asked++, idle));
    expect(asked).toBe(0);
  });
});
