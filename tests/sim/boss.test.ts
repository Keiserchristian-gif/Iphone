import { describe, expect, it } from 'vitest';
import { BOSS, BOSS_GROTTO_TEST_SPAWN, BOSS_HINTS, bossGroup, type BossMove } from '../../src/data/boss';
import { ENEMIES } from '../../src/data/enemies';
import { HERO, RESPAWN_DELAY } from '../../src/data/demonHunter';
import { inBossTelegraph, type BossTelegraph } from '../../src/sim/bossAi';
import { dealDamage, hitEnemy } from '../../src/sim/combat';
import type { Enemy } from '../../src/sim/enemyAi';
import { NavGrid, type Vec2 } from '../../src/sim/navGrid';
import { TICK, type SimEvent } from '../../src/sim/types';
import { World } from '../../src/sim/world';
import { botBrain, newBotMemory } from '../e2e/support/bot';
import { grottoGrid, idle, ticksFor } from './fixtures';

/** An open 60 m x 60 m floor (cell 0.5, origin -30): room for every move. */
function openGrid(): NavGrid {
  const n = 120;
  return NavGrid.fromCells(-30, -30, 0.5, n, n, new Uint8Array(n * n).fill(1));
}

const HOME: Vec2 = { x: 4, z: 0 };

/** Hero at `hero` (default 4 m west of the boss, in front of it: it faces the hero spawn), boss at HOME. */
function arena(hero: Vec2 = { x: 0, z: 0 }, seed = 7): { w: World; boss: Enemy } {
  const w = new World(openGrid(), seed, { pos: hero, yaw: Math.PI / 2 });
  const boss = w.spawnBoss(HOME);
  return { w, boss };
}

const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.z - b.z);
type Ev = SimEvent & { t: number };

/** Steps until `pred` (checked after every tick) or `limit` s; returns all events. */
function until(w: World, pred: (ev: SimEvent[]) => boolean, limit = 10, log: Ev[] = []): Ev[] {
  for (let i = 0; i < ticksFor(limit); i++) {
    w.step(idle());
    for (const e of w.events) log.push({ ...e, t: w.time });
    if (pred(w.events)) return log;
  }
  throw new Error(`until: not reached in ${limit} s`);
}
const bossEv = (what: string) => (ev: SimEvent[]) => ev.some((e) => e.type === 'boss' && e.what === what);
const heroHits = (w: World, ev: Ev[]) => ev.filter((e) => e.type === 'damage' && e.target === w.hero.id && e.amount > 0);

/** Forces the boss's choice: `world.rng` returns `r` (0 picks the first option that fits, ~1 the last). */
const fixRng = (w: World, r: number) => (w.rng = () => r);

