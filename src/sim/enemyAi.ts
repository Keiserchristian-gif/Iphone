/**
 * Enemy groups and AI: idle -> chase (NavGrid paths) -> attack (turn to the hero, a telegraphed wind-up with
 * the facing locked, the hit through the shared damage path at its end, a strike and a rest) -> dead. Hero
 * hits push enemies back (knockback slides, clamped by the nav grid), may interrupt a wind-up and some stun.
 * A group pulls as a whole when the hero comes within its aggro radius of any live member or damages any
 * member. All numbers come from src/data/enemies.ts.
 */
import { ENEMIES, ENEMY_AI, ENEMY_ATTACK_CLIP_IMPACT, ENEMY_CLIPS, ENEMY_CLIP_LENGTH, type EncounterGroup, type EnemyDef } from '../data/enemies';
import { turnTowards, wrapPi, yawOf } from './angles';
import { TIME_EPS, dealDamage } from './combat';
import { bossAct, cancelBoss, createBoss, onBossDeath, onBossPull, resetBoss, resolveBossSwing, type BossState } from './bossAi';
import type { Vec2 } from './navGrid';
import { distance } from './targeting';
import { TICK, type Entity } from './types';
import type { World } from './world';

/** `dormant`: a boss's brood crab not called yet (hidden, not alive); `return`: a boss walking home after a leash. */
export type EnemyAiState = 'idle' | 'chase' | 'attack' | 'dead' | 'dormant' | 'return';

export interface EnemyGroup {
  id: string;
  def: EncounterGroup;
  aggroed: boolean;
  /** World.pullGroup between steps: pulled at the next update (so its `aggro` event is not lost). */
  pullRequested: boolean;
  members: Enemy[];
}

export interface Enemy {
  entity: Entity;
  def: EnemyDef;
  group: EnemyGroup;
  /** Position in World.enemies (stable; tie-break for replans and separation). */
  index: number;
  home: Vec2;
  homeYaw: number;
  state: EnemyAiState;
  /** Remaining waypoints of the current path (empty: walk straight at the hero). */
  path: Vec2[];
  /** When the path is due for a replan (s). */
  replanDue: number;
  /** Time of the last path plan (s). */
  lastPlanAt: number;
  /** Chase progress tracking: where the enemy was at `progressSince`. */
  progressFrom: Vec2;
  progressSince: number;
  /** Attacking from beyond its range because it got stuck (leaves at range + stuckRangeSlack). */
  stuckAttack: boolean;
  /** Hero position the current path was planned to; null before the first plan. */
  plannedTo: Vec2 | null;
  /** Earliest start of the next wind-up (s). */
  nextSwingAt: number;
  /** Start of the wind-up in progress (s), or null. */
  windupAt: number | null;
  /** Impact time of the wind-up in progress (its end), or null. */
  hitAt: number | null;
  /** Facing locked for the wind-up in progress: the telegraph cone's direction. */
  attackYaw: number;
  /** Stunned (no moving, no attacking) until this time (s). */
  stunUntil: number;
  /** Knockback slide velocity (m/s), decaying. */
  kb: Vec2;
  /** HP seen at the end of the previous update (damage detection). */
  lastHp: number;
  /** The boss's own state (kind 'boss'). */
  boss?: BossState;
  /** For a brood crab: the boss that calls it. */
  broodOf?: Enemy;
}

/** Lengths below this count as zero (m). */
const LEN_EPS = 1e-9;
/** Spreads directions picked from small integers evenly around the circle. */
const GOLDEN_ANGLE = Math.PI * (3 - Math.sqrt(5));

const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.z - b.z);

/** A member to place: its nav radius (standing, walking to the spawn) and the room its drawn body needs
 *  (`spawnSpace`) to keep clear of every other member. */
interface Footprint {
  nav: number;
  space: number;
}

/** Positions for the members sharing spawn `s`. A point fits when the member's nav disc can stand there and
 *  walk straight to the formation's centre (itself reached straight from the spawn), and its body keeps clear
 *  of every member placed so far (`placed` included). The centre is the spawn or, when that does not work
 *  (a spawn near a wall), the nearest point on rings of ENEMY_AI.spawnCentreStep around it, up to
 *  ENEMY_AI.spawnCentreShift. Several members stand on a ring around the centre, evenly spread and rotated
 *  until all fit; the ring is ENEMY_AI.sharedSpawnOffset, or wider when the bodies need it. One member
 *  stands on the centre. Last resort, member by member: the nearest standable point that keeps clear of
 *  everyone placed, searched outwards from the spawn. */
