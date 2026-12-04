/**
 * The Abgrundkrabbe's AI (src/data/boss.ts has every number). It walks at the hero like any enemy (NavGrid
 * paths, slow turn), and when its rest is over and she stands where a move reaches, it starts one of three
 * telegraphed attacks or, in phase 2, calls its brood:
 * - Scherenhieb: a 120° cone in front, locked at the wind-up's start;
 * - Panzerstampfer: a circle round itself, with a push out of it;
 * - Abgrundwelle: a strip aimed at the hero, then it rushes along the strip and hits what it passes;
 * - Brut rufen: two or three crabs of its brood (normal crabs, hidden until called) appear round it.
 * Nothing interrupts a wind-up. Below half HP (phase 2) every wind-up and rest is 20 % shorter. Past
 * BOSS.leashRadius from its spawn it gives up: full HP, brood gone, back home. Randomness only from world.rng.
 */
import { BOSS, BOSS_HINTS, type BossMove } from '../data/boss';
import { ENEMIES, ENEMY_ATTACK_CLIP_IMPACT, ENEMY_CLIPS } from '../data/enemies';
import { turnTowards, wrapPi, yawOf } from './angles';
import { TIME_EPS, dealDamage, pushHero } from './combat';
import { addEnemy, chaseStep, makeDormant, startChase, type Enemy } from './enemyAi';
import type { Vec2 } from './navGrid';
import { distance } from './targeting';
import { TICK } from './types';
import type { World } from './world';

/** A ground telegraph: a cone (`reach`, full angle `arc`), a circle (`reach`) or a strip (`reach` long from
 *  (x, z) along `yaw`, `width` wide). */
export interface BossTelegraph {
  shape: 'cone' | 'circle' | 'line';
  x: number;
  z: number;
  yaw: number;
  reach: number;
  arc: number;
  width: number;
}

/** The rush of an Abgrundwelle in progress. */
export interface BossCharge {
  from: Vec2;
  dir: Vec2;
  travel: number;
  startAt: number;
  hit: boolean;
}

export interface BossState {
  phase: 1 | 2;
  /** The move winding up (or the charge rushing), else null. */
  move: BossMove | null;
  /** Its ground telegraph (null for Brut rufen and between moves). */
  tele: BossTelegraph | null;
  charge: BossCharge | null;
  /** The last move started and how many times in a row. */
  last: BossMove | null;
  repeats: number;
  /** Brut rufen is possible from this time on (phase 2). */
  summonReadyAt: number;
  /** Its brood crabs (World.enemies too), dormant until called. */
  brood: Enemy[];
  /** Killed; stays dead through hero respawns (World.restart revives it). */
  defeated: boolean;
  /** Since when the hero has been outside BOSS.leashRadius (null: inside). */
  outsideSince: number | null;
  /** Chasing: the closest it has come to the hero since `closestAt` (reset when she moves well away). */
  closest: number;
  closestAt: number;
}

const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.z - b.z);
const facing = (yaw: number): Vec2 => ({ x: Math.sin(yaw), z: Math.cos(yaw) });

/** Wind-ups and rests are divided by this (phase 2: 20 % faster). */
export const bossPace = (b: BossState): number => (b.phase === 2 ? BOSS.phase2Pace : 1);

function newBossState(): BossState {
  return { phase: 1, move: null, tele: null, charge: null, last: null, repeats: 0, summonReadyAt: 0, brood: [], defeated: false, outsideSince: null, closest: Infinity, closestAt: 0 };
}

/** Gives a freshly spawned boss its state and its brood pool (dormant crabs at its spawn, same group). */
export function createBoss(world: World, e: Enemy): void {
  e.boss = newBossState();
  for (let i = 0; i < BOSS.summon.pool; i++) {
    const m = addEnemy(world, ENEMIES.crab, e.group, e.home, e.homeYaw);
    m.broodOf = e;
    makeDormant(world, m);
    e.boss.brood.push(m);
  }
}

/** Back to the start of the fight (respawn, restart): phase 1, nothing in progress. */
export function resetBoss(e: Enemy): void {
  const brood = e.boss!.brood;
  e.boss = newBossState();
  e.boss.brood = brood;
}

/** Drops the move in progress (hero death). */
export function cancelBoss(e: Enemy): void {
  const b = e.boss!;
  b.move = null;
  b.tele = null;
  b.charge = null;
}

