import { describe, expect, it } from 'vitest';
import { HERO_RADIUS, World } from '../../src/sim/world';
import { dealDamage, newHeroState } from '../../src/sim/combat';
import { ABILITIES, BASIC, HERO, RESPAWN_DELAY } from '../../src/data/demonHunter';
import type { EncounterGroup } from '../../src/data/enemies';
import { grottoEntrance } from '../../src/data/encounters/grottoEntrance';
import type { SimEvent } from '../../src/sim/types';
import { botBrain, newBotMemory } from '../e2e/support/bot';
import type { NavGrid, Vec2 } from '../../src/sim/navGrid';
import { grottoGrid, idle, run, ticksFor } from './fixtures';

/** Smallest centroid-to-centroid distance between encounter groups that the committed spawn layout
 *  allows (see the encounter file: 12 m is not reachable with these 17 spawns). */
const MIN_GROUP_SEPARATION = 10;

function grottoWorld(groups: EncounterGroup[] = grottoEntrance, seed = 1): World {
  const nav = grottoGrid();
  const hs = nav.heroSpawn!;
  const w = new World(nav, seed, { pos: { x: hs.x, z: hs.z }, yaw: hs.yaw });
  w.spawnEncounter(groups, nav.enemySpawns);
  return w;
}

const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.z - b.z);
const count = (ev: SimEvent[], type: SimEvent['type']) => ev.filter((e) => e.type === type).length;
const centroid = (ps: Vec2[]): Vec2 => ({ x: ps.reduce((s, p) => s + p.x, 0) / ps.length, z: ps.reduce((s, p) => s + p.z, 0) / ps.length });

/** A disc of `radius` at `from` can walk to within `reach` of `to`. */
function reachable(nav: NavGrid, from: Vec2, to: Vec2, radius: number, reach = 1e-6): boolean {
  const p = nav.findPath(from, to, radius);
  return !!p && dist(p[p.length - 1], to) < reach;
}

describe('grotto entrance encounter', () => {
  it('two crab groups and one thug group, pulled at 7 m', () => {
    expect(grottoEntrance.map((g) => [g.id, g.aggroRadius, g.members.map((m) => m.kind).join(',')])).toEqual([
      ['beach_crabs_1', 7, 'crab,crab,crab'],
      ['beach_crabs_2', 7, 'crab,crab,crab'],
      ['camp_thugs', 7, 'thug,thug,thug'],
    ]);
  });

  it('on the committed grid: members fit and are reachable, groups apart, beach_crabs_1 nearest but out of aggro', () => {
    const w = grottoWorld();
    const nav = w.nav;
    const hs = w.heroSpawn.pos;
    const centroids = new Map<string, Vec2>();
    for (const g of w.groups) {
      for (const m of g.members) {
        const p = m.entity.pos;
        expect(nav.canStand(p, m.def.radius), `${g.id} member fits`).toBe(true);
        // connected both ways: the member walks to HeroSpawn, the hero walks into melee range of the member
        expect(reachable(nav, p, hs, m.def.radius), `${g.id} member reaches HeroSpawn`).toBe(true);
        expect(reachable(nav, hs, p, HERO_RADIUS, BASIC.reach + m.def.bodyRadius), `hero reaches ${g.id} member`).toBe(true);
        // nobody starts in combat
        expect(dist(hs, p)).toBeGreaterThan(g.def.aggroRadius);
      }
      centroids.set(g.id, centroid(g.members.map((m) => m.entity.pos)));
    }
    const ids = [...centroids.keys()];
    for (let i = 0; i < ids.length; i++)
      for (let k = i + 1; k < ids.length; k++)
        expect(dist(centroids.get(ids[i])!, centroids.get(ids[k])!), `${ids[i]} - ${ids[k]}`).toBeGreaterThanOrEqual(MIN_GROUP_SEPARATION);
    const toHero = ids.map((id) => dist(hs, centroids.get(id)!));
    expect(Math.min(...toHero)).toBe(toHero[ids.indexOf('beach_crabs_1')]);
    const near = Math.min(...w.groups[0].members.map((m) => dist(hs, m.entity.pos)));
    expect(near).toBeGreaterThan(9);
    // ahead of the hero at the start (within 45° of the HeroSpawn facing)
    for (const m of w.groups[0].members) {
      const p = m.entity.pos;
      const off = Math.atan2(p.x - hs.x, p.z - hs.z) - w.heroSpawn.yaw;
      expect(Math.abs(Math.atan2(Math.sin(off), Math.cos(off)))).toBeLessThan(Math.PI / 4);
    }
    expect(count(run(w, ticksFor(5)), 'aggro')).toBe(0);
  });
});