describe('the Abgrundkrabbe: data and spawning', () => {
  it('is a heavy enemy kind with the brief numbers and a German name', () => {
    const d = ENEMIES.boss;
    expect(d.name).toBe('Abgrundkrabbe');
    expect(d.maxHp).toBeGreaterThanOrEqual(12000);
    expect(d.maxHp).toBeLessThanOrEqual(18000);
    expect(d.interruptChance).toBe(0);
    expect(d.knockbackTaken).toBe(0);
    expect(d.stunTaken).toBe(0);
    expect(d.heavy).toBe(true);
    expect(BOSS.scale).toBeCloseTo(2.6);
    expect(d.bodyRadius).toBeGreaterThan(2 * ENEMIES.crab.bodyRadius);
    expect(BOSS.claw.arc).toBeCloseTo((120 * Math.PI) / 180);
    expect([BOSS.claw.windup, BOSS.stomp.windup, BOSS.charge.windup]).toEqual([1.0, 1.2, 1.1]);
    expect(BOSS.stomp.radius).toBeCloseTo(4.5);
    expect(BOSS.charge.length).toBe(12);
    expect(BOSS.leashRadius).toBe(16);
    expect(BOSS.phase2At).toBe(0.5);
    expect(BOSS.phase2Pace).toBeCloseTo(1.2);
  });

  it('bossGroup / World.spawnBoss put it at its spawn with a hidden brood pool in the same group', () => {
    expect(bossGroup(3)).toEqual({ id: 'boss_abgrundkrabbe', aggroRadius: BOSS.aggroRadius, members: [{ kind: 'boss', spawn: 3 }] });
    const w = new World(openGrid(), 1, { pos: { x: -10, z: 0 }, yaw: 0 });
    w.spawnEncounter([bossGroup(1, 'boss_test')], [{ x: 9, z: 9 }, HOME]);
    const b = w.bossEnemy!;
    expect(b.entity).toMatchObject({ kind: 'boss', hp: ENEMIES.boss.maxHp, alive: true, pos: HOME });
    expect(b.group.id).toBe('boss_test');
    expect(b.boss!.brood).toHaveLength(BOSS.summon.pool);
    for (const m of b.boss!.brood) {
      expect(m.state).toBe('dormant');
      expect(m.entity.alive).toBe(false);
      expect(m.entity.kind).toBe('crab');
      expect(m.group).toBe(b.group);
      expect(w.enemyOf(m.entity.id)).toBe(m);
    }
    // the brood does not count as an enemy left standing
    expect(w.enemies.filter((e) => e.entity.alive)).toHaveLength(1);
  });

  it('the grotto test spawn fits it and HeroSpawn starts out of its aggro radius', () => {
    const nav = grottoGrid();
    expect(nav.canStand(BOSS_GROTTO_TEST_SPAWN, BOSS.radius)).toBe(true);
    expect(dist(nav.heroSpawn!, BOSS_GROTTO_TEST_SPAWN)).toBeGreaterThan(BOSS.aggroRadius);
  });

  it('pulls at its aggro radius', () => {
    const { w, boss } = arena({ x: HOME.x - BOSS.aggroRadius - 0.5, z: 0 });
    w.step(idle());
    expect(boss.group.aggroed).toBe(false);
    w.hero.pos = { x: HOME.x - BOSS.aggroRadius + 0.2, z: 0 };
    w.step(idle());
    expect(w.events).toContainEqual({ type: 'aggro', group: 'boss_abgrundkrabbe' });
    expect(boss.state).not.toBe('idle');
  });
});

