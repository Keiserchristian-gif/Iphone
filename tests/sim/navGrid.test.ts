import { describe, expect, it } from 'vitest';
import { NavGrid, type NavJson, type Vec2 } from '../../src/sim/navGrid';
import grottoNav from '../../src/data/nav/grotto_nav.json';
import { BLOCK_MAX_X, BLOCK_MAX_Z, BLOCK_MIN_X, BLOCK_MIN_Z, POCKET_MIN, testGrid } from './fixtures';

const R = 0.3;
const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.z - b.z);

describe('NavGrid.walkable', () => {
  const g = testGrid();
  it('is false inside the block, true outside, false outside the grid', () => {
    expect(g.walkable(0, 0)).toBe(false);
    expect(g.walkable(BLOCK_MIN_X + 0.01, BLOCK_MIN_Z + 0.01)).toBe(false);
    expect(g.walkable(BLOCK_MAX_X - 0.01, BLOCK_MAX_Z - 0.01)).toBe(false);
    expect(g.walkable(BLOCK_MIN_X - 0.01, 0)).toBe(true);
    expect(g.walkable(BLOCK_MAX_X + 0.01, 0)).toBe(true);
    expect(g.walkable(-5, 5)).toBe(true);
    expect(g.walkable(-10.01, 0)).toBe(false);
    expect(g.walkable(0, 10.01)).toBe(false);
    expect(g.walkable(NaN, 0)).toBe(false);
  });
});

describe('NavGrid.fromJson', () => {
  it('decodes a base64 bitfield, LSB first, row-major from originZ', () => {
    // 3 x 2 cells, cell 1: row0 = 1,0,1  row1 = 0,1,1  -> bits 0b110101 = 0x35 -> "NQ=="
    const j: NavJson = {
      version: 1, originX: 5, originZ: 7, cell: 1, width: 3, height: 2, walkable: 'NQ==',
      heroSpawn: { x: 5.5, z: 7.5, yaw: 0.5 }, enemySpawns: [{ x: 7.5, z: 8.5 }],
    };
    const g = NavGrid.fromJson(j);
    expect(g.walkable(5.5, 7.5)).toBe(true);
    expect(g.walkable(6.5, 7.5)).toBe(false);
    expect(g.walkable(7.5, 7.5)).toBe(true);
    expect(g.walkable(5.5, 8.5)).toBe(false);
    expect(g.walkable(6.5, 8.5)).toBe(true);
    expect(g.walkable(7.5, 8.5)).toBe(true);
    expect(g.heroSpawn).toEqual({ x: 5.5, z: 7.5, yaw: 0.5 });
    expect(g.enemySpawns).toEqual([{ x: 7.5, z: 8.5 }]);
  });
  it('rejects a bitfield that is too short or an unknown version', () => {
    const base = { originX: 0, originZ: 0, cell: 1, width: 8, height: 8, heroSpawn: { x: 0, z: 0, yaw: 0 }, enemySpawns: [] };
    expect(() => NavGrid.fromJson({ ...base, version: 1, walkable: 'AA==' })).toThrow();
    expect(() => NavGrid.fromJson({ ...base, version: 2 as 1, walkable: 'AAAAAAAAAAA=' })).toThrow();
  });
});

