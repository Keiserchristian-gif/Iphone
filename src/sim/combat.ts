import { ABILITIES, BASIC, HERO } from '../data/demonHunter';
import { yawOf } from './angles';
import { interruptEnemy, knockEnemy, stunEnemy } from './enemyAi';
import { newHeroResources } from './fury';
import type { Vec2 } from './navGrid';
import { autoAim, enemiesNear, inArc, isLiveEnemy } from './targeting';
import { TICK, type AbilityId, type Entity, type EntityId, type HeroState, type HitKind, type PendingHit, type Projectile } from './types';
import type { World } from './world';

/** Slack for comparisons against sim times accumulated from TICK steps (s). */
export const TIME_EPS = 1e-6;

const ABILITY_IDS = Object.keys(ABILITIES) as AbilityId[];

export function newHeroState(): HeroState {
  return {
    cooldowns: Object.fromEntries(ABILITY_IDS.map((id) => [id, 0])) as Record<AbilityId, number>,
    potions: ABILITIES.potion.charges,
    nextSwingAt: 0,
    lastSwingAt: -Infinity,
    combo: 0,
    invulnUntil: 0,
    dashUntil: 0,
    dashFrom: { x: 0, z: 0 },
    dashDir: { x: 0, z: 1 },
    dashStartedAt: 0,
    dashHit: [],
    whirlUntil: 0,
    whirlStartedAt: 0,
    whirlHits: 0,
    castUntil: 0,
    demonUntil: 0,
    auraAt: 0,
    nextCrit: false,
    buffered: null,
    bufferedUntil: 0,
    lastCombatAt: -Infinity,
    regenPool: 0,
    push: { x: 0, z: 0 },
    ...newHeroResources(),
  };
}

const before = (world: World, t: number) => world.time < t - TIME_EPS;
export const isDashing = (world: World) => before(world, world.heroState.dashUntil);
/** The dash moves the hero on every tick up to and including its last (dashUntil itself). */
export const dashMoving = (world: World) => world.heroState.dashUntil > 0 && world.time <= world.heroState.dashUntil + TIME_EPS;
export const isWhirling = (world: World) => before(world, world.heroState.whirlUntil);
export const isCasting = (world: World) => before(world, world.heroState.castUntil);
export const inDemonForm = (world: World) => before(world, world.heroState.demonUntil);
/** Dämonengestalt's power spike as factors (1 outside the form): reach of Glevenhieb and Klingenwirbel, run
 *  speed, and the time between two swings. */
export const demonArea = (world: World) => (inDemonForm(world) ? 1 + ABILITIES.demon.areaBonus : 1);
export const demonSpeed = (world: World) => (inDemonForm(world) ? 1 + ABILITIES.demon.speedBonus : 1);
export const demonCadence = (world: World) => (inDemonForm(world) ? ABILITIES.demon.cadenceFactor : 1);

/**
 * The one damage path. Hits on the hero are ignored while she is invulnerable (dash, leap, respawn, the
 * 0.35 s after a hit), reduced by Dämonenhaut and start a new 0.35 s of invulnerability. The amount is
 * rounded to an integer. Emits `damage` (and `death` when lethal); a kill by the hero heals her
 * (Seelenernte). Returns the damage dealt (0 when the target is missing, dead or invulnerable).
 */
