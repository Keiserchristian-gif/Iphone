import { describe, expect, it } from 'vitest';
import { HERO_RADIUS, World } from '../../src/sim/world';
import { TIME_EPS, dealDamage, newHeroState } from '../../src/sim/combat';
import { ABILITIES, AUTO_ATTACK, RESPAWN_DELAY } from '../../src/data/guardian';
import type { EncounterGroup } from '../../src/data/enemies';
import { grottoEntrance } from '../../src/data/encounters/grottoEntrance';
import type { AbilityId, Command, SimEvent } from '../../src/sim/types';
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
  it('two crab groups and one thug group with the brief aggro radii', () => {
    expect(grottoEntrance.map((g) => [g.id, g.aggroRadius, g.members.map((m) => m.kind).join(',')])).toEqual([
      ['beach_crabs_1', 9, 'crab,crab,crab'],
      ['beach_crabs_2', 9, 'crab,crab,crab'],
      ['camp_thugs', 8, 'thug,thug,thug'],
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
        expect(reachable(nav, hs, p, HERO_RADIUS, AUTO_ATTACK.range), `hero reaches ${g.id} member`).toBe(true);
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
    // visible: ahead of the hero at the start (within 45° of the HeroSpawn facing; the third-person camera
    // looks over the low boat between them)
    for (const m of w.groups[0].members) {
      const p = m.entity.pos;
      const off = Math.atan2(p.x - hs.x, p.z - hs.z) - w.heroSpawn.yaw;
      expect(Math.abs(Math.atan2(Math.sin(off), Math.cos(off)))).toBeLessThan(Math.PI / 4);
    }
    expect(count(run(w, ticksFor(5)), 'aggro')).toBe(0);
  });
});