describe('NavGrid.clampMove', () => {
  const g = testGrid();
  it('stops before the block edge when walking into it', () => {
    const r = g.clampMove({ x: -4, z: 0 }, { x: 4, z: 0 }, R);
    expect(r.x).toBeLessThanOrEqual(BLOCK_MIN_X - R + 1e-6);
    expect(r.x).toBeGreaterThan(BLOCK_MIN_X - R - 0.05);
    expect(r.z).toBeCloseTo(0, 9);
  });
  it('slides along z on a diagonal move into the block face', () => {
    const r = g.clampMove({ x: -3, z: 0 }, { x: 0, z: 1.5 }, R);
    expect(r.x).toBeLessThanOrEqual(BLOCK_MIN_X - R + 1e-6);
    expect(r.z).toBeCloseTo(1.5, 6);
  });
  it('returns the target unchanged in open space', () => {
    expect(g.clampMove({ x: -5, z: 5 }, { x: -4, z: 6 }, R)).toEqual({ x: -4, z: 6 });
  });
  it('does not leave the grid', () => {
    const r = g.clampMove({ x: -9, z: 0 }, { x: -20, z: 0 }, R);
    expect(r.x).toBeGreaterThanOrEqual(-10 + R - 1e-6);
  });
  it('lets an entity that does not fit move away from or along the wall', () => {
    const from = { x: BLOCK_MIN_X - 0.1, z: 0 };
    expect(g.canStand(from, R)).toBe(false);
    const away = g.clampMove(from, { x: from.x - 0.5, z: 0 }, R);
    expect(away.x).toBeCloseTo(from.x - 0.5, 6);
    const along = g.clampMove(from, { x: from.x, z: 1 }, R);
    expect(along.z).toBeCloseTo(1, 6);
    const into = g.clampMove(from, { x: from.x + 0.5, z: 0 }, R);
    expect(into.x).toBeLessThanOrEqual(from.x + 1e-6);
    expect(g.walkable(into.x, into.z)).toBe(true);
  });
  it('returns a copy, not the input object', () => {
    const from = { x: -5, z: 5 };
    expect(g.clampMove(from, from, R)).not.toBe(from);
  });
});

describe('NavGrid.findPath', () => {
  const g = testGrid();
  const clear = (a: Vec2, b: Vec2, r: number) => {
    const n = Math.ceil(dist(a, b) / 0.05);
    for (let i = 0; i <= n; i++) {
      const t = n === 0 ? 0 : i / n;
      const p = { x: a.x + (b.x - a.x) * t, z: a.z + (b.z - a.z) * t };
      if (!g.walkable(p.x, p.z)) return false;
      // disc of radius r around p must be walkable (sample its rim)
      for (let k = 0; k < 16; k++) {
        const a2 = (k / 16) * Math.PI * 2;
        if (!g.walkable(p.x + Math.cos(a2) * (r - 1e-6), p.z + Math.sin(a2) * (r - 1e-6))) return false;
      }
    }
    return true;
  };
  it('routes around the block, with every segment clear at radius 0.3', () => {
    const from = { x: -4, z: 0 };
    const to = { x: 4, z: 0 };
    const path = g.findPath(from, to, R)!;
    expect(path).not.toBeNull();
    expect(path[path.length - 1]).toEqual(to);
    let len = 0;
    let prev = from;
    for (const p of path) {
      expect(clear(prev, p, R)).toBe(true);
      len += dist(prev, p);
      prev = p;
    }
    expect(len).toBeLessThan(2 * dist(from, to) + (BLOCK_MAX_Z - BLOCK_MIN_Z));
    expect(len).toBeGreaterThan(dist(from, to));
    expect(path.length).toBeLessThanOrEqual(4); // smoothed, not one node per cell
  });
  it('goes straight in open space', () => {
    const to = { x: -2, z: 8 };
    expect(g.findPath({ x: -8, z: 8 }, to, R)).toEqual([to]);
  });
  it('ends at nearestWalkable(target) for a target inside the block', () => {
    const target = { x: 0.1, z: 0.1 };
    const path = g.findPath({ x: -4, z: 0 }, target, R)!;
    expect(path).not.toBeNull();
    const end = path[path.length - 1];
    expect(end).toEqual(g.nearestWalkable(target, R));
    expect(g.canStand(end, R)).toBe(true);
  });
  it('returns null for a fully enclosed area', () => {
    expect(g.walkable(POCKET_MIN + 1, POCKET_MIN + 1)).toBe(true);
    expect(g.findPath({ x: -4, z: 0 }, { x: POCKET_MIN + 1, z: POCKET_MIN + 1 }, 0.2)).toBeNull();
    expect(g.findPath({ x: POCKET_MIN + 1, z: POCKET_MIN + 1 }, { x: -4, z: 0 }, 0.2)).toBeNull();
  });
  it('finds a path inside the enclosed area itself', () => {
    const p = g.findPath({ x: POCKET_MIN + 0.75, z: POCKET_MIN + 0.75 }, { x: POCKET_MIN + 1.25, z: POCKET_MIN + 1.25 }, 0.2);
    expect(p).not.toBeNull();
  });
  it('always ends at a point where the disc fits', () => {
    for (const r of [0.2, 0.4, 0.5]) {
      const path = g.findPath({ x: -4, z: 0 }, { x: BLOCK_MIN_X - 0.1, z: 0 }, r)!;
      expect(g.canStand(path[path.length - 1], r)).toBe(true);
    }
  });
  it('still finds a path when the start does not fit at the radius', () => {
    const from = { x: BLOCK_MIN_X - 0.1, z: 0 }; // walkable, but only 0.1 m from the block
    expect(g.walkable(from.x, from.z)).toBe(true);
    expect(g.canStand(from, R)).toBe(false);
    const path = g.findPath(from, { x: 4, z: 0 }, R);
    expect(path).not.toBeNull();
    expect(path![path!.length - 1]).toEqual({ x: 4, z: 0 });
  });
  it('returns null when the start is outside the grid', () => {
    expect(g.findPath({ x: -50, z: 0 }, { x: 0, z: 5 }, R)).toBeNull();
  });
});

