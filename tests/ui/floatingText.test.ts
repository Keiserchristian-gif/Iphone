import { describe, expect, it } from 'vitest';
import type { HudWorld } from '../../src/ui/hud';
import type { World } from '../../src/sim/world';
import { FLOAT_LIFE, FLOAT_LINE, FLOAT_MAX, FloatingTextPool, floatingOffset } from '../../src/ui/floatingText';

const at = { x: 1, y: 2, z: 3 };

describe('FloatingTextPool', () => {
  it('never holds more than 24 entries after 100 spawns', () => {
    const pool = new FloatingTextPool();
    for (let i = 0; i < 100; i++) {
      pool.spawn(String(i), 'dealt', at, i * 0.001);
      expect(pool.items.length).toBeLessThanOrEqual(FLOAT_MAX);
    }
    expect(pool.items.length).toBe(24);
    expect(FLOAT_MAX).toBe(24);
  });

  it('removes the oldest entry first', () => {
    const pool = new FloatingTextPool();
    for (let i = 0; i < 25; i++) pool.spawn(String(i), 'taken', at, 0);
    expect(pool.items[0].text).toBe('1');
    expect(pool.items[23].text).toBe('24');
  });

  it('expires an entry after 0.9 s', () => {
    const pool = new FloatingTextPool();
    pool.spawn('12', 'dealt', at, 10);
    pool.expire(10 + FLOAT_LIFE - 0.01);
    expect(pool.items.length).toBe(1);
    pool.expire(10.9);
    expect(pool.items.length).toBe(0);
    expect(FLOAT_LIFE).toBe(0.9);
  });

  it('rises 40 px over its life', () => {
    expect(floatingOffset(0)).toBe(0);
    expect(floatingOffset(0.45)).toBeGreaterThan(0);
    expect(floatingOffset(0.9)).toBeCloseTo(40, 6);
    expect(floatingOffset(5)).toBeCloseTo(40, 6);
  });
});

describe('stacking', () => {
  it('a lone number has no offset', () => {
    const pool = new FloatingTextPool();
    pool.spawn('5', 'dealt', at, 0, 7);
    expect(pool.items[0].dy).toBe(0);
  });

  it('numbers of one entity born together start at least a line apart and stay so', () => {
    const pool = new FloatingTextPool();
    for (let i = 0; i < 4; i++) pool.spawn('7 Geblockt', 'taken', at, 0, 7);
    const ys = pool.items.map((i) => i.dy);
    for (let i = 1; i < ys.length; i++) expect(ys[i] - ys[i - 1]).toBeGreaterThanOrEqual(FLOAT_LINE);
  });

  it('a later number clears the earlier one even while that one is rising', () => {
    const pool = new FloatingTextPool();
    pool.spawn('a', 'dealt', at, 0, 7);
    pool.spawn('b', 'dealt', at, 0.2, 7);
    for (const age of [0, 0.1, 0.3, 0.5, 0.7]) {
      const [a, b] = pool.items;
      const ya = a.dy + floatingOffset(0.2 + age);
      const yb = b.dy + floatingOffset(age);
      expect(yb - ya).toBeGreaterThanOrEqual(FLOAT_LINE - 1e-6);
    }
  });

  it('different entities or later hits do not stack', () => {
    const pool = new FloatingTextPool();
    pool.spawn('a', 'dealt', at, 0, 1);
    pool.spawn('b', 'dealt', at, 0, 2);
    pool.spawn('c', 'dealt', at, 1, 1);
    expect(pool.items.map((i) => i.dy)).toEqual([0, 0, 0]);
  });
});

describe('HudWorld', () => {
  it('is satisfied by the sim World', () => {
    const accepts = (_w: HudWorld): void => {};
    void accepts;
    const w = null as unknown as World;
    // compile-time check only: a World is assignable to HudWorld
    if (w) accepts(w);
    expect(true).toBe(true);
  });
});