export function dealDamage(world: World, sourceId: EntityId, targetId: EntityId, base: number, kind: HitKind = 'enemy', crit = false): number {
  const t = world.entities.get(targetId);
  if (!t || !t.alive) return 0;
  const hero = world.hero;
  const hs = world.heroState;
  let amount = base;
  if (t === hero) {
    if (before(world, hs.invulnUntil)) return 0;
    amount *= HERO.damageTaken;
    hs.invulnUntil = world.time + HERO.hurtInvuln;
    hs.lastCombatAt = world.time;
  }
  if (sourceId === hero.id) hs.lastCombatAt = world.time;
  amount = Math.max(0, Math.round(amount));
  t.hp = Math.max(0, t.hp - amount);
  world.events.push({ type: 'damage', source: sourceId, target: targetId, amount, crit, kind });
  if (t.hp <= 0) {
    t.alive = false;
    world.events.push({ type: 'death', entity: t.id });
    if (sourceId === hero.id && t !== hero && hero.alive) heal(world, hero, hero.maxHp * HERO.soulHarvest);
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

/** A rolled basic hit (integer in [minDamage, maxDamage]). */
export function rollBasic(world: World): number {
  return BASIC.minDamage + Math.floor(world.rng() * (BASIC.maxDamage - BASIC.minDamage + 1));
}

export interface HeroHit {
  kind: HitKind;
  /** Push away from `from` (m). */
  knockback?: number;
  from?: Vec2;
  /** Stun (s). */
  stun?: number;
}

/**
 * A hero hit on an enemy: Dämonengestalt's bonus, a crit roll (or the crit Ausgewichen granted), damage,
 * then for a living enemy the knockback, stun and the chance to interrupt its wind-up.
 */
export function hitEnemy(world: World, target: Entity, base: number, o: HeroHit): number {
  if (!isLiveEnemy(target)) return 0;
  const hs = world.heroState;
  let amount = base * (inDemonForm(world) ? 1 + ABILITIES.demon.damageBonus : 1);
  const crit = hs.nextCrit || world.rng() < HERO.critChance;
  hs.nextCrit = false;
  if (crit) amount *= HERO.critFactor;
  const dealt = dealDamage(world, world.hero.id, target.id, amount, o.kind, crit);
  const enemy = world.enemyOf(target.id);
  if (enemy && target.alive) {
    if (o.knockback) knockEnemy(world, enemy, o.from ?? world.hero.pos, o.knockback * (crit ? 1.5 : 1));
    if (o.stun) stunEnemy(world, enemy, o.stun);
    else interruptEnemy(world, enemy);
  }
  return dealt;
}

/** Facing (unit vector) of a yaw. */
export const facing = (yaw: number): Vec2 => ({ x: Math.sin(yaw), z: Math.cos(yaw) });

/**
 * The held basic attack: when attack is held, no other action runs and the swing timer is ready, a swing
 * starts. It auto-aims the nearest enemy within ±60° of the stick (or of the facing, then any nearest);
 * without one it swings along the stick / facing. The hero snaps to the swing at once, the combo step
 * advances when the last swing was recent, and the hit lands at `impact` on every enemy in the arc.
 */
export function updateBasicAttack(world: World, attack: boolean, stickDir: Vec2 | null): void {
  const h = world.hero;
  const hs = world.heroState;
  const now = world.time;
  if (!attack || !h.alive || isDashing(world) || isWhirling(world) || isCasting(world) || before(world, hs.nextSwingAt)) return;
  const dir = stickDir ?? facing(h.yaw);
  const t = autoAim(world, h.pos, dir, BASIC.aimRange, BASIC.aimHalfAngle, stickDir === null);
  const yaw = t ? yawOf(t.pos.x - h.pos.x, t.pos.z - h.pos.z) : yawOf(dir.x, dir.z);
  h.yaw = yaw;
  const combo = now - hs.lastSwingAt <= BASIC.cadence + BASIC.comboWindow + TIME_EPS ? (hs.combo + 1) % BASIC.clips.length : 0;
  hs.combo = combo;
  hs.lastSwingAt = now;
  // held through: swings keep the exact cadence on average (0.27 s falls between 30 Hz ticks)
  const onTime = hs.nextSwingAt > 0 && now - hs.nextSwingAt < TICK - TIME_EPS;
  hs.nextSwingAt = (onTime ? hs.nextSwingAt : now) + BASIC.cadence * demonCadence(world);
  world.pendingHits.push({ at: now + BASIC.impact, kind: 'basic', yaw, dir: facing(yaw), target: t?.id ?? null });
  h.anim = { clip: BASIC.clips[combo], startedAt: now };
  world.events.push({ type: 'swing', combo, yaw, target: t?.id ?? null });
}

function resolveHit(world: World, p: PendingHit): void {
  const h = world.hero;
  if (!h.alive) return;
  switch (p.kind) {
    case 'basic': {
      const base = rollBasic(world);
      let count = 0;
      const reach = BASIC.reach * demonArea(world);
      for (const e of enemiesNear(world, h.pos, reach)) {
        if (!inArc(h.pos, p.yaw, e, reach, BASIC.arc)) continue;
        hitEnemy(world, e, base, { kind: 'basic', knockback: BASIC.knockback });
        count++;
      }
      world.events.push({ type: 'swingHit', count });
      return;
    }
    case 'slam': {
      const d = ABILITIES.demon;
      for (const e of enemiesNear(world, h.pos, d.slamRadius))
        hitEnemy(world, e, rollBasic(world) * d.slamFactor, { kind: 'slam', knockback: d.slamKnockback, stun: d.slamStun });
      return;
    }
    case 'glaive': {
      const g = ABILITIES.glaive;
      const target = p.target === null ? undefined : world.entities.get(p.target);
      const first = isLiveEnemy(target) ? target : autoAim(world, h.pos, p.dir, g.range, BASIC.aimHalfAngle, true);
      const id = world.newProjectileId();
      const from = { x: h.pos.x, z: h.pos.z };
      const dest = first ? { x: first.pos.x, z: first.pos.z } : { x: from.x + p.dir.x * g.range, z: from.z + p.dir.z * g.range };
      world.projectiles.push({ id, source: h.id, pos: from, target: first?.id ?? null, dest, speed: g.speed, damage: rollBasic(world) * g.damageFactor, hit: [] });
      world.events.push({ type: 'projectile', id, from: { x: from.x, z: from.z } });
      return;
    }
  }
}

/** Applies every pending hero hit whose impact time has come. */
export function resolvePendingHits(world: World): void {
  if (!world.pendingHits.some((p) => !before(world, p.at))) return;
  const due = world.pendingHits.filter((p) => !before(world, p.at));
  world.pendingHits = world.pendingHits.filter((p) => before(world, p.at));
  for (const p of due) resolveHit(world, p);
}

/** The next glaive target after `from`: the nearest live enemy not hit yet within the bounce range. */
function nextBounce(world: World, p: Projectile, from: Vec2): Entity | null {
  let best: Entity | null = null, bestD = Infinity;
  for (const e of enemiesNear(world, from, ABILITIES.glaive.bounceRange)) {
    if (p.hit.includes(e.id)) continue;
    const d = Math.hypot(e.pos.x - from.x, e.pos.z - from.z);
    if (d < bestD) { bestD = d; best = e; }
  }
  return best;
}

/** Moves thrown glaives: each flies at its target (tracking it); on arrival it hits, stuns and bounces to the
 *  next enemy within reach until it has hit `maxHits`. A glaive whose target died picks the next one from
 *  where it is; one without a target flies to `dest` and ends. */
export function updateProjectiles(world: World): void {
  if (!world.projectiles.length) return;
  const g = ABILITIES.glaive;
  const keep: Projectile[] = [];
  for (const p of world.projectiles) {
    let budget = p.speed * TICK;
    let alive = true;
    while (budget > 1e-9) {
      let t = p.target === null ? undefined : world.entities.get(p.target);
      if (p.target !== null && !isLiveEnemy(t)) {
        const next = p.hit.length ? nextBounce(world, p, p.pos) : null;
        if (!next) { alive = false; break; }
        p.target = next.id;
        t = next;
      }
      const goal = t ? t.pos : p.dest;
      const dx = goal.x - p.pos.x, dz = goal.z - p.pos.z;
      const d = Math.hypot(dx, dz);
      const arrive = t ? Math.max(0, d - t.body * 0.5) : d;
      if (arrive > budget) {
        p.pos = { x: p.pos.x + (dx / d) * budget, z: p.pos.z + (dz / d) * budget };
        break;
      }
      budget -= arrive;
      if (d > 1e-9) p.pos = { x: p.pos.x + (dx / d) * arrive, z: p.pos.z + (dz / d) * arrive };
      if (!t) { alive = false; break; }
      p.hit.push(t.id);
      hitEnemy(world, t, p.damage, { kind: 'glaive', knockback: g.knockback, from: p.pos, stun: g.stun });
      p.damage *= g.decay;
      const next = p.hit.length < g.maxHits ? nextBounce(world, p, t.pos) : null;
      if (!next) { alive = false; break; }
      p.target = next.id;
    }
    if (alive) keep.push(p);
    else world.events.push({ type: 'projectileEnd', id: p.id });
  }
  world.projectiles = keep;
}

/** Klingenwirbel's hits as their times come, and Dämonengestalt's burning aura. */
export function updateHeroEffects(world: World): void {
  const h = world.hero;
  const hs = world.heroState;
  if (!h.alive) return;
  const w = ABILITIES.whirl;
  while (isWhirling(world) && hs.whirlHits < w.hits.length && !before(world, hs.whirlStartedAt + w.hits[hs.whirlHits])) {
    hs.whirlHits++;
    for (const e of enemiesNear(world, h.pos, w.radius * demonArea(world))) hitEnemy(world, e, rollBasic(world) * w.damageFactor, { kind: 'whirl', knockback: w.knockback });
  }
  const d = ABILITIES.demon;
  if (inDemonForm(world) && !before(world, hs.auraAt)) {
    hs.auraAt += d.auraInterval;
    for (const e of enemiesNear(world, h.pos, d.auraRadius)) hitEnemy(world, e, rollBasic(world) * d.auraFactor, { kind: 'aura' });
  }
}

/** Rate (1/s) at which the hero's knockback slide decays: a push of d m starts at d * rate m/s. */
export const HERO_PUSH_DECAY = 10;

/** Pushes the hero `distance` m along `dir` (any length; zero: away from nothing, no push). */
export function pushHero(world: World, dir: Vec2, distance: number): void {
  const l = Math.hypot(dir.x, dir.z);
  if (l < 1e-9) return;
  const hs = world.heroState;
  const v = distance * HERO_PUSH_DECAY;
  hs.push = { x: hs.push.x + (dir.x / l) * v, z: hs.push.z + (dir.z / l) * v };
}

/** The hero's knockback slide for one tick (clamped by the nav grid). */
export function slideHero(world: World): void {
  const hs = world.heroState;
  const v = hs.push;
  if (v.x === 0 && v.z === 0) return;
  const h = world.hero;
  if (!h.alive || Math.hypot(v.x, v.z) < 0.05) {
    hs.push = { x: 0, z: 0 };
    return;
  }
  const k = Math.exp(-HERO_PUSH_DECAY * TICK);
  const f = (1 - k) / HERO_PUSH_DECAY;
  h.pos = world.nav.clampMove(h.pos, { x: h.pos.x + v.x * f, z: h.pos.z + v.z * f }, h.radius);
  hs.push = { x: v.x * k, z: v.z * k };
}

/** Out of combat for HERO.regenAfter s, the hero regains HERO.regenPerSec of her max HP per second
 *  (whole points, no events). */
export function regenerate(world: World): void {
  const h = world.hero;
  const hs = world.heroState;
  if (!h.alive || h.hp >= h.maxHp || world.time - hs.lastCombatAt < HERO.regenAfter - TIME_EPS) {
    hs.regenPool = 0;
    return;
  }
  hs.regenPool += h.maxHp * HERO.regenPerSec * TICK;
  const whole = Math.floor(hs.regenPool);
  if (whole > 0) {
    hs.regenPool -= whole;
    h.hp = Math.min(h.maxHp, h.hp + whole);
  }
}
