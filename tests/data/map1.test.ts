import { describe, expect, it } from 'vitest';
import { NavGrid, type NavJson, type Vec2 } from '../../src/sim/navGrid';
import nav from '../../src/data/nav/map1_nav.json';
import { MAP1_BOSS_SPAWN, MAP1_WING_EXITS, map1Encounter } from '../../src/data/encounters/map1';
import { ENEMIES } from '../../src/data/enemies';
import { MAPS, mapFromSearch } from '../../src/data/maps';

const grid = NavGrid.fromJson(nav as NavJson);
const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.z - b.z);
const spawns = (nav as NavJson).enemySpawns;
const hero = nav.heroSpawn;
const centroid = (members: { spawn: number }[]): Vec2 => ({
  x: members.reduce((s, m) => s + spawns[m.spawn].x, 0) / members.length,
  z: members.reduce((s, m) => s + spawns[m.spawn].z, 0) / members.length,
});

describe('map 1 nav grid', () => {
  it('loads, and the hero stands on it', () => {
    expect(grid.width).toBeGreaterThan(100);
    expect(grid.canStand(hero, 0.35)).toBe(true);
  });

  it('reaches every spawn, the boss and the wing exit from the hero start', () => {
    const r = 0.35;
    for (const p of [...spawns, MAP1_BOSS_SPAWN]) {
      const path = grid.findPath(hero, grid.nearestWalkable(p, r), r);
      expect(path, `no path to (${p.x}, ${p.z})`).not.toBeNull();
    }
    const exit = MAP1_WING_EXITS[0];
    // The sealed gate sits in the wall; its threshold, 1.5 m in front of it, must be reachable.
    const threshold = { x: exit.x - Math.sin(exit.yaw) * 1.5, z: exit.z - Math.cos(exit.yaw) * 1.5 };
    expect(grid.findPath(hero, grid.nearestWalkable(threshold, r), r)).not.toBeNull();
  });
});

describe('map 1 encounter', () => {
  it('has 6 to 9 packs of several existing enemies on valid spawns', () => {
    expect(map1Encounter.length).toBeGreaterThanOrEqual(6);
    expect(map1Encounter.length).toBeLessThanOrEqual(9);
    for (const group of map1Encounter) {
      expect(group.members.length).toBeGreaterThanOrEqual(4);
      expect(group.members.length).toBeLessThanOrEqual(8);
      for (const m of group.members) {
        expect(ENEMIES[m.kind]).toBeDefined();
        expect(m.spawn).toBeGreaterThanOrEqual(0);
        expect(m.spawn).toBeLessThan(spawns.length);
        expect(grid.canStand(spawns[m.spawn], ENEMIES[m.kind].radius), `${group.id} spawn ${m.spawn}`).toBe(true);
      }
    }
  });

  it('keeps every enemy well out of aggro range of the hero start', () => {
    for (const group of map1Encounter)
      for (const m of group.members) expect(dist(spawns[m.spawn], hero)).toBeGreaterThan(group.aggroRadius + 2);
  });

  it('keeps packs at least 10 m apart, and away from the boss', () => {
    const centres = map1Encounter.map((g) => centroid(g.members));
    for (let i = 0; i < centres.length; i++) {
      expect(dist(centres[i], MAP1_BOSS_SPAWN)).toBeGreaterThanOrEqual(10);
      for (let j = i + 1; j < centres.length; j++)
        expect(dist(centres[i], centres[j]), `${map1Encounter[i].id} / ${map1Encounter[j].id}`).toBeGreaterThanOrEqual(10);
    }
  });

  it('escalates: the last packs are at least as big as the first', () => {
    const sizes = map1Encounter.map((g) => g.members.length);
    expect(sizes[sizes.length - 1]).toBeGreaterThanOrEqual(sizes[0]);
    expect(Math.max(...sizes)).toBeGreaterThanOrEqual(4);
  });

  it('exports the boss spawn facing the arena entrance, and the sealed wing exit', () => {
    expect(grid.canStand(MAP1_BOSS_SPAWN, 1)).toBe(true);
    expect(MAP1_WING_EXITS.map((e) => e.name)).toEqual(['WingExit_1']);
    // The boss looks towards the gate it is entered from (-x): its forward (sin yaw, cos yaw) points that way.
    expect(Math.sin(MAP1_BOSS_SPAWN.yaw)).toBeLessThan(-0.9);
  });
});

describe('map selection', () => {
  it('defaults to map 1 and keeps the grotto behind ?map=grotto', () => {
    expect(mapFromSearch('')).toBe(MAPS.map1);
    expect(mapFromSearch('?webgl=1&map=grotto')).toBe(MAPS.grotto);
    expect(mapFromSearch('?map=nonsense')).toBe(MAPS.map1);
  });
});