function placeAround(world: World, s: Vec2, members: Footprint[], placed: Array<{ p: Vec2; r: number }>): Vec2[] {
  const nav = world.nav;
  const n = members.length;
  const step = ENEMY_AI.sharedSpawnAngleStep;
  const steps = Math.round((2 * Math.PI) / step);
  const widest = Math.max(...members.map((m) => m.space));
  const widestNav = Math.max(...members.map((m) => m.nav));
  // n bodies on a ring of radius `off` are 2 off sin(pi / n) apart: wide enough for the widest two
  const off = n > 1 ? Math.max(ENEMY_AI.sharedSpawnOffset, (widest / Math.sin(Math.PI / n)) * 1.05) : 0;
  const around = (c: Vec2, a: number, r: number): Vec2 => ({ x: c.x + r * Math.sin(a), z: c.z + r * Math.cos(a) });
  const straight = (from: Vec2, to: Vec2, r: number) => dist(nav.clampMove(from, to, r), to) <= LEN_EPS;
  const fits = (c: Vec2, p: Vec2, m: Footprint, others: Array<{ p: Vec2; r: number }>) =>
    nav.canStand(p, m.nav) && straight(c, p, m.nav) && others.every((o) => dist(p, o.p) >= o.r + m.space);

  const centres: Vec2[] = [{ x: s.x, z: s.z }];
  for (let r = ENEMY_AI.spawnCentreStep; r <= ENEMY_AI.spawnCentreShift + 1e-9; r += ENEMY_AI.spawnCentreStep)
    for (let i = 0; i < steps; i++) centres.push(around(s, i * step, r));
  for (const c of centres) {
    if (!nav.canStand(c, widestNav) || !straight(s, c, widestNav)) continue;
    for (let i = 0; i < (n > 1 ? steps : 1); i++) {
      const taken = [...placed];
      const ps: Vec2[] = [];
      for (let k = 0; k < n; k++) {
        const p = n > 1 ? around(c, i * step + (k * 2 * Math.PI) / n, off) : { x: c.x, z: c.z };
        if (!fits(c, p, members[k], taken)) break;
        ps.push(p);
        taken.push({ p, r: members[k].space });
      }
      if (ps.length === n) return ps;
    }
  }

  const taken = [...placed];
  return members.map((m) => {
    const p = outward(world, s, m, taken);
    taken.push({ p, r: m.space });
    return p;
  });
}

/** Last resort of `placeAround`: the standable point nearest to `s` (rings of 0.25 m, up to
 *  ENEMY_AI.spawnSearchRadius) whose body keeps clear of everyone in `taken`; failing that, nearestWalkable. */
function outward(world: World, s: Vec2, m: Footprint, taken: Array<{ p: Vec2; r: number }>): Vec2 {
  const nav = world.nav;
  const dr = 0.25;
  for (let r = 0; r <= ENEMY_AI.spawnSearchRadius + 1e-9; r += dr) {
    const n = r === 0 ? 1 : Math.max(8, Math.ceil((2 * Math.PI * r) / dr));
    for (let i = 0; i < n; i++) {
      const a = (i / n) * 2 * Math.PI;
      const p = { x: s.x + r * Math.sin(a), z: s.z + r * Math.cos(a) };
      if (nav.canStand(p, m.nav) && taken.every((o) => dist(p, o.p) >= o.r + m.space)) return p;
    }
  }
  return nav.nearestWalkable(s, m.nav);
}

/** Room a member's body needs at spawn (m): two members stand their bodies plus spawnClearance apart. */
const spawnSpace = (def: EnemyDef): number => def.bodyRadius + ENEMY_AI.spawnClearance / 2;