/** On the pull: the first move waits a moment. */
export function onBossPull(world: World, e: Enemy): void {
  e.nextSwingAt = Math.max(e.nextSwingAt, world.time + BOSS.openingDelay);
}

/** Its brood leaves with it (death or leash): every live brood crab falls. */
function dismissBrood(world: World, e: Enemy): void {
  for (const m of e.boss!.brood) {
    if (!m.entity.alive) continue;
    m.entity.alive = false;
    m.entity.hp = 0;
    m.lastHp = 0; // not "damaged": the group must not be pulled again by it
    m.windupAt = m.hitAt = null;
    world.events.push({ type: 'death', entity: m.entity.id });
  }
}

export function onBossDeath(world: World, e: Enemy): void {
  const b = e.boss!;
  cancelBoss(e);
  b.defeated = true;
  e.entity.anim = { clip: ENEMY_CLIPS.death, startedAt: world.time, rate: BOSS.deathRate };
  dismissBrood(world, e);
  world.events.push({ type: 'boss', entity: e.entity.id, what: 'defeated' });
}

/** True when a disc of radius `r` at `p` touches the telegraph. */
export function inBossTelegraph(t: BossTelegraph, p: Vec2, r: number): boolean {
  const dx = p.x - t.x, dz = p.z - t.z;
  const d = Math.hypot(dx, dz);
  switch (t.shape) {
    case 'circle':
      return d <= t.reach + r;
    case 'cone':
      if (d > t.reach + r) return false;
      if (d <= r) return true;
      return Math.abs(wrapPi(yawOf(dx, dz) - t.yaw)) <= t.arc / 2 + Math.asin(Math.min(1, r / d));
    case 'line': {
      const f = facing(t.yaw);
      const along = dx * f.x + dz * f.z;
      const across = Math.abs(dx * f.z - dz * f.x);
      return along >= -r && along <= t.reach + r && across <= t.width / 2 + r;
    }
  }
}

const roll = (world: World, a: { min: number; max: number }) => a.min + Math.floor(world.rng() * (a.max - a.min + 1));

/** How far (m) the boss can rush straight along `dir` from where it stands (0.25 m steps, at most `max`). */
function clearRun(world: World, e: Enemy, dir: Vec2, max: number): number {
  const p = e.entity.pos;
  const step = 0.25;
  let ok = 0;
  for (let s = step; s <= max + 1e-9; s += step) {
    if (!world.nav.canStand({ x: p.x + dir.x * s, z: p.z + dir.z * s }, e.def.radius)) return ok;
    ok = s;
  }
  return world.nav.canStand({ x: p.x + dir.x * max, z: p.z + dir.z * max }, e.def.radius) ? max : ok;
}

const chargeTravel = (world: World, e: Enemy, yaw: number) => clearRun(world, e, facing(yaw), BOSS.charge.length - BOSS.bodyRadius);

/** Brood crabs that can be called now: dormant ones, or dead ones whose bodies have sunk. */
function callable(world: World, b: BossState): Enemy[] {
  return b.brood.filter(
    (m) => m.state === 'dormant' || (m.state === 'dead' && world.time - m.entity.anim.startedAt >= BOSS.summon.recycleAfter - TIME_EPS),
  );
}

const broodAlive = (b: BossState) => b.brood.filter((m) => m.entity.alive).length;

/** How many crabs a call would bring now. */
export function summonable(world: World, b: BossState): number {
  return Math.max(0, Math.min(BOSS.summon.maxAlive - broodAlive(b), callable(world, b).length));
}

/** The next move, or null to keep walking: Brut rufen when due in phase 2, else a weighted pick among the
 *  moves that reach the hero (never the same move more than BOSS.maxRepeat times in a row if another fits). */
function pickMove(world: World, e: Enemy, d: number, off: number, want: number): BossMove | null {
  const b = e.boss!;
  if (b.phase === 2 && world.time >= b.summonReadyAt - TIME_EPS && summonable(world, b) > 0) return 'summon';
  const options: Array<[BossMove, number]> = [];
  if (d <= BOSS.claw.range && off <= BOSS.clawFacing) options.push(['claw', 3]);
  // at its flank or behind it the claws do not reach: it stamps
  if (d <= BOSS.stomp.range) options.push(['stomp', off <= BOSS.clawFacing ? 1.2 : 4]);
  const c = BOSS.charge;
  if (d >= c.closeRange && d <= c.maxRange && off <= BOSS.chargeFacing) {
    const travel = chargeTravel(world, e, want);
    if (travel >= Math.max(c.minTravel, d - BOSS.bodyRadius)) options.push(['charge', d >= c.minRange ? 4 : 1.4]);
  }
  if (!options.length) return null;
  const pool = options.length > 1 && b.repeats >= BOSS.maxRepeat ? options.filter(([m]) => m !== b.last) : options;
  const total = pool.reduce((s, [, w]) => s + w, 0);
  let r = world.rng() * total;
  for (const [m, w] of pool) {
    if (r < w) return m;
    r -= w;
  }
  return pool[pool.length - 1][0];
}

