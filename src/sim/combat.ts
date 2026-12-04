import { ABILITIES, AUTO_ATTACK, GUARDIAN, HERO_CLIP_LENGTH } from '../data/guardian';
import { TICK, type AbilityId, type Entity, type EntityId, type HeroState, type PendingHit, type Projectile } from './types';
import { enemiesInRange, inRange } from './targeting';
import type { World } from './world';

/** Slack for comparisons against sim times accumulated from TICK steps (s). */
export const TIME_EPS = 1e-6;

const ABILITY_IDS = Object.keys(ABILITIES) as AbilityId[];

export function newHeroState(): HeroState {
  return {
    rage: 0,
    gcdUntil: 0,
    cooldowns: Object.fromEntries(ABILITY_IDS.map((id) => [id, 0])) as Record<AbilityId, number>,
    potions: ABILITIES.potion.charges,
    target: null,
    shieldWallUntil: 0,
    rollUntil: 0,
    lastCombatAt: 0,
  };
}

export function gainRage(world: World, amount: number): void {
  const hs = world.heroState;
  hs.rage = Math.min(GUARDIAN.rageMax, Math.max(0, hs.rage + amount));
}

/**
 * The one damage path (hero abilities, auto-attack, projectiles, and enemies from Task 6).
 * Hits on the hero roll block (world rng; halves) and are reduced by an active shield wall; the
 * result is rounded to an integer. Emits `damage` (and `death` when lethal), gives the hero Wut for
 * damage taken and marks the hero in combat when it deals or takes damage. Returns the damage dealt
 * (0 when the target is missing or already dead).
 */
export function dealDamage(world: World, sourceId: EntityId, targetId: EntityId, base: number): number {
  const t = world.entities.get(targetId);
  if (!t || !t.alive) return 0;
  const hero = world.hero;
  const hs = world.heroState;
  let amount = base;
  let blocked = false;
  if (t === hero) {
    if (world.rng() < GUARDIAN.blockChance) {
      blocked = true;
      amount *= GUARDIAN.blockFactor;
    }
    if (world.time < hs.shieldWallUntil - TIME_EPS) amount *= ABILITIES.shield_wall.damageTakenFactor;
  }
  amount = Math.max(0, Math.round(amount));
  t.hp = Math.max(0, t.hp - amount);
  world.events.push({ type: 'damage', source: sourceId, target: targetId, amount, blocked, crit: false });
  if (t === hero) {
    gainRage(world, amount * GUARDIAN.ragePerDamageTaken);
    hs.lastCombatAt = world.time;
  }
  if (sourceId === hero.id) hs.lastCombatAt = world.time;
  if (t.hp <= 0) {
    t.alive = false;
    world.events.push({ type: 'death', entity: t.id });
    if (hs.target === t.id) hs.target = null;
  }
  return amount;
}

/** Heals up to max HP; emits `heal` with the amount actually restored. */
export function heal(world: World, target: Entity, amount: number): number {
  const done = Math.max(0, Math.min(Math.round(amount), target.maxHp - target.hp));
  target.hp += done;
  world.events.push({ type: 'heal', target: target.id, amount: done });
  return done;
}

/** Live hero target, or null (a dead or removed target is cleared). */
function liveTarget(world: World): Entity | null {
  const hs = world.heroState;
  if (hs.target === null) return null;
  const t = world.entities.get(hs.target);
  if (!t || !t.alive) { hs.target = null; return null; }
  return t;
}

function liveEntity(world: World, id: EntityId | null): Entity | null {
  if (id === null) return null;
  const e = world.entities.get(id);
  return e && e.alive ? e : null;
}

/** Clears a dead target and starts an auto-attack swing when the target is in range and the swing
 *  timer is ready. Damage lands at swing start + impact (see resolvePendingHits). */