/** Creates the groups' enemies at their spawns, idle, facing HeroSpawn. Appends to World.enemies/groups. */
export function spawnGroups(world: World, groups: EncounterGroup[], spawns: Vec2[]): void {
  const placed: Array<{ p: Vec2; r: number }> = world.enemies
    .filter((e) => e.entity.alive)
    .map((e) => ({ p: e.home, r: spawnSpace(e.def) }));
  for (const gd of groups) {
    const group: EnemyGroup = { id: gd.id, def: gd, aggroed: false, pullRequested: false, members: [] };
    const bySpawn = new Map<number, number[]>(); // spawn index -> member indices
    gd.members.forEach((m, i) => {
      if (!spawns[m.spawn]) throw new Error(`spawnEncounter: ${gd.id} uses missing spawn ${m.spawn}`);
      const list = bySpawn.get(m.spawn) ?? [];
      list.push(i);
      bySpawn.set(m.spawn, list);
    });
    const pos: Vec2[] = new Array(gd.members.length);
    for (const [s, idx] of bySpawn) {
      const members = idx.map((i): Footprint => {
        const def = ENEMIES[gd.members[i].kind];
        return { nav: def.radius, space: spawnSpace(def) };
      });
      const ps = placeAround(world, spawns[s], members, placed);
      idx.forEach((i, k) => {
        pos[i] = ps[k];
        placed.push({ p: ps[k], r: members[k].space });
      });
    }
    const look = world.heroSpawn.pos;
    gd.members.forEach((m, i) => {
      const p = pos[i];
      const e = addEnemy(world, ENEMIES[m.kind], group, p, yawOf(look.x - p.x, look.z - p.z));
      if (m.kind === 'boss') createBoss(world, e);
    });
    world.groups.push(group);
  }
}

/** A new idle, full-HP enemy of `def` at `p` facing `yaw`, appended to World.enemies and the group. */
export function addEnemy(world: World, def: EnemyDef, group: EnemyGroup, p: Vec2, yaw: number): Enemy {
  const entity = world.addEntity(def.kind, p, { maxHp: def.maxHp, radius: def.radius, body: def.bodyRadius, yaw });
  const e: Enemy = {
    entity, def, group, index: world.enemies.length,
    home: { x: p.x, z: p.z }, homeYaw: yaw,
    state: 'idle', path: [], replanDue: 0, lastPlanAt: -Infinity, plannedTo: null, nextSwingAt: 0, lastHp: def.maxHp,
    windupAt: null, hitAt: null, attackYaw: yaw, stunUntil: 0, kb: { x: 0, z: 0 },
    progressFrom: { x: p.x, z: p.z }, progressSince: 0, stuckAttack: false,
  };
  world.enemies.push(e);
  group.members.push(e);
  return e;
}

/** Pulls a group (all live members chase); emits `aggro` once. No-op while the hero is dead and while its
 *  boss walks home from a leash. */
export function pullGroup(world: World, group: EnemyGroup): void {
  if (group.aggroed || !world.hero.alive) return;
  if (group.members.some((m) => m.boss && m.state === 'return')) return;
  const live = group.members.filter((m) => m.entity.alive);
  if (!live.length) return;
  group.aggroed = true;
  world.events.push({ type: 'aggro', group: group.id });
  for (const m of live) {
    startChase(world, m);
    m.path = [];
    m.plannedTo = null;
    m.replanDue = world.time;
    if (m.boss) onBossPull(world, m);
  }
}

export function startChase(world: World, e: Enemy): void {
  e.state = 'chase';
  e.stuckAttack = false;
  e.progressFrom = { x: e.entity.pos.x, z: e.entity.pos.z };
  e.progressSince = world.time;
}

/** Every enemy back to its spawn: full HP, alive, idle, timers cleared; groups not aggroed. Brood crabs go
 *  dormant again. With `keepDefeatedBosses` (a respawn) a boss that was killed stays dead. */