function startMove(world: World, e: Enemy, move: BossMove, want: number): void {
  const b = e.boss!;
  const en = e.entity;
  const now = world.time;
  const pace = bossPace(b);
  b.repeats = b.last === move ? b.repeats + 1 : 1;
  b.last = move;
  b.move = move;
  e.state = 'attack';
  e.path = [];
  const at = { x: en.pos.x, z: en.pos.z };
  let windup: number, after: number;
  switch (move) {
    case 'claw': {
      const c = BOSS.claw;
      windup = c.windup / pace;
      after = (c.active + c.recovery) / pace;
      b.tele = { shape: 'cone', ...at, yaw: en.yaw, reach: c.reach, arc: c.arc, width: 0 };
      const rate = c.clipRate * pace;
      en.anim = { clip: ENEMY_CLIPS.attack, startedAt: now + windup - ENEMY_ATTACK_CLIP_IMPACT / rate, rate };
      break;
    }
    case 'stomp': {
      const c = BOSS.stomp;
      windup = c.windup / pace;
      after = (c.active + c.recovery) / pace;
      b.tele = { shape: 'circle', ...at, yaw: en.yaw, reach: c.radius, arc: Math.PI * 2, width: 0 };
      const rate = c.clipRate * pace;
      en.anim = { clip: ENEMY_CLIPS.attack, startedAt: now + windup - ENEMY_ATTACK_CLIP_IMPACT / rate, rate };
      break;
    }
    case 'charge': {
      const c = BOSS.charge;
      en.yaw = want; // aimed at her, then locked
      const travel = chargeTravel(world, e, want);
      windup = c.windup / pace;
      after = travel / c.speed + c.recovery / pace;
      b.tele = { shape: 'line', ...at, yaw: want, reach: travel + BOSS.bodyRadius, arc: 0, width: c.width };
      en.anim = { clip: ENEMY_CLIPS.hit, startedAt: now, rate: c.clipRate * pace };
      break;
    }
    case 'summon': {
      const c = BOSS.summon;
      windup = c.windup / pace;
      after = c.recovery / pace;
      b.tele = null;
      b.summonReadyAt = now + windup + c.cooldown;
      en.anim = { clip: ENEMY_CLIPS.hit, startedAt: now, rate: c.clipRate * pace };
      break;
    }
  }
  e.windupAt = now;
  e.hitAt = now + windup;
  e.attackYaw = en.yaw;
  e.nextSwingAt = e.hitAt + after;
  world.events.push({ type: 'boss', entity: en.id, what: move });
}

/** The end of a wind-up (World time = e.hitAt): the move lands. */
export function resolveBossSwing(world: World, e: Enemy): void {
  const b = e.boss!;
  const hero = world.hero;
  const en = e.entity;
  e.hitAt = e.windupAt = null;
  const move = b.move;
  const tele = b.tele;
  b.move = null;
  b.tele = null;
  if (!en.alive || !hero.alive || !move) return;
  switch (move) {
    case 'claw':
      if (tele && inBossTelegraph(tele, hero.pos, hero.radius)) dealDamage(world, en.id, hero.id, roll(world, BOSS.claw));
      return;
    case 'stomp':
      world.events.push({ type: 'boss', entity: en.id, what: 'quake' });
      if (tele && inBossTelegraph(tele, hero.pos, hero.radius) && dealDamage(world, en.id, hero.id, roll(world, BOSS.stomp)) > 0)
        pushHero(world, { x: hero.pos.x - tele.x, z: hero.pos.z - tele.z }, BOSS.stomp.knockback);
      return;
    case 'charge':
      if (!tele) return;
      // the strip stays lit while it rushes along it
      b.move = 'charge';
      b.tele = tele;
      b.charge = { from: { x: tele.x, z: tele.z }, dir: facing(tele.yaw), travel: tele.reach - BOSS.bodyRadius, startAt: world.time, hit: false };
      return;
    case 'summon':
      summonBrood(world, e);
      return;
  }
}