describe('the Abgrundkrabbe: telegraphs', () => {
  it('Scherenhieb: a 120° cone in front, 1.0 s wind-up, heavy damage only at its end', () => {
    const { w, boss } = arena();
    fixRng(w, 0); // claw (first option), lowest roll
    w.pullGroup(boss.group.id);
    const ev = until(w, bossEv('claw'));
    const t0 = ev[ev.length - 1].t;
    const tele = boss.boss!.tele as BossTelegraph;
    expect(tele).toMatchObject({ shape: 'cone', reach: BOSS.claw.reach });
    expect(tele.arc).toBeCloseTo(BOSS.claw.arc);
    expect(boss.hitAt! - boss.windupAt!).toBeCloseTo(BOSS.claw.windup);
    const log: Ev[] = [];
    until(w, () => boss.hitAt === null, 3, log);
    const hits = heroHits(w, log);
    expect(hits).toHaveLength(1);
    expect(hits[0].t - t0).toBeCloseTo(BOSS.claw.windup, 5);
    expect((hits[0] as { amount: number }).amount).toBe(Math.round(BOSS.claw.min * HERO.damageTaken));
  });

  it('Scherenhieb misses a hero who left the cone before its end', () => {
    const { w, boss } = arena();
    fixRng(w, 0);
    w.pullGroup(boss.group.id);
    until(w, bossEv('claw'));
    w.hero.pos = { x: HOME.x + 3.2, z: 0 }; // behind it
    const log: Ev[] = [];
    until(w, () => boss.hitAt === null, 3, log);
    expect(heroHits(w, log)).toHaveLength(0);
  });

  it('Panzerstampfer: a 4.5 m circle round it, 1.2 s wind-up, damage and a push out of it', () => {
    const { w, boss } = arena({ x: HOME.x, z: 3.4 });
    boss.entity.yaw = Math.PI; // she stands behind it: the claws do not reach, it stamps
    fixRng(w, 0);
    w.pullGroup(boss.group.id);
    const ev = until(w, bossEv('stomp'));
    const t0 = ev[ev.length - 1].t;
    expect(boss.boss!.tele).toMatchObject({ shape: 'circle', reach: BOSS.stomp.radius, x: boss.entity.pos.x, z: boss.entity.pos.z });
    expect(boss.hitAt! - t0).toBeCloseTo(BOSS.stomp.windup);
    const centre = { x: boss.boss!.tele!.x, z: boss.boss!.tele!.z };
    const log: Ev[] = [];
    until(w, bossEv('quake'), 3, log);
    const hits = heroHits(w, log);
    expect(hits).toHaveLength(1);
    expect(hits[0].t - t0).toBeCloseTo(BOSS.stomp.windup, 5);
    run(w, 0.6);
    expect(dist(w.hero.pos, centre)).toBeGreaterThan(BOSS.stomp.radius + 1);
  });

  it('Abgrundwelle: a 12 m strip aimed at the hero, 1.1 s wind-up, then it rushes along it and hits her on the way', () => {
    const { w, boss } = arena({ x: HOME.x - 9, z: 0 });
    w.pullGroup(boss.group.id);
    const ev = until(w, bossEv('charge'));
    const t0 = ev[ev.length - 1].t;
    const tele = boss.boss!.tele as BossTelegraph;
    expect(tele.shape).toBe('line');
    expect(tele.reach).toBeCloseTo(BOSS.charge.length);
    expect(tele.width).toBeCloseTo(BOSS.charge.width);
    expect(inBossTelegraph(tele, w.hero.pos, w.hero.radius)).toBe(true);
    const from = { ...boss.entity.pos };
    expect(boss.hitAt! - t0).toBeCloseTo(BOSS.charge.windup);
    // nothing hits during the wind-up, it does not move
    const log: Ev[] = [];
    until(w, () => boss.hitAt === null, 3, log);
    expect(heroHits(w, log)).toHaveLength(0);
    expect(dist(boss.entity.pos, from)).toBeLessThan(0.05);
    until(w, () => boss.boss!.charge === null, 2, log);
    const hits = heroHits(w, log);
    expect(hits).toHaveLength(1);
    expect(hits[0].t).toBeGreaterThan(t0 + BOSS.charge.windup);
    expect(dist(boss.entity.pos, from)).toBeGreaterThan(BOSS.charge.length - BOSS.bodyRadius - 0.6);
    // thrown out of its way
    run(w, 0.5);
    expect(Math.abs(w.hero.pos.z)).toBeGreaterThan(BOSS.charge.width / 2);
  });

  it('a strip with the hero beside it misses her', () => {
    const { w, boss } = arena({ x: HOME.x - 9, z: 0 });
    w.pullGroup(boss.group.id);
    until(w, bossEv('charge'));
    w.hero.pos = { x: HOME.x - 6, z: BOSS.charge.width / 2 + w.hero.radius + 0.3 };
    const log: Ev[] = [];
    until(w, () => boss.hitAt === null, 3, log);
    until(w, () => boss.boss!.charge === null, 2, log);
    expect(heroHits(w, log)).toHaveLength(0);
  });

  it('inBossTelegraph: cone, circle and strip edges count the hero disc', () => {
    const cone: BossTelegraph = { shape: 'cone', x: 0, z: 0, yaw: 0, reach: 5, arc: Math.PI / 2, width: 0 };
    expect(inBossTelegraph(cone, { x: 0, z: 5.3 }, 0.4)).toBe(true);
    expect(inBossTelegraph(cone, { x: 0, z: 5.5 }, 0.4)).toBe(false);
    expect(inBossTelegraph(cone, { x: 0, z: -3 }, 0.4)).toBe(false);
    const circle: BossTelegraph = { ...cone, shape: 'circle', reach: 4.5 };
    expect(inBossTelegraph(circle, { x: -4.8, z: 0 }, 0.4)).toBe(true);
    expect(inBossTelegraph(circle, { x: -5, z: 0 }, 0.4)).toBe(false);
    const line: BossTelegraph = { ...cone, shape: 'line', reach: 12, width: 2.8 };
    expect(inBossTelegraph(line, { x: 1.7, z: 11 }, 0.4)).toBe(true);
    expect(inBossTelegraph(line, { x: 1.9, z: 11 }, 0.4)).toBe(false);
    expect(inBossTelegraph(line, { x: 0, z: 12.5 }, 0.4)).toBe(false);
  });
});