export function resetEnemies(world: World, keepDefeatedBosses = false): void {
  for (const e of world.enemies) {
    const en = e.entity;
    if (e.broodOf) {
      makeDormant(world, e);
      continue;
    }
    if (e.boss?.defeated && keepDefeatedBosses) continue;
    en.pos = { ...e.home };
    en.prevPos = { ...e.home };
    en.yaw = en.prevYaw = e.homeYaw;
    en.hp = en.maxHp;
    en.alive = true;
    en.anim = { clip: ENEMY_CLIPS.idle, startedAt: world.time };
    e.state = 'idle';
    e.path = [];
    e.plannedTo = null;
    e.replanDue = 0;
    e.lastPlanAt = -Infinity;
    e.progressFrom = { ...e.home };
    e.progressSince = world.time;
    e.stuckAttack = false;
    e.nextSwingAt = 0;
    e.windupAt = null;
    e.hitAt = null;
    e.stunUntil = 0;
    e.kb = { x: 0, z: 0 };
    e.lastHp = en.maxHp;
    if (e.boss) resetBoss(e);
  }
  for (const g of world.groups) g.aggroed = g.pullRequested = false;
}

/** A brood crab hidden and inactive at its boss's spawn until it is called (full HP waiting). */
export function makeDormant(world: World, e: Enemy): void {
  const en = e.entity;
  en.alive = false;
  en.hp = en.maxHp;
  en.pos = { ...e.home };
  en.prevPos = { ...e.home };
  en.anim = { clip: ENEMY_CLIPS.idle, startedAt: world.time };
  e.state = 'dormant';
  e.path = [];
  e.plannedTo = null;
  e.windupAt = e.hitAt = null;
  e.stunUntil = 0;
  e.kb = { x: 0, z: 0 };
  e.stuckAttack = false;
  e.lastHp = en.maxHp;
}

/** Drops swings in progress (hero death). */
export function cancelEnemySwings(world: World): void {
  for (const e of world.enemies) {
    e.windupAt = e.hitAt = null;
    if (e.boss) cancelBoss(e);
  }
}

function playing(world: World, en: Entity, clip: string): boolean {
  const len = ENEMY_CLIP_LENGTH[clip];
  return en.anim.clip === clip && len !== undefined && world.time - en.anim.startedAt < len - TIME_EPS;
}

/** Ends a wind-up without its hit; the next may start `rest` s from now. */
function cancelWindup(world: World, e: Enemy, rest: number): void {
  e.windupAt = e.hitAt = null;
  e.nextSwingAt = Math.max(e.nextSwingAt, world.time + rest);
}

/** A hero hit pushes `e` `distance` m away from `from`: a slide that decays (ENEMY_AI.knockbackDecay) and is
 *  clamped by the nav grid every tick. */
export function knockEnemy(world: World, e: Enemy, from: Vec2, distance: number): void {
  const en = e.entity;
  let dx = en.pos.x - from.x, dz = en.pos.z - from.z;
  let d = Math.hypot(dx, dz);
  if (d < LEN_EPS) { dx = -Math.sin(en.yaw); dz = -Math.cos(en.yaw); d = 1; }
  const v = distance * e.def.knockbackTaken * ENEMY_AI.knockbackDecay;
  e.kb = { x: e.kb.x + (dx / d) * v, z: e.kb.z + (dz / d) * v };
}

/** Stuns `e` for `seconds` times its def's stunTaken (the longer stun wins); a wind-up in progress is lost.
 *  An enemy immune to stuns (stunTaken 0, the boss) is not affected at all. */
export function stunEnemy(world: World, e: Enemy, seconds: number): void {
  const s = seconds * (e.def.stunTaken ?? 1);
  if (s <= 0) return;
  e.stunUntil = Math.max(e.stunUntil, world.time + s);
  if (e.hitAt !== null) {
    cancelWindup(world, e, 0);
    world.events.push({ type: 'interrupt', entity: e.entity.id });
  }
}

/** A hero hit on an enemy in its wind-up cancels it with its def's interruptChance (world rng). */
export function interruptEnemy(world: World, e: Enemy): void {
  if (e.hitAt === null || world.rng() >= e.def.interruptChance) return;
  cancelWindup(world, e, ENEMY_AI.interruptRest);
  e.entity.anim = { clip: ENEMY_CLIPS.hit, startedAt: world.time };
  world.events.push({ type: 'interrupt', entity: e.entity.id });
}

/** Deaths and damage taken since the last update: death clip, hit clip (not for a boss: it does not flinch),
 *  group pull. */