describe('hero death and respawn', () => {
  it('hero death resets enemies and clears target', () => {
    const w = grottoWorld();
    const hs = w.heroSpawn;
    const thrown = w.groups[0].members[0].entity;
    // stir things up: pull the thugs, kill a crab of the second group, move the hero a bit
    w.pullGroup('camp_thugs');
    run(w, ticksFor(1), idle({ move: { x: 0, z: 1 }, cameraYaw: -Math.PI / 2 })); // +x
    const victim = w.groups[1].members[0].entity;
    dealDamage(w, w.hero.id, victim.id, 1000);
    expect(victim.alive).toBe(false);
    // a shield throw in flight towards a beach_crabs_1 crab
    w.heroState.rage = 30;
    const all: Array<SimEvent & { t: number }> = [];
    all.push(...run(w, ticksFor(0.35), idle({ ability: 'shield_throw', target: thrown.id })));
    expect(w.projectiles).toHaveLength(1);
    expect(w.heroState.target).toBe(thrown.id);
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
    expect(w.hero.anim).toEqual({ clip: 'death', startedAt: deathT });

    // dead: commands are ignored
    const deadPos = { ...w.hero.pos };
    const waiting = run(w, ticksFor(3) - 1, idle({ move: { x: 1, z: 0 }, ability: 'potion', target: thrown.id }));
    all.push(...waiting);
    expect(count(waiting, 'respawn')).toBe(0);
    expect(count(waiting, 'heroDeath')).toBe(0);
    expect(count(waiting, 'ability')).toBe(0);
    expect(count(waiting, 'heal')).toBe(0);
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
    expect(w.hero.hp).toBe(240);
    expect(w.heroState).toEqual(newHeroState());
    expect(w.heroState.target).toBeNull();
    expect(w.projectiles).toEqual([]);
    expect(w.pendingHits).toEqual([]);
    for (const e of w.enemies) {
      expect(e.entity.pos).toEqual(e.home);
      expect(e.entity.yaw).toBe(e.homeYaw);
      expect(e.entity.hp).toBe(e.def.maxHp);
      expect(e.entity.alive).toBe(true);
      expect(e.state).toBe('idle');
    }
    for (const g of w.groups) expect(g.aggroed).toBe(false);
    // the dropped shield never hit
    expect(all.filter((e) => e.type === 'damage' && e.target === thrown.id)).toEqual([]);
    // and nobody fights on after the reset
    const after = run(w, ticksFor(3));
    expect(count(after, 'aggro') + count(after, 'damage')).toBe(0);
  });

  it('a dead hero cannot press abilities, drink, roll or auto-attack; its pending hits are dropped', () => {
    const w = grottoWorld([{ id: 'g', aggroRadius: 9, members: [{ kind: 'crab', spawn: 5 }] }]);
    const crab = w.enemies[0].entity;
    w.hero.pos = { x: crab.pos.x - 2, z: crab.pos.z };
    w.heroState.rage = 100;
    w.hero.hp = 100;
    run(w, 1, idle({ ability: 'shield_bash', target: crab.id }));
    expect(w.pendingHits.length).toBeGreaterThan(0);
    dealDamage(w, crab.id, w.hero.id, 10_000);
    const hp = crab.hp;
    const ev: SimEvent[] = [];
    for (const a of ['thunder_clap', 'potion', 'roll', 'shield_throw', 'shield_wall'] as AbilityId[]) ev.push(...run(w, 5, idle({ ability: a, target: crab.id })));
    expect(ev.filter((e) => e.type === 'ability' || e.type === 'heal' || e.type === 'hint' || e.type === 'damage')).toEqual([]);
    expect(w.pendingHits).toEqual([]);
    expect(crab.hp).toBe(hp);
    expect(w.heroState.potions).toBe(3);
    expect(w.heroState.rollUntil).toBe(0);
  });

  it('a press or tap held through the countdown does not fire on the respawn tick', () => {
    const w = grottoWorld([{ id: 'g', aggroRadius: 9, members: [{ kind: 'crab', spawn: 5 }] }]);
    const crab = w.enemies[0].entity;
    dealDamage(w, crab.id, w.hero.id, 10_000);
    // mash Heiltrank (and keep tapping the crab) every tick until the hero is back
    const mash = idle({ ability: 'potion', target: crab.id });
    const ev: Array<SimEvent & { t: number }> = [];
    let respawnTick: SimEvent[] | null = null;
    for (let i = 0; i < ticksFor(RESPAWN_DELAY + 1) && !respawnTick; i++) {
      w.step(mash);
      ev.push(...w.events.map((e) => ({ ...e, t: w.time })));
      if (w.events.some((e) => e.type === 'respawn')) respawnTick = w.events;
    }
    expect(respawnTick).not.toBeNull();
    expect(w.hero.alive).toBe(true);
    expect(ev.filter((e) => e.type === 'ability' || e.type === 'heal' || e.type === 'hint')).toEqual([]);
    expect(w.heroState.potions).toBe(ABILITIES.potion.charges);
    expect(w.heroState.cooldowns.potion).toBe(0);
    expect(w.heroState.gcdUntil).toBe(0);
    expect(w.heroState.target).toBeNull();
    // from the next tick on, commands reach the fresh hero again
    run(w, 1, idle({ target: crab.id }));
    expect(w.heroState.target).toBe(crab.id);
  });

  it('restart() resets everything like a respawn, also from a living hero', () => {
    const w = grottoWorld();
    w.pullGroup('beach_crabs_1');
    run(w, ticksFor(4), idle({ move: { x: 0, z: 1 }, cameraYaw: -Math.PI / 2 }));
    w.heroState.rage = 50;
    w.restart();
    expect(w.hero.pos).toEqual(w.heroSpawn.pos);
    expect(w.hero.hp).toBe(240);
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

/** Scripted hero: targets the nearest live enemy and walks to it, uses shield_bash and thunder_clap
 *  whenever ready and drinks a potion below 35 % HP. */
function bot(w: World): Command {
  const h = w.hero;
  const hs = w.heroState;
  let best: { id: number; d: number; pos: Vec2 } | null = null;
  for (const e of w.enemies) {
    if (!e.entity.alive) continue;
    const d = dist(h.pos, e.entity.pos);
    if (!best || d < best.d) best = { id: e.entity.id, d, pos: e.entity.pos };
  }
  if (!best) return idle();
  const ready = (id: AbilityId) =>
    w.time >= hs.cooldowns[id] - TIME_EPS && (!ABILITIES[id].gcd || w.time >= hs.gcdUntil - TIME_EPS) && hs.rage >= ABILITIES[id].rage;
  const closeEnough = 2.0;
  let move = { x: 0, z: 0 };
  if (best.d > closeEnough) {
    const dx = (best.pos.x - h.pos.x) / best.d, dz = (best.pos.z - h.pos.z) / best.d;
    move = { x: dx, z: -dz }; // cameraYaw 0: stick (x, z) -> world (x, -z)
  }
  const anyInClap = w.enemies.some((e) => e.entity.alive && dist(h.pos, e.entity.pos) <= ABILITIES.thunder_clap.range);
  let ability: AbilityId | null = null;
  if (h.hp < 0.35 * h.maxHp && hs.potions > 0 && ready('potion')) ability = 'potion';
  else if (ready('shield_bash') && best.d <= ABILITIES.shield_bash.range) ability = 'shield_bash';
  else if (ready('thunder_clap') && anyInClap) ability = 'thunder_clap';
  return { move, cameraYaw: 0, ability, target: best.id };
}

/** Runs the bot until `cleared`, `heroDeath` or `limit` seconds; returns which happened first and when. */
function fight(w: World, limit = 120): { outcome: 'cleared' | 'heroDeath' | 'timeout'; t: number; potions: number } {
  const t0 = w.time;
  for (let i = 0; i < ticksFor(limit); i++) {
    w.step(bot(w));
    for (const e of w.events) if (e.type === 'cleared' || e.type === 'heroDeath') return { outcome: e.type, t: w.time - t0, potions: w.heroState.potions };
  }
  return { outcome: 'timeout', t: limit, potions: w.heroState.potions };
}

describe('balance smoke test', () => {
  it('the scripted hero clears beach_crabs_1 alone without dying', () => {
    const w = grottoWorld([grottoEntrance[0]], 1);
    const r = fight(w);
    console.log(`[balance] beach_crabs_1 alone: ${r.outcome} after ${r.t.toFixed(1)} s, hero ${w.hero.hp}/240 HP, ${r.potions} potions left`);
    expect(r.outcome).toBe('cleared');
    expect(w.hero.alive).toBe(true);
  });

  it('the scripted hero dies against all three groups pulled at once within 120 s', () => {
    const w = grottoWorld(grottoEntrance, 1);
    for (const g of grottoEntrance) w.pullGroup(g.id);
    const r = fight(w);
    const left = w.enemies.filter((e) => e.entity.alive).length;
    console.log(`[balance] all three groups: ${r.outcome} after ${r.t.toFixed(1)} s, ${left}/9 enemies alive`);
    expect(r.outcome).toBe('heroDeath');
    expect(r.t).toBeLessThanOrEqual(120);
  });
});