describe('hero death and respawn', () => {
  it('hero death drops her hits and glaives, resets the enemies; the respawn brings 2 s of invulnerability', () => {
    const w = grottoWorld();
    const hs = w.heroSpawn;
    const thrown = w.groups[0].members[0].entity;
    // stir things up: pull the thugs, kill a crab of the second group, move the hero a bit
    w.pullGroup('camp_thugs');
    run(w, ticksFor(1), idle({ move: { x: 1, z: 0 } })); // +x
    const victim = w.groups[1].members[0].entity;
    dealDamage(w, w.hero.id, victim.id, 1000);
    expect(victim.alive).toBe(false);
    // a glaive in flight towards a beach_crabs_1 crab, Dämonengestalt on
    w.hero.pos = { x: thrown.pos.x - 8, z: thrown.pos.z };
    w.heroState.fury = 100;
    const all: Array<SimEvent & { t: number }> = [];
    all.push(...run(w, ticksFor(0.3), idle({ ability: 'glaive', move: { x: 1, z: 0 } })));
    expect(w.projectiles).toHaveLength(1);
    w.heroState.demonUntil = w.time + 5;
    w.heroState.invulnUntil = 0;
    const stub = w.groups[2].members[0].entity;
    dealDamage(w, stub.id, w.hero.id, 10_000);
    expect(w.hero.alive).toBe(false);

    const dying = run(w, 1);
    all.push(...dying);
    const deathT = w.time;
    expect(count(dying, 'heroDeath')).toBe(1);
    expect(dying).toContainEqual(expect.objectContaining({ type: 'projectileEnd' }));
    expect(w.projectiles).toEqual([]);
    expect(w.pendingHits).toEqual([]);
    expect(w.heroState.demonUntil).toBe(0);
    expect(w.hero.anim).toEqual({ clip: 'death', startedAt: deathT });

    // dead: commands are ignored
    const deadPos = { ...w.hero.pos };
    const waiting = run(w, ticksFor(3) - 1, idle({ move: { x: 1, z: 0 }, ability: 'potion', attack: true }));
    all.push(...waiting);
    expect(count(waiting, 'respawn')).toBe(0);
    expect(count(waiting, 'ability') + count(waiting, 'swing') + count(waiting, 'heal')).toBe(0);
    expect(w.hero.pos).toEqual(deadPos);
    expect(w.heroState.potions).toBe(3);

    const back = run(w, 1);
    all.push(...back);
    expect(count(back, 'respawn')).toBe(1);
    expect(w.time - deathT).toBeCloseTo(3, 5);
    expect(w.hero.pos).toEqual(hs.pos);
    expect(w.hero.prevPos).toEqual(hs.pos);
    expect(w.hero.yaw).toBe(hs.yaw);
    expect(w.hero.alive).toBe(true);
    expect(w.hero.hp).toBe(420);
    expect(w.heroState).toEqual({ ...newHeroState(), invulnUntil: w.time + HERO.respawnInvuln });
    expect(w.projectiles).toEqual([]);
    expect(w.pendingHits).toEqual([]);
    for (const e of w.enemies) {
      expect(e.entity.pos).toEqual(e.home);
      expect(e.entity.yaw).toBe(e.homeYaw);
      expect(e.entity.hp).toBe(e.def.maxHp);
      expect(e.entity.alive).toBe(true);
      expect(e.state).toBe('idle');
      expect(e.hitAt).toBeNull();
      expect(e.kb).toEqual({ x: 0, z: 0 });
    }
    for (const g of w.groups) expect(g.aggroed).toBe(false);
    expect(all.filter((e) => e.type === 'damage' && e.target === thrown.id)).toEqual([]);
    expect(dealDamage(w, stub.id, w.hero.id, 50)).toBe(0); // respawn invulnerability
    const after = run(w, ticksFor(3));
    expect(count(after, 'aggro') + count(after, 'damage')).toBe(0);
  });

  it('a dead hero cannot press, drink, dash or attack; its pending hits are dropped', () => {
    const w = grottoWorld([{ id: 'g', aggroRadius: 9, members: [{ kind: 'crab', spawn: 5 }] }]);
    const crab = w.enemies[0].entity;
    w.hero.pos = { x: crab.pos.x - 2, z: crab.pos.z };
    w.hero.hp = 100;
    run(w, 1, idle({ attack: true, move: { x: 1, z: 0 } }));
    expect(w.pendingHits.length).toBeGreaterThan(0);
    dealDamage(w, crab.id, w.hero.id, 10_000);
    const hp = crab.hp;
    const ev: SimEvent[] = [];
    for (const a of ['whirl', 'potion', 'dash', 'glaive', 'demon'] as const) ev.push(...run(w, 5, idle({ ability: a, attack: true })));
    expect(ev.filter((e) => ['ability', 'heal', 'hint', 'damage', 'swing'].includes(e.type))).toEqual([]);
    expect(w.pendingHits).toEqual([]);
    expect(crab.hp).toBe(hp);
    expect(w.heroState.potions).toBe(3);
    expect(w.heroState.dashUntil).toBe(0);
  });

  it('a press held through the countdown does not fire on the respawn tick', () => {
    const w = grottoWorld([{ id: 'g', aggroRadius: 9, members: [{ kind: 'crab', spawn: 5 }] }]);
    const crab = w.enemies[0].entity;
    dealDamage(w, crab.id, w.hero.id, 10_000);
    const mash = idle({ ability: 'dash', attack: true });
    const ev: Array<SimEvent & { t: number }> = [];
    let respawnTick: SimEvent[] | null = null;
    for (let i = 0; i < ticksFor(RESPAWN_DELAY + 1) && !respawnTick; i++) {
      w.step(mash);
      ev.push(...w.events.map((e) => ({ ...e, t: w.time })));
      if (w.events.some((e) => e.type === 'respawn')) respawnTick = w.events;
    }
    expect(respawnTick).not.toBeNull();
    expect(w.hero.alive).toBe(true);
    expect(ev.filter((e) => e.type === 'ability' || e.type === 'swing' || e.type === 'hint')).toEqual([]);
    expect(w.heroState.cooldowns.dash).toBe(0);
    // from the next tick on, commands reach the fresh hero again
    const next = run(w, 1, idle({ ability: 'dash' }));
    expect(count(next, 'ability')).toBe(1);
  });

  it('restart() resets everything like a respawn, also from a living hero', () => {
    const w = grottoWorld();
    w.pullGroup('beach_crabs_1');
    run(w, ticksFor(4), idle({ move: { x: 1, z: 0 }, attack: true }));
    w.restart();
    expect(w.hero.pos).toEqual(w.heroSpawn.pos);
    expect(w.hero.hp).toBe(420);
    expect(w.heroState).toEqual(newHeroState());
    for (const e of w.enemies) {
      expect(e.entity.pos).toEqual(e.home);
      expect(e.entity.hp).toBe(e.def.maxHp);
      expect(e.state).toBe('idle');
    }
    expect(w.groups.every((g) => !g.aggroed)).toBe(true);
    // a dead hero is revived and no respawn follows
    dealDamage(w, w.enemies[0].entity.id, w.hero.id, 10_000);
    run(w, 1);
    w.restart();
    expect(w.hero.alive).toBe(true);
    expect(count(run(w, ticksFor(4)), 'respawn')).toBe(0);
  });
});