function react(world: World): void {
  for (const e of world.enemies) {
    const en = e.entity;
    if (e.state === 'dormant') continue;
    const damaged = en.hp < e.lastHp;
    e.lastHp = en.hp;
    if (!en.alive) {
      if (e.state !== 'dead') {
        e.state = 'dead';
        e.path = [];
        e.hitAt = null;
        en.anim = { clip: ENEMY_CLIPS.death, startedAt: world.time };
        if (e.boss) onBossDeath(world, e);
      }
    } else if (damaged && !e.boss && e.hitAt === null && !playing(world, en, ENEMY_CLIPS.hit)) {
      en.anim = { clip: ENEMY_CLIPS.hit, startedAt: world.time };
    }
    if (damaged) pullGroup(world, e.group);
  }
}

/** Requested pulls, then the hero within a group's aggro radius of any live member. */
function aggroByProximity(world: World): void {
  const h = world.hero.pos;
  for (const g of world.groups) {
    if (g.aggroed) continue;
    if (g.pullRequested) { g.pullRequested = false; pullGroup(world, g); continue; }
    if (g.members.some((m) => m.entity.alive && dist(m.entity.pos, h) <= g.def.aggroRadius)) pullGroup(world, g);
  }
}

/** When `e` may replan now, the sort key (earlier = more overdue); else NaN. Due when the interval has
 *  passed, or when the hero moved more than replanHeroMoved from the planned goal and at least
 *  replanMinInterval has passed since the last plan. The first plan after a pull is due at once. */
function replanKey(world: World, e: Enemy): number {
  if (e.state !== 'chase') return NaN;
  const now = world.time;
  if (e.plannedTo === null) return e.replanDue;
  if (now >= e.replanDue - TIME_EPS) return e.replanDue;
  const moved = dist(e.plannedTo, world.hero.pos) > ENEMY_AI.replanHeroMoved;
  return moved && now >= e.lastPlanAt + ENEMY_AI.replanMinInterval - TIME_EPS ? e.lastPlanAt + ENEMY_AI.replanMinInterval : NaN;
}

/** Plans at most ENEMY_AI.maxReplansPerTick due paths, most overdue first (ties by index). Allocation-free
 *  selection: one scan per plan over the (small) enemy list; a planned enemy is no longer due. */
function replan(world: World): void {
  const h = world.hero.pos;
  const now = world.time;
  for (let n = 0; n < ENEMY_AI.maxReplansPerTick; n++) {
    let best: Enemy | null = null, bestKey = Infinity;
    for (const e of world.enemies) {
      const k = replanKey(world, e);
      if (k < bestKey) { best = e; bestKey = k; } // NaN never wins; ties keep the lower index
    }
    if (!best) return;
    best.path = world.nav.findPath(best.entity.pos, h, best.def.radius) ?? [];
    best.plannedTo = { x: h.x, z: h.z };
    best.lastPlanAt = now;
    best.replanDue = now + ENEMY_AI.replanInterval;
  }
}

/** Turn rate of `e` (rad/s). */
export const turnRateOf = (e: Enemy): number => e.def.turnRate ?? ENEMY_AI.turnRate;

/** One tick of chase movement: along the path (or straight at the hero), stopping inside attack range.
 *  `speedFactor` scales the def's speed (the boss's phase 2) and its turn rate. */
export function chaseStep(world: World, e: Enemy, d: number, speedFactor = 1): void {
  const en = e.entity;
  const h = world.hero.pos;
  const turn = turnRateOf(e) * speedFactor * TICK;
  // close to the hero but turned away: shuffle until turned (back-stab window)
  const off = Math.abs(wrapPi(yawOf(h.x - en.pos.x, h.z - en.pos.z) - en.yaw));
  const creep = d <= ENEMY_AI.creepRadius && off > ENEMY_AI.creepAngle ? ENEMY_AI.creepFactor : 1;
  if (creep < 1) en.yaw = turnTowards(en.yaw, yawOf(h.x - en.pos.x, h.z - en.pos.z), turn);
  let budget = Math.min(e.def.speed * speedFactor * creep * TICK, Math.max(0, d - (e.def.attack.range - ENEMY_AI.approachSlack)));
  let pos = en.pos;
  while (budget > LEN_EPS) {
    const wp = e.path.length ? e.path[0] : h;
    const dd = dist(pos, wp);
    if (dd <= budget) {
      pos = world.nav.clampMove(pos, wp, e.def.radius);
      // only a waypoint actually reached counts (a wall may stop the step short of it)
      if (dist(pos, wp) > LEN_EPS || !e.path.length) break;
      budget -= dd;
      e.path.shift();
    } else {
      const to = { x: pos.x + ((wp.x - pos.x) / dd) * budget, z: pos.z + ((wp.z - pos.z) / dd) * budget };
      pos = world.nav.clampMove(pos, to, e.def.radius);
      budget = 0;
    }
  }
  const mx = pos.x - en.pos.x, mz = pos.z - en.pos.z;
  if (creep === 1 && Math.hypot(mx, mz) > LEN_EPS) en.yaw = turnTowards(en.yaw, yawOf(mx, mz), turn);
  en.pos = pos;
}