/** One tick of the rush: along the strip at BOSS.charge.speed; the hero is hit (once) when the boss's front
 *  passes her inside the strip, and thrown aside. */
function chargeStep(world: World, e: Enemy): void {
  const b = e.boss!;
  const c = b.charge!;
  const en = e.entity;
  const hero = world.hero;
  const s = Math.min(c.travel, (world.time - c.startAt) * BOSS.charge.speed);
  en.pos = world.nav.clampMove(en.pos, { x: c.from.x + c.dir.x * s, z: c.from.z + c.dir.z * s }, e.def.radius);
  if (!c.hit && hero.alive) {
    const dx = hero.pos.x - c.from.x, dz = hero.pos.z - c.from.z;
    const along = dx * c.dir.x + dz * c.dir.z;
    const across = dx * c.dir.z - dz * c.dir.x;
    if (along >= -hero.radius && along <= s + BOSS.bodyRadius + hero.radius && Math.abs(across) <= BOSS.charge.width / 2 + hero.radius) {
      if (dealDamage(world, en.id, hero.id, roll(world, BOSS.charge)) > 0) {
        c.hit = true;
        // out of its way: to the side she stands on (the left when dead centre)
        const side = across >= 0 ? 1 : -1;
        pushHero(world, { x: c.dir.z * side, z: -c.dir.x * side }, BOSS.charge.knockback);
      }
    }
  }
  if (s >= c.travel - 1e-9) cancelBoss(e);
}

/** Calls 2-3 crabs (BOSS.summon) on free ground round its body, never more than maxAlive alive. */
function summonBrood(world: World, e: Enemy): void {
  const b = e.boss!;
  const n = Math.min(BOSS.summon.min + (world.rng() < BOSS.summon.extraChance ? 1 : 0), summonable(world, b));
  const ready = callable(world, b);
  const en = e.entity;
  const crab = ENEMIES.crab;
  const ring = BOSS.bodyRadius + BOSS.summon.spawnGap;
  // beside and behind it first, so they do not appear on top of the hero in front
  const angles = [Math.PI / 2, -Math.PI / 2, (5 * Math.PI) / 6, (-5 * Math.PI) / 6, Math.PI, Math.PI / 4, -Math.PI / 4, 0];
  const placed: Vec2[] = [];
  for (let i = 0; i < n; i++) {
    let p: Vec2 | null = null;
    for (const a of angles) {
      const q = { x: en.pos.x + Math.sin(en.yaw + a) * ring, z: en.pos.z + Math.cos(en.yaw + a) * ring };
      if (!world.nav.canStand(q, crab.radius) || placed.some((o) => dist(o, q) < 2 * crab.bodyRadius + 0.1)) continue;
      if (dist(world.hero.pos, q) < crab.bodyRadius + world.hero.radius) continue;
      p = q;
      break;
    }
    p ??= world.nav.nearestWalkable(en.pos, crab.radius);
    placed.push(p);
    const m = ready[i];
    const me = m.entity;
    me.alive = true;
    me.hp = me.maxHp;
    me.pos = { ...p };
    me.prevPos = { ...p };
    me.yaw = me.prevYaw = yawOf(world.hero.pos.x - p.x, world.hero.pos.z - p.z);
    me.anim = { clip: ENEMY_CLIPS.hit, startedAt: world.time };
    m.lastHp = me.maxHp;
    m.windupAt = m.hitAt = null;
    m.stunUntil = 0;
    m.kb = { x: 0, z: 0 };
    m.path = [];
    m.plannedTo = null;
    m.replanDue = world.time;
    m.nextSwingAt = world.time + BOSS.summon.firstSwingDelay;
    startChase(world, m);
  }
}

/** The hero left the arena (or cannot be reached): full HP, phase 1, brood gone, back to the spawn. */
function leash(world: World, e: Enemy): void {
  const en = e.entity;
  cancelBoss(e);
  e.windupAt = e.hitAt = null;
  const brood = e.boss!.brood;
  e.boss = newBossState();
  e.boss.brood = brood;
  en.hp = en.maxHp;
  e.lastHp = en.maxHp;
  dismissBrood(world, e);
  e.group.aggroed = false;
  e.state = 'return';
  e.path = world.nav.findPath(en.pos, e.home, e.def.radius) ?? [];
  en.anim = { clip: ENEMY_CLIPS.idle, startedAt: world.time };
  world.events.push({ type: 'hint', text: BOSS_HINTS.leash });
  world.events.push({ type: 'boss', entity: en.id, what: 'leash' });
}