export function updateAutoAttack(world: World): void {
  const h = world.hero;
  const t = liveTarget(world);
  if (!h.alive || !t) return;
  if (world.time < world.nextSwingAt - TIME_EPS || !inRange(h, t, AUTO_ATTACK.range)) return;
  world.nextSwingAt = world.time + AUTO_ATTACK.swing;
  world.faceTarget = t.id;
  world.pendingHits.push({ at: world.time + AUTO_ATTACK.impact, kind: 'attack', target: t.id });
  // Do not cut another one-shot (ability, roll, drink) short; the swing's damage still lands.
  const a = h.anim;
  const len = HERO_CLIP_LENGTH[a.clip];
  const busy = a.clip !== AUTO_ATTACK.clip && len !== undefined && world.time - a.startedAt < len - TIME_EPS;
  if (!busy) h.anim = { clip: AUTO_ATTACK.clip, startedAt: world.time };
}

function resolveHit(world: World, p: PendingHit): void {
  const h = world.hero;
  if (!h.alive) return;
  switch (p.kind) {
    case 'attack': {
      const t = liveEntity(world, p.target);
      if (!t) return;
      const { minDamage: lo, maxDamage: hi } = AUTO_ATTACK;
      const dmg = lo + Math.floor(world.rng() * (hi - lo + 1));
      if (dealDamage(world, h.id, t.id, dmg) > 0) gainRage(world, AUTO_ATTACK.rageOnHit);
      return;
    }
    case 'shield_bash': {
      const t = liveEntity(world, p.target);
      if (t) dealDamage(world, h.id, t.id, ABILITIES.shield_bash.damage);
      return;
    }
    case 'thunder_clap':
      for (const e of enemiesInRange(world, ABILITIES.thunder_clap.range)) dealDamage(world, h.id, e.id, ABILITIES.thunder_clap.damage);
      return;
    case 'shield_throw': {
      const t = liveEntity(world, p.target);
      if (!t) return;
      const id = world.newProjectileId();
      const speed = ABILITIES.shield_throw.projectileSpeed;
      world.projectiles.push({ id, source: h.id, target: t.id, pos: { x: h.pos.x, z: h.pos.z }, speed, damage: ABILITIES.shield_throw.damage });
      world.events.push({ type: 'projectile', id, from: { x: h.pos.x, z: h.pos.z }, to: t.id, speed });
      return;
    }
  }
}

/** Applies every pending hero hit whose impact time has come. */
export function resolvePendingHits(world: World): void {
  const due = world.pendingHits.filter((p) => world.time >= p.at - TIME_EPS);
  if (!due.length) return;
  world.pendingHits = world.pendingHits.filter((p) => world.time < p.at - TIME_EPS);
  for (const p of due) resolveHit(world, p);
}

/** Moves projectiles towards their (moving) target; on arrival (within the target's radius) they deal
 *  their damage. A projectile whose target died or no longer exists ends without damage. */
export function updateProjectiles(world: World): void {
  if (!world.projectiles.length) return;
  const keep: Projectile[] = [];
  for (const p of world.projectiles) {
    const t = world.entities.get(p.target);
    if (!t || !t.alive) {
      world.events.push({ type: 'projectileEnd', id: p.id });
      continue;
    }
    const dx = t.pos.x - p.pos.x, dz = t.pos.z - p.pos.z;
    const d = Math.hypot(dx, dz);
    const step = p.speed * TICK;
    if (d - step <= t.radius) {
      p.pos = { x: t.pos.x, z: t.pos.z };
      dealDamage(world, p.source, t.id, p.damage);
      world.events.push({ type: 'projectileEnd', id: p.id });
      continue;
    }
    p.pos = { x: p.pos.x + (dx / d) * step, z: p.pos.z + (dz / d) * step };
    keep.push(p);
  }
  world.projectiles = keep;
}

/** Wut decays once the hero has neither dealt nor taken damage for a while. */
export function decayRage(world: World): void {
  const hs = world.heroState;
  if (hs.rage > 0 && world.time - hs.lastCombatAt > GUARDIAN.outOfCombatAfter + TIME_EPS) {
    hs.rage = Math.max(0, hs.rage - GUARDIAN.rageDecayPerSec * TICK);
  }
}