describe('cleared', () => {
  it('no cleared when the hero dies on the clearing tick, nor after the respawn', () => {
    const w = grottoWorld();
    for (const e of w.enemies.slice(1)) dealDamage(w, w.hero.id, e.entity.id, 1000);
    run(w, 3);
    dealDamage(w, w.hero.id, w.enemies[0].entity.id, 1000);
    dealDamage(w, w.enemies[0].entity.id, w.hero.id, 10_000);
    const ev = run(w, ticksFor(5));
    expect(count(ev, 'heroDeath')).toBe(1);
    expect(count(ev, 'respawn')).toBe(1);
    expect(count(ev, 'cleared')).toBe(0);
  });

  it('fires exactly once after all 9 enemies die, and again only after a restart', () => {
    const w = grottoWorld();
    const killAll = (except = 0) => {
      for (const e of w.enemies.slice(except)) dealDamage(w, w.hero.id, e.entity.id, 1000);
    };
    expect(w.enemies).toHaveLength(9);
    killAll(1);
    expect(count(run(w, 5), 'cleared')).toBe(0);
    dealDamage(w, w.hero.id, w.enemies[0].entity.id, 1000);
    let ev = run(w, ticksFor(5));
    expect(count(ev, 'cleared')).toBe(1);
    ev = run(w, ticksFor(5));
    expect(count(ev, 'cleared')).toBe(0);
    w.restart();
    expect(count(run(w, 5), 'cleared')).toBe(0);
    killAll();
    expect(count(run(w, 5), 'cleared')).toBe(1);
  });
});