/** Tracks chase progress; true when the enemy is within attack range + stuckRangeSlack but has moved less
 *  than stuckMinProgress over the last stuckWindow (a gap too narrow for it, or crowded out by others). */
function stuck(world: World, e: Enemy, d: number): boolean {
  const p = e.entity.pos;
  if (dist(p, e.progressFrom) >= ENEMY_AI.stuckMinProgress) {
    e.progressFrom = { x: p.x, z: p.z };
    e.progressSince = world.time;
    return false;
  }
  return world.time - e.progressSince >= ENEMY_AI.stuckWindow - TIME_EPS && d <= e.def.attack.range + ENEMY_AI.stuckRangeSlack;
}

/** Knockback slides: every live enemy moves by its decaying push, clamped by the nav grid. */
function slide(world: World): void {
  const k = Math.exp(-ENEMY_AI.knockbackDecay * TICK);
  for (const e of world.enemies) {
    const v = e.kb;
    if (v.x === 0 && v.z === 0) continue;
    if (!e.entity.alive || Math.hypot(v.x, v.z) < 0.05) { e.kb = { x: 0, z: 0 }; continue; }
    // the distance covered this tick under exponential decay
    const f = (1 - k) / ENEMY_AI.knockbackDecay;
    push(world, e.entity, v.x * f, v.z * f);
    e.kb = { x: v.x * k, z: v.z * k };
  }
}

function act(world: World): void {
  const hero = world.hero;
  const now = world.time;
  for (const e of world.enemies) {
    if (e.boss) {
      bossAct(world, e);
      continue;
    }
    if (e.state !== 'chase' && e.state !== 'attack') continue;
    if (now < e.stunUntil - TIME_EPS) continue;
    const en = e.entity;
    const range = e.def.attack.range;
    let d = distance(en, hero);
    const reach = e.stuckAttack ? range + ENEMY_AI.stuckRangeSlack : range;
    // a wind-up is committed: it ends with its hit wherever the hero went
    if (e.state === 'attack' && e.hitAt === null && d > reach + TIME_EPS) startChase(world, e);
    if (e.state === 'chase') {
      chaseStep(world, e, d);
      d = distance(en, hero);
      if (d <= range - ENEMY_AI.approachSlack + TIME_EPS) e.state = 'attack';
      else if (stuck(world, e, d)) { e.state = 'attack'; e.stuckAttack = true; }
    }
    if (e.state !== 'attack' || e.hitAt !== null) continue;
    const want = yawOf(hero.pos.x - en.pos.x, hero.pos.z - en.pos.z);
    en.yaw = turnTowards(en.yaw, want, turnRateOf(e) * TICK);
    if (now >= e.nextSwingAt - TIME_EPS && Math.abs(wrapPi(want - en.yaw)) <= ENEMY_AI.windupFacing) {
      const a = e.def.attack;
      e.windupAt = now;
      e.hitAt = now + a.windup;
      e.attackYaw = en.yaw;
      e.nextSwingAt = e.hitAt + a.active + a.recovery;
      // the clip's blow meets the wind-up's end; before that it holds its first frame (rearing up)
      en.anim = { clip: ENEMY_CLIPS.attack, startedAt: e.hitAt - ENEMY_ATTACK_CLIP_IMPACT };
    }
  }
}