/** Steps `seconds` of idle commands; returns the events. */
function run(w: World, seconds: number): Ev[] {
  const out: Ev[] = [];
  for (let i = 0; i < ticksFor(seconds); i++) {
    w.step(idle());
    for (const e of w.events) out.push({ ...e, t: w.time });
  }
  return out;
}

describe('the Abgrundkrabbe: no interrupt, no stun, no push', () => {
  it('hero hits, stuns and knockback during a wind-up change nothing: the blow lands on time', () => {
    const { w, boss } = arena();
    fixRng(w, 0);
    w.pullGroup(boss.group.id);
    until(w, bossEv('claw'));
    const hitAt = boss.hitAt!;
    const pos = { ...boss.entity.pos };
    const log: Ev[] = [];
    while (boss.hitAt !== null) {
      hitEnemy(w, boss.entity, 15, { kind: 'glaive', stun: 1.2, knockback: 2 });
      hitEnemy(w, boss.entity, 15, { kind: 'slam', stun: 0.6, knockback: 0.9 });
      w.step(idle());
      for (const e of w.events) log.push({ ...e, t: w.time });
    }
    expect(log.filter((e) => e.type === 'interrupt')).toHaveLength(0);
    expect(boss.stunUntil).toBe(0);
    expect(dist(boss.entity.pos, pos)).toBeLessThan(1e-9);
    expect(heroHits(w, log)).toHaveLength(1);
    expect(log.find((e) => e.type === 'damage' && e.target === w.hero.id)!.t).toBeCloseTo(hitAt, 5);
  });

  it('it does not flinch (no hit clip) and shoves the hero aside instead of giving way', () => {
    const { w, boss } = arena({ x: HOME.x - 2, z: 0 });
    const clip = boss.entity.anim.clip;
    dealDamage(w, w.hero.id, boss.entity.id, 10);
    w.step(idle());
    expect(boss.entity.anim.clip).toBe(clip);
    expect(dist(boss.entity.pos, HOME)).toBeLessThan(0.3);
    expect(dist(w.hero.pos, boss.entity.pos)).toBeGreaterThanOrEqual(BOSS.bodyRadius + w.hero.radius - 1e-6);
  });
});