/** Runs the play-through bot (tests/e2e/support/bot.ts) until `cleared` or `limit` seconds. */
function fight(w: World, limit = 240): { clearedAt: number | null; deaths: number; minHp: number } {
  const mem = newBotMemory();
  let deaths = 0, minHp = w.hero.hp;
  for (let i = 0; i < ticksFor(limit); i++) {
    w.step(botBrain(w, mem));
    minHp = Math.min(minHp, w.hero.hp);
    for (const e of w.events) {
      if (e.type === 'heroDeath') deaths++;
      if (e.type === 'cleared') return { clearedAt: w.time, deaths, minHp };
    }
  }
  return { clearedAt: null, deaths, minHp };
}

describe('balance: the play-through bot on the sim', () => {
  it.each([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12])('seed %i: clears all three groups within 240 s with at most one death', (seed) => {
    const w = grottoWorld(grottoEntrance, seed);
    const r = fight(w);
    expect(r.clearedAt, JSON.stringify(r)).not.toBeNull();
    expect(r.clearedAt!).toBeLessThanOrEqual(240);
    expect(r.deaths).toBeLessThanOrEqual(1);
  });

  it('the enemies are a threat: a hero who never fights back falls to beach_crabs_1 after 24-32 hits, within 30 s', () => {
    const w = grottoWorld([grottoEntrance[0]], 1);
    w.pullGroup('beach_crabs_1');
    let hits = 0, died = false;
    for (let i = 0; i < ticksFor(30) && !died; i++) {
      w.step(idle());
      for (const e of w.events) {
        if (e.type === 'damage' && e.target === w.hero.id && e.amount > 0) hits++;
        if (e.type === 'heroDeath') died = true;
      }
    }
    expect(died).toBe(true);
    expect(hits).toBeGreaterThanOrEqual(24);
    expect(hits).toBeLessThanOrEqual(32);
    expect(ABILITIES.potion.charges).toBe(3);
  });
});