/** Walking home after a leash; at home it waits (idle) facing as it spawned. */
function walkHome(world: World, e: Enemy): void {
  const en = e.entity;
  let budget = e.def.speed * BOSS.returnSpeed * TICK;
  let pos = en.pos;
  while (budget > 1e-9) {
    const wp = e.path.length ? e.path[0] : e.home;
    const d = dist(pos, wp);
    if (d <= budget) {
      pos = world.nav.clampMove(pos, wp, e.def.radius);
      budget -= d;
      if (!e.path.length) break;
      e.path.shift();
    } else {
      pos = world.nav.clampMove(pos, { x: pos.x + ((wp.x - pos.x) / d) * budget, z: pos.z + ((wp.z - pos.z) / d) * budget }, e.def.radius);
      budget = 0;
    }
  }
  const mx = pos.x - en.pos.x, mz = pos.z - en.pos.z;
  if (Math.hypot(mx, mz) > 1e-6) en.yaw = turnTowards(en.yaw, yawOf(mx, mz), BOSS.turnRate * 2 * TICK);
  en.pos = pos;
  if (dist(pos, e.home) <= 0.05) {
    en.pos = { ...e.home };
    e.state = 'idle';
    e.path = [];
    e.nextSwingAt = 0;
  }
}

/** One tick of the boss (World.step, after the hero's hits). */
export function bossAct(world: World, e: Enemy): void {
  const b = e.boss!;
  const en = e.entity;
  const hero = world.hero;
  const now = world.time;
  if (e.state === 'idle' && Math.abs(wrapPi(e.homeYaw - en.yaw)) > 1e-3) en.yaw = turnTowards(en.yaw, e.homeYaw, BOSS.turnRate * TICK);
  if (e.state === 'return') return walkHome(world, e);
  if (e.state !== 'chase' && e.state !== 'attack') return;
  if (dist(hero.pos, e.home) > BOSS.leashRadius) {
    b.outsideSince ??= now;
    if (now - b.outsideSince >= BOSS.leashGrace - TIME_EPS) return leash(world, e);
  } else b.outsideSince = null;
  if (b.phase === 1 && en.hp <= en.maxHp * BOSS.phase2At) {
    b.phase = 2;
    b.summonReadyAt = now;
    world.events.push({ type: 'hint', text: BOSS_HINTS.phase2 });
    world.events.push({ type: 'boss', entity: en.id, what: 'phase2' });
  }
  if (b.charge) return chargeStep(world, e);
  if (e.hitAt !== null) return; // a wind-up: it stands, committed
  const d = distance(en, hero);
  const want = yawOf(hero.pos.x - en.pos.x, hero.pos.z - en.pos.z);
  const off = Math.abs(wrapPi(want - en.yaw));
  if (now >= e.nextSwingAt - TIME_EPS) {
    const move = pickMove(world, e, d, off, want);
    if (move) return startMove(world, e, move, want);
  }
  const speed = b.phase === 2 ? BOSS.phase2Speed : 1;
  if (d > BOSS.claw.range - 0.2) {
    if (e.state !== 'chase') {
      startChase(world, e);
      e.path = [];
      e.plannedTo = null;
      e.replanDue = now;
      b.closest = Infinity;
    }
    chaseStep(world, e, d, speed);
    // no way closer (rock, a passage too narrow): face her where it stands (a charge or claw may still reach),
    // and in the end give up. Closer means 0.3 m closer than its best; she moving 2 m away starts a new count.
    const nd = distance(en, hero);
    if (nd < b.closest - 0.3 || nd > b.closest + 2) {
      b.closest = nd;
      b.closestAt = now;
    } else if (now - b.closestAt >= BOSS.unreachable - TIME_EPS) {
      return leash(world, e);
    } else if (now - b.closestAt >= BOSS.stuckTurn - TIME_EPS) {
      en.yaw = turnTowards(en.yaw, want, BOSS.turnRate * speed * TICK);
    }
  } else {
    e.state = 'attack';
    en.yaw = turnTowards(en.yaw, want, BOSS.turnRate * speed * TICK);
  }
}
