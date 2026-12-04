import { describe, expect, it } from 'vitest';
import type { HudWorld } from '../../src/ui/hud';
import type { World } from '../../src/sim/world';
import { CRIT_POP, CRIT_POP_SECONDS, floatScale, FLOAT_LIFE, FLOAT_LINE, FLOAT_MAX, FloatingTextPool, floatWidth, floatingOffset, type Project } from '../../src/ui/floatingText';

const at = { x: 1, y: 2, z: 3 };

describe('floatScale', () => {
  it('a crit pops in at 1.7x and has settled after 0.16 s; other numbers keep their size', () => {
    expect(floatScale('crit', 0)).toBeCloseTo(CRIT_POP, 6);
    expect(floatScale('crit', CRIT_POP_SECONDS / 2)).toBeGreaterThan(1);
    expect(floatScale('crit', CRIT_POP_SECONDS / 2)).toBeLessThan(CRIT_POP);
    expect(floatScale('crit', CRIT_POP_SECONDS)).toBe(1);
    expect(floatScale('crit', 0.5)).toBe(1);
    for (const kind of ['dealt', 'minor', 'taken', 'heal'] as const) expect(floatScale(kind, 0)).toBe(1);
  });
});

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

describe('screen-space nudge between entities', () => {
  // a flat projection: 40 px per metre, y up the screen; like the game's, it hands back one shared object
  const shared = { x: 0, y: 0 };
  const project: Project = (p) => {
    shared.x = 400 + p.x * 40;
    shared.y = 300 - p.y * 40;
    return shared;
  };
  /** Screen box of an item `age` s after `now0`. */
  const box = (it: { text: string; at: { x: number; y: number; z: number }; dx: number; dy: number; born: number }, t: number) => {
    const q = project(it.at)!;
    const cx = q.x + it.dx, bottom = q.y - it.dy - floatingOffset(t - it.born);
    const w = floatWidth(it.text);
    return { l: cx - w / 2, r: cx + w / 2, t: bottom - FLOAT_LINE, b: bottom };
  };
  const apart = (a: ReturnType<typeof box>, b: ReturnType<typeof box>) => a.r <= b.l || b.r <= a.l || a.b <= b.t || b.b <= a.t;

  it('numbers of neighbouring entities born within 0.3 s do not overlap, now or while they rise', () => {
    const pool = new FloatingTextPool();
    pool.spawn('18', 'dealt', { x: 0, y: 2, z: 0 }, 0, 1, project);
    pool.spawn('4 Geblockt', 'taken', { x: 0.3, y: 1.9, z: 0 }, 0.1, 2, project);
    pool.spawn('21', 'dealt', { x: -0.2, y: 2, z: 0 }, 0.2, 3, project);
    pool.spawn('16', 'dealt', { x: 0.1, y: 2.1, z: 0 }, 0.25, 1, project); // same entity as the first: stacked
    for (const t of [0.25, 0.4, 0.6, 0.8, 0.95]) {
      const live = pool.items.filter((i) => t - i.born < FLOAT_LIFE);
      for (let i = 0; i < live.length; i++)
        for (let k = i + 1; k < live.length; k++) expect(apart(box(live[i], t), box(live[k], t)), `${live[i].text} / ${live[k].text} at ${t}`).toBe(true);
    }
  });

  it('a number born just after an older one of the same entity is never caught up with while it rises', () => {
    for (const gap of [0.31, 0.35, 0.45, 0.6]) {
      const pool = new FloatingTextPool();
      pool.spawn('4 Geblockt', 'taken', at, 0, 1);
      pool.spawn('9', 'taken', at, gap, 1);
      const [a, b] = pool.items;
      for (let t = gap; t < FLOAT_LIFE; t += 0.02) {
        const ya = a.dy + floatingOffset(t), yb = b.dy + floatingOffset(t - gap);
        expect(Math.abs(yb - ya), `gap ${gap} at ${t.toFixed(2)}`).toBeGreaterThanOrEqual(FLOAT_LINE - 1e-6);
      }
    }
  });

  it('numbers far apart on screen, or born long enough apart, are not nudged; dx shifts a number sideways', () => {
    const pool = new FloatingTextPool();
    pool.spawn('5', 'dealt', { x: 0, y: 2, z: 0 }, 0, 1, project);
    pool.spawn('6', 'dealt', { x: 5, y: 2, z: 0 }, 0, 2, project);
    pool.spawn('7', 'dealt', { x: 0, y: 2, z: 0 }, 0.7, 3, project); // '5' stays a line above until it fades
    pool.spawn('8', 'taken', { x: 0, y: 1.2, z: 0 }, 2, 4, project, -46);
    expect(pool.items.map((i) => i.dy)).toEqual([0, 0, 0, 0]);
    expect(pool.items[3].dx).toBe(-46);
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