describe('the Abgrundkrabbe: phase 2 and its brood', () => {
  it('at half HP: a German hint, a roar, then it calls 2-3 crabs and every wind-up is 20 % shorter', () => {
    const { w, boss } = arena();
    fixRng(w, 0);
    w.pullGroup(boss.group.id);
    w.step(idle());
    dealDamage(w, w.hero.id, boss.entity.id, boss.entity.maxHp * 0.49);
    let ev = run(w, TICK);
    expect(ev.filter((e) => e.type === 'boss' && e.what === 'phase2')).toHaveLength(0);
    dealDamage(w, w.hero.id, boss.entity.id, boss.entity.maxHp * 0.02);
    ev = run(w, TICK);
    expect(ev).toContainEqual(expect.objectContaining({ type: 'hint', text: BOSS_HINTS.phase2 }));
    expect(ev).toContainEqual(expect.objectContaining({ type: 'boss', what: 'phase2' }));
    expect(boss.boss!.phase).toBe(2);
    w.hero.hp = 1e6; // she only watches
    w.hero.maxHp = 1e6;
    const log = until(w, bossEv('summon'), 5);
    const t0 = log[log.length - 1].t;
    expect(boss.hitAt! - t0).toBeCloseTo(BOSS.summon.windup / BOSS.phase2Pace);
    until(w, () => boss.hitAt === null, 3);
    const alive = boss.boss!.brood.filter((m) => m.entity.alive);
    expect(alive.length).toBeGreaterThanOrEqual(BOSS.summon.min);
    expect(alive.length).toBeLessThanOrEqual(BOSS.summon.maxAlive);
    for (const m of alive) {
      expect(m.state).toBe('chase');
      expect(m.entity.hp).toBe(ENEMIES.crab.maxHp);
      expect(w.nav.canStand(m.entity.pos, ENEMIES.crab.radius)).toBe(true);
      expect(dist(m.entity.pos, boss.entity.pos)).toBeGreaterThanOrEqual(BOSS.bodyRadius + ENEMIES.crab.bodyRadius - 0.3);
    }
    // its next claw winds up 20 % faster
    const y = boss.entity.yaw;
    w.hero.pos = { x: boss.entity.pos.x + 3.6 * Math.sin(y), z: boss.entity.pos.z + 3.6 * Math.cos(y) };
    const next = until(w, (e) => e.some((x) => x.type === 'boss' && (x.what === 'claw' || x.what === 'stomp')), 10);
    const what = (next[next.length - 1] as { what: BossMove }).what;
    const windup = what === 'claw' ? BOSS.claw.windup : BOSS.stomp.windup;
    expect(boss.hitAt! - boss.windupAt!).toBeCloseTo(windup / BOSS.phase2Pace);
  });

  it('never more than three of its brood alive, called again after they fall', () => {
    const { w, boss } = arena();
    w.pullGroup(boss.group.id);
    w.step(idle());
    dealDamage(w, w.hero.id, boss.entity.id, boss.entity.maxHp * 0.6);
    let maxAlive = 0, calls = 0, kills = 0;
    for (let i = 0; i < ticksFor(90); i++) {
      w.heroState.invulnUntil = w.time + 1; // she cannot die here
      w.step(idle());
      for (const e of w.events) if (e.type === 'boss' && e.what === 'summon') calls++;
      const alive = boss.boss!.brood.filter((m) => m.entity.alive);
      maxAlive = Math.max(maxAlive, alive.length);
      expect(alive.length).toBeLessThanOrEqual(BOSS.summon.maxAlive);
      // every 12 s she kills what is there
      if (i % ticksFor(12) === 0) for (const m of alive) (dealDamage(w, w.hero.id, m.entity.id, 1000), kills++);
    }
    expect(maxAlive).toBe(BOSS.summon.maxAlive);
    expect(calls).toBeGreaterThanOrEqual(3);
    expect(kills).toBeGreaterThanOrEqual(5);
  });

  it('its death takes the brood with it, emits `defeated` and `cleared`', () => {
    const { w, boss } = arena();
    w.pullGroup(boss.group.id);
    w.step(idle());
    dealDamage(w, w.hero.id, boss.entity.id, boss.entity.maxHp * 0.6);
    w.hero.hp = w.hero.maxHp = 1e6;
    until(w, () => boss.boss!.brood.some((m) => m.entity.alive), 10);
    const log: Ev[] = [];
    dealDamage(w, w.hero.id, boss.entity.id, 1e5);
    log.push(...run(w, 0.5));
    expect(log).toContainEqual(expect.objectContaining({ type: 'boss', what: 'defeated' }));
    expect(log.filter((e) => e.type === 'cleared')).toHaveLength(1);
    expect(boss.boss!.brood.every((m) => !m.entity.alive)).toBe(true);
    expect(boss.state).toBe('dead');
    expect(boss.entity.anim).toMatchObject({ clip: 'death', rate: BOSS.deathRate });
  });
});