/** True when the hero's disc touches `e`'s telegraph cone (its reach and arc along the locked facing). */
export function inTelegraph(world: World, e: Enemy): boolean {
  const en = e.entity, h = world.hero;
  const dx = h.pos.x - en.pos.x, dz = h.pos.z - en.pos.z;
  const d = Math.hypot(dx, dz);
  if (d > e.def.attack.reach + h.radius) return false;
  if (d <= h.radius) return true;
  const off = Math.abs(wrapPi(yawOf(dx, dz) - e.attackYaw));
  return off <= e.def.attack.arc / 2 + Math.asin(Math.min(1, h.radius / d));
}

/** Wind-ups whose end has come hit the hero if she is in the cone (and not invulnerable). */
function resolveSwings(world: World): void {
  const hero = world.hero;
  for (const e of world.enemies) {
    if (e.hitAt === null || world.time < e.hitAt - TIME_EPS) continue;
    if (e.boss) {
      resolveBossSwing(world, e);
      continue;
    }
    e.hitAt = null;
    e.windupAt = null;
    const en = e.entity;
    if (!en.alive || !hero.alive || !inTelegraph(world, e)) continue;
    const { min, max } = e.def.attack;
    dealDamage(world, en.id, hero.id, min + Math.floor(world.rng() * (max - min + 1)));
  }
}

function push(world: World, en: Entity, dx: number, dz: number): void {
  en.pos = world.nav.clampMove(en.pos, { x: en.pos.x + dx, z: en.pos.z + dz }, en.radius);
}

/** Pushes overlapping live enemies apart (and off the hero) by their drawn body radii, clamped to walkable. Dead ones neither move nor block. */
function separate(world: World): void {
  const list = world.enemies;
  const hero = world.hero;
  for (let pass = 0; pass < ENEMY_AI.separationPasses; pass++) {
    for (let i = 0; i < list.length; i++) {
      const a = list[i].entity;
      if (!a.alive) continue;
      const ra = list[i].def.bodyRadius;
      const heavyA = !!list[i].def.heavy;
      if (hero.alive) {
        const dx = a.pos.x - hero.pos.x, dz = a.pos.z - hero.pos.z;
        const d = Math.hypot(dx, dz), need = ra + hero.radius;
        if (d < need) {
          const ux = d > LEN_EPS ? dx / d : -Math.sin(a.yaw), uz = d > LEN_EPS ? dz / d : -Math.cos(a.yaw);
          // a heavy enemy (the boss) shoves the hero aside instead of giving way
          if (heavyA) push(world, hero, -ux * (need - d), -uz * (need - d));
          else push(world, a, ux * (need - d), uz * (need - d));
        }
      }
      for (let k = i + 1; k < list.length; k++) {
        const b = list[k].entity;
        if (!b.alive) continue;
        const dx = b.pos.x - a.pos.x, dz = b.pos.z - a.pos.z;
        // every pair keeps its drawn bodies apart (spawn layouts are fitted with body radii too)
        const need = ra + list[k].def.bodyRadius;
        const d = Math.hypot(dx, dz);
        if (d >= need) continue;
        // coincident: split along a direction fixed by the pair's indices (deterministic)
        const ang = (i + 2 * k) * GOLDEN_ANGLE;
        const ux = d > LEN_EPS ? dx / d : Math.sin(ang), uz = d > LEN_EPS ? dz / d : Math.cos(ang);
        // a heavy one stays put and the other takes the whole push; two heavy ones share it
        const heavyB = !!list[k].def.heavy;
        const shareA = heavyA === heavyB ? 0.5 : heavyA ? 0 : 1;
        push(world, a, -ux * (need - d) * shareA, -uz * (need - d) * shareA);
        push(world, b, ux * (need - d) * (1 - shareA), uz * (need - d) * (1 - shareA));
      }
    }
  }
}

/** One tick of enemy AI. Runs after the hero's hits for the tick have been resolved. */
export function updateEnemies(world: World): void {
  if (!world.enemies.length) return;
  react(world);
  if (!world.hero.alive) return;
  aggroByProximity(world);
  replan(world);
  slide(world);
  act(world);
  resolveSwings(world);
  separate(world);
}