describe('NavGrid.nearestWalkable', () => {
  const g = testGrid();
  it('returns the point itself when walkable', () => {
    expect(g.nearestWalkable({ x: -5, z: 5 })).toEqual({ x: -5, z: 5 });
  });
  it('moves a blocked point to a walkable cell near it', () => {
    const p = g.nearestWalkable({ x: 0.1, z: 0.1 });
    expect(g.walkable(p.x, p.z)).toBe(true);
    expect(dist(p, { x: 0.1, z: 0.1 })).toBeLessThan(1.5);
  });
  it('pulls a point outside the grid back inside', () => {
    const p = g.nearestWalkable({ x: -30, z: 0 });
    expect(g.walkable(p.x, p.z)).toBe(true);
  });
});

describe('committed grotto grid', () => {
  const g = NavGrid.fromJson(grottoNav as NavJson);
  const HERO_R = 0.4;
  const ENEMY_R = 0.5;
  it('has spawns where the entity disc fits', () => {
    const h = g.heroSpawn!;
    expect(h).toBeTruthy();
    expect(g.canStand(h, HERO_R)).toBe(true);
    expect(g.enemySpawns.length).toBe(17);
    g.enemySpawns.forEach((e, i) => expect(g.canStand(e, ENEMY_R), `EnemySpawn_${i + 1}`).toBe(true));
  });
  it('connects hero and enemy spawns at the real radii', () => {
    const h = g.heroSpawn!;
    g.enemySpawns.forEach((e, i) => {
      expect(g.findPath(h, e, HERO_R), `hero -> ${i + 1}`).not.toBeNull();
      expect(g.findPath(e, h, ENEMY_R), `${i + 1} -> hero`).not.toBeNull();
      for (const o of g.enemySpawns) expect(g.findPath(e, o, ENEMY_R), `${i + 1} -> other`).not.toBeNull();
    });
  });
  it('reaches a goal where the disc fits although its cell centre does not', () => {
    const goal = { x: 10.525, z: 2.8357695154586735 }; // a camp_thugs member, next to a wall
    expect(g.canStand(goal, HERO_R)).toBe(true);
    const p = g.findPath(g.heroSpawn!, goal, HERO_R);
    expect(p).not.toBeNull();
    expect(p!.at(-1)).toEqual(goal);
  });
  it('findPath gives identical results on repeated and interleaved calls (scratch buffer reuse)', () => {
    const fresh = () => NavGrid.fromJson(grottoNav as NavJson);
    const pts = [g.heroSpawn!, ...g.enemySpawns];
    const pairs: Array<[Vec2, Vec2, number]> = [];
    for (let i = 0; i < pts.length; i++) for (let k = 0; k < pts.length; k += 3) if (i !== k) pairs.push([pts[i], pts[k], i % 2 ? HERO_R : ENEMY_R]);
    const reused = fresh();
    const first = pairs.map(([a, b, r]) => reused.findPath(a, b, r));
    const again = [...pairs].reverse().map(([a, b, r]) => reused.findPath(a, b, r)).reverse();
    expect(again).toEqual(first);
    // each against a grid that never searched before
    pairs.forEach(([a, b, r], i) => expect(fresh().findPath(a, b, r), `pair ${i}`).toEqual(first[i]));
    expect(first.filter((p) => p && p.length > 1).length).toBeGreaterThan(10); // real A* searches, not straight lines
  });
  it('blocks the pools', () => {
    expect(g.walkable(10.5, -1)).toBe(false); // Pool_2 centre in glTF coords
  });
});