describe('the Abgrundkrabbe: resets', () => {
  it('leash: the hero out of its 16 m ring for a moment -> full HP, brood gone, it walks home and waits', () => {
    const { w, boss } = arena();
    w.pullGroup(boss.group.id);
    w.step(idle());
    dealDamage(w, w.hero.id, boss.entity.id, boss.entity.maxHp * 0.6);
    w.hero.hp = w.hero.maxHp = 1e6;
    until(w, () => boss.boss!.brood.some((m) => m.entity.alive), 10);
    // a dodge out of the ring and back is not leaving it
    w.hero.pos = { x: HOME.x - BOSS.leashRadius - 1, z: 0 };
    run(w, BOSS.leashGrace / 2);
    w.hero.pos = { x: HOME.x - 5, z: 0 };
    expect(run(w, 0.5).some((e) => e.type === 'boss' && e.what === 'leash')).toBe(false);
    w.hero.pos = { x: HOME.x - BOSS.leashRadius - 1, z: 0 };
    const log = until(w, bossEv('leash'), BOSS.leashGrace + 0.5);
    expect(log).toContainEqual(expect.objectContaining({ type: 'hint', text: BOSS_HINTS.leash }));
    expect(boss.entity.hp).toBe(boss.entity.maxHp);
    expect(boss.group.aggroed).toBe(false);
    expect(boss.boss!.phase).toBe(1);
    expect(boss.state).toBe('return');
    expect(boss.boss!.brood.every((m) => !m.entity.alive)).toBe(true);
    // the hero comes within its aggro radius while it walks home: it does not turn round
    w.hero.pos = { x: boss.entity.pos.x - BOSS.aggroRadius + 1, z: boss.entity.pos.z };
    expect(run(w, 0.2).some((e) => e.type === 'aggro')).toBe(false);
    w.hero.pos = { x: HOME.x - BOSS.leashRadius - 1, z: 0 };
    until(w, () => boss.state === 'idle', 20);
    expect(dist(boss.entity.pos, HOME)).toBeLessThan(0.06);
    // and it can be pulled again
    w.hero.pos = { x: HOME.x - 5, z: 0 };
    expect(run(w, 0.2).some((e) => e.type === 'aggro')).toBe(true);
  });

  it('the hero dies: after the respawn the boss is back home at full HP in phase 1, brood hidden', () => {
    const { w, boss } = arena({ x: HOME.x - 12, z: 0 });
    w.pullGroup(boss.group.id);
    w.step(idle());
    dealDamage(w, w.hero.id, boss.entity.id, boss.entity.maxHp * 0.6);
    until(w, () => boss.boss!.brood.some((m) => m.entity.alive), 10);
    w.hero.hp = 0;
    w.hero.alive = false;
    const log = run(w, RESPAWN_DELAY + 0.2);
    expect(log.filter((e) => e.type === 'respawn')).toHaveLength(1);
    expect(boss.entity.hp).toBe(boss.entity.maxHp);
    expect(boss.entity.pos).toEqual(HOME);
    expect(boss.state).toBe('idle');
    expect(boss.boss!.phase).toBe(1);
    expect(boss.boss!.move).toBeNull();
    expect(boss.boss!.brood.every((m) => m.state === 'dormant' && !m.entity.alive)).toBe(true);
  });

  it('a boss killed stays dead through a later hero death; restart() brings it back', () => {
    const { w, boss } = arena();
    w.pullGroup(boss.group.id);
    w.step(idle());
    dealDamage(w, w.hero.id, boss.entity.id, 1e5);
    run(w, 0.5);
    w.hero.hp = 0;
    w.hero.alive = false;
    run(w, RESPAWN_DELAY + 0.2);
    expect(boss.entity.alive).toBe(false);
    expect(boss.boss!.defeated).toBe(true);
    w.restart();
    expect(boss.entity.alive).toBe(true);
    expect(boss.entity.hp).toBe(boss.entity.maxHp);
    expect(boss.boss!.defeated).toBe(false);
  });

  it('cannot be reached (a passage too narrow for it): it faces her where it stands, then gives up', () => {
    // a wall at x = 0 with a 1.2 m gap: the hero (0.4 m) passes, the boss (0.9 m) does not
    const n = 120;
    const cells = new Uint8Array(n * n).fill(1);
    for (let iz = 0; iz < n; iz++) {
      const z = -30 + iz * 0.5;
      if (z >= -0.5 && z < 0.5) continue;
      cells[iz * n + 60] = cells[iz * n + 61] = 0; // x in [0, 1)
    }
    const w = new World(NavGrid.fromCells(-30, -30, 0.5, n, n, cells), 3, { pos: { x: -6, z: 6 }, yaw: 0 });
    const boss = w.spawnBoss({ x: 8, z: 4 });
    w.pullGroup(boss.group.id);
    const log = until(w, bossEv('leash'), BOSS.unreachable + 8);
    expect(log.some((e) => e.type === 'boss' && e.what === 'leash')).toBe(true);
    expect(boss.entity.hp).toBe(boss.entity.maxHp);
  });
});

