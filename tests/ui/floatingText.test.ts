import { describe, expect, it } from 'vitest';
import type { HudWorld } from '../../src/ui/hud';
import type { World } from '../../src/sim/world';
import { FLOAT_LIFE, FLOAT_MAX, FloatingTextPool, floatingOffset } from '../../src/ui/floatingText';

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