/** Runs the play-through bot against the boss on the grotto (its `?boss=1` spawn) until it dies or `limit` s. */
function botVsBoss(seed: number, limit = 200) {
  const nav = grottoGrid();
  const hs = nav.heroSpawn!;
  const w = new World(nav, seed, { pos: { x: hs.x, z: hs.z }, yaw: hs.yaw });
  const boss = w.spawnBoss(BOSS_GROTTO_TEST_SPAWN);
  const mem = newBotMemory();
  let aggroAt: number | null = null, deaths = 0, taken = 0;
  const moves: Record<string, number> = {};
  for (let i = 0; i < ticksFor(limit); i++) {
    w.step(botBrain(w, mem));
    for (const e of w.events) {
      if (e.type === 'aggro') aggroAt ??= w.time;
      if (e.type === 'heroDeath') deaths++;
      if (e.type === 'damage' && e.target === w.hero.id) taken += e.amount;
      if (e.type === 'boss') moves[e.what] = (moves[e.what] ?? 0) + 1;
      if (e.type === 'boss' && e.what === 'defeated') return { killedIn: w.time - aggroAt!, deaths, taken, moves, world: w };
    }
  }
  return { killedIn: null, deaths, taken, moves, world: w };
}

describe('the Abgrundkrabbe: balance and determinism', () => {
  it.each([1, 2, 3, 4, 5, 6])('seed %i: the play-through bot kills it in 55-100 s without dying, seeing every move', (seed) => {
    const r = botVsBoss(seed);
    const info = JSON.stringify({ ...r, world: undefined });
    expect(r.killedIn, info).not.toBeNull();
    expect(r.killedIn!, info).toBeGreaterThanOrEqual(55);
    expect(r.killedIn!, info).toBeLessThanOrEqual(100);
    expect(r.deaths, info).toBe(0);
    for (const m of ['claw', 'stomp', 'charge', 'summon', 'phase2']) expect(r.moves[m], `${m} ${info}`).toBeGreaterThan(0);
  });

  it('a careless hero (stands in front of it and only swings) dies, the boss still above 60 %', () => {
    for (const seed of [1, 2, 3]) {
      const nav = grottoGrid();
      const hs = nav.heroSpawn!;
      const w = new World(nav, seed, { pos: { x: hs.x, z: hs.z }, yaw: hs.yaw });
      const boss = w.spawnBoss(BOSS_GROTTO_TEST_SPAWN);
      let died = false;
      for (let i = 0; i < ticksFor(60) && !died; i++) {
        const h = w.hero.pos, b = boss.entity.pos;
        const dx = b.x - h.x, dz = b.z - h.z, l = Math.hypot(dx, dz);
        w.step(idle({ move: l > 3.5 ? { x: dx / l, z: -dz / l } : { x: 0, z: 0 }, attack: l < 5 }));
        died = w.events.some((e) => e.type === 'heroDeath');
      }
      expect(died).toBe(true);
      expect(boss.entity.hp / boss.entity.maxHp).toBeGreaterThan(0.6);
    }
  });

  it('is deterministic: the same seed and commands give the same fight', () => {
    const trace = (seed: number) => {
      const nav = grottoGrid();
      const hs = nav.heroSpawn!;
      const w = new World(nav, seed, { pos: { x: hs.x, z: hs.z }, yaw: hs.yaw });
      w.spawnBoss(BOSS_GROTTO_TEST_SPAWN);
      const mem = newBotMemory();
      const out: unknown[] = [];
      for (let i = 0; i < ticksFor(45); i++) {
        w.step(botBrain(w, mem));
        if (i % 10 === 0) out.push([...w.entities.values()].map((e) => [e.pos.x, e.pos.z, e.hp, e.alive, e.anim.clip]));
        out.push(w.events);
      }
      return JSON.stringify(out);
    };
    const a = trace(4);
    expect(trace(4)).toBe(a);
    expect(trace(5)).not.toBe(a);
  });
});
