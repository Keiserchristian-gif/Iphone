/**
 * Enemy groups and AI (Task 6): idle -> chase (NavGrid paths) -> attack (swing every `interval`, damage at
 * `impact` through the shared damage path) -> dead. A group pulls as a whole when the hero comes within its
 * aggro radius of any live member or damages any member. All numbers come from src/data/enemies.ts.
 */
import { ENEMIES, ENEMY_AI, ENEMY_CLIPS, ENEMY_CLIP_LENGTH, type EncounterGroup, type EnemyDef } from '../data/enemies';
import { turnTowards, yawOf } from './angles';
import { TIME_EPS, dealDamage } from './combat';
import type { Vec2 } from './navGrid';
import { distance } from './targeting';
import { TICK, type Entity } from './types';
import type { World } from './world';

export type EnemyAiState = 'idle' | 'chase' | 'attack' | 'dead';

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
  /** Earliest start of the next swing (s). */
  nextSwingAt: number;
  /** Impact time of the swing in progress, or null. */
  hitAt: number | null;
  /** HP seen at the end of the previous update (damage detection). */
  lastHp: number;
}

/** Lengths below this count as zero (m). */
const LEN_EPS = 1e-9;
/** Spreads directions picked from small integers evenly around the circle. */
const GOLDEN_ANGLE = Math.PI * (3 - Math.sqrt(5));

const dist = (a: Vec2, b: Vec2) => Math.hypot(a.x - b.x, a.z - b.z);

/** Positions for the members sharing spawn `s` (their radii). A point fits when the disc can stand there,
 *  walk straight to the spawn and keeps clear of every member placed so far (`placed` included).
 *  Several members first try a ring of ENEMY_AI.sharedSpawnOffset around the spawn, evenly spread and
 *  rotated until all fit (the spawn stays their centre). Otherwise (one member, or a spawn near a wall)
 *  each member takes the spawn itself or else the first fitting ring point in angle order; last resort is
 *  the nearest fitting cell. */
function placeAround(world: World, s: Vec2, radii: number[], placed: Array<{ p: Vec2; r: number }>): Vec2[] {
  const nav = world.nav;
  const n = radii.length;
  const off = ENEMY_AI.sharedSpawnOffset;
  const step = ENEMY_AI.sharedSpawnAngleStep;
  const steps = Math.round((2 * Math.PI) / step);
  const ring = (a: number): Vec2 => ({ x: s.x + off * Math.sin(a), z: s.z + off * Math.cos(a) });
  const fits = (p: Vec2, r: number, others: Array<{ p: Vec2; r: number }>) =>
    nav.canStand(p, r) && dist(nav.clampMove(s, p, r), p) <= LEN_EPS && others.every((o) => dist(p, o.p) >= o.r + r);

  if (n > 1) {
    for (let i = 0; i < steps; i++) {
      const taken = [...placed];
      const ps: Vec2[] = [];
      for (let k = 0; k < n; k++) {
        const p = ring(i * step + (k * 2 * Math.PI) / n);
        if (!fits(p, radii[k], taken)) break;
        ps.push(p);
        taken.push({ p, r: radii[k] });
      }
      if (ps.length === n) return ps;
    }
  }

  const taken = [...placed];
  const out: Vec2[] = [];
  for (let k = 0; k < n; k++) {
    const r = radii[k];
    const candidates = [{ x: s.x, z: s.z }, ...Array.from({ length: steps }, (_, i) => ring(i * step))];
    const p = candidates.find((c) => fits(c, r, taken)) ?? nav.nearestWalkable(ring((k * 2 * Math.PI) / n), r);
    out.push(p);
    taken.push({ p, r });
  }
  return out;
}

/** Creates the groups' enemies at their spawns, idle, facing HeroSpawn. Appends to World.enemies/groups. */
export function spawnGroups(world: World, groups: EncounterGroup[], spawns: Vec2[]): void {
  const placed: Array<{ p: Vec2; r: number }> = world.enemies
    .filter((e) => e.entity.alive)
    .map((e) => ({ p: e.home, r: e.def.radius }));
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
      const radii = idx.map((i) => ENEMIES[gd.members[i].kind].radius);
      const ps = placeAround(world, spawns[s], radii, placed);
      idx.forEach((i, k) => {
        pos[i] = ps[k];
        placed.push({ p: ps[k], r: radii[k] });
      });
    }
    const look = world.heroSpawn.pos;
    gd.members.forEach((m, i) => {
      const def = ENEMIES[m.kind];
      const p = pos[i];
      const yaw = yawOf(look.x - p.x, look.z - p.z);
      const entity = world.addEntity(m.kind, p, { maxHp: def.maxHp, radius: def.radius, yaw });
      const e: Enemy = {
        entity, def, group, index: world.enemies.length,
        home: { x: p.x, z: p.z }, homeYaw: yaw,
        state: 'idle', path: [], replanDue: 0, lastPlanAt: -Infinity, plannedTo: null, nextSwingAt: 0, hitAt: null, lastHp: def.maxHp,
        progressFrom: { x: p.x, z: p.z }, progressSince: 0, stuckAttack: false,
      };
      world.enemies.push(e);
      group.members.push(e);
    });
    world.groups.push(group);
  }
}

/** Pulls a group (all live members chase); emits `aggro` once. No-op while the hero is dead. */
export function pullGroup(world: World, group: EnemyGroup): void {
  if (group.aggroed || !world.hero.alive) return;
  const live = group.members.filter((m) => m.entity.alive);
  if (!live.length) return;
  group.aggroed = true;
  world.events.push({ type: 'aggro', group: group.id });
  for (const m of live) {
    startChase(world, m);
    m.path = [];
    m.plannedTo = null;
    m.replanDue = world.time;
  }
}

function startChase(world: World, e: Enemy): void {
  e.state = 'chase';
  e.stuckAttack = false;
  e.progressFrom = { x: e.entity.pos.x, z: e.entity.pos.z };
  e.progressSince = world.time;
}

/** Every enemy back to its spawn: full HP, alive, idle, timers cleared; groups not aggroed. */
export function resetEnemies(world: World): void {
  for (const e of world.enemies) {
    const en = e.entity;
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
    e.hitAt = null;
    e.lastHp = en.maxHp;
  }
  for (const g of world.groups) g.aggroed = g.pullRequested = false;
}

/** Drops swings in progress (hero death). */
export function cancelEnemySwings(world: World): void {
  for (const e of world.enemies) e.hitAt = null;
}

function playing(world: World, en: Entity, clip: string): boolean {
  const len = ENEMY_CLIP_LENGTH[clip];
  return en.anim.clip === clip && len !== undefined && world.time - en.anim.startedAt < len - TIME_EPS;
}

/** Deaths and damage taken since the last update: death clip, hit clip, group pull. */
function react(world: World): void {
  for (const e of world.enemies) {
    const en = e.entity;
    const damaged = en.hp < e.lastHp;
    e.lastHp = en.hp;
    if (!en.alive) {
      if (e.state !== 'dead') {
        e.state = 'dead';
        e.path = [];
        e.hitAt = null;
        en.anim = { clip: ENEMY_CLIPS.death, startedAt: world.time };
      }
    } else if (damaged && !playing(world, en, ENEMY_CLIPS.attack)) {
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

/** One tick of chase movement: along the path (or straight at the hero), stopping inside attack range. */
function chaseStep(world: World, e: Enemy, d: number): void {
  const en = e.entity;
  const h = world.hero.pos;
  let budget = Math.min(e.def.speed * TICK, Math.max(0, d - (e.def.attack.range - ENEMY_AI.approachSlack)));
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
  if (Math.hypot(mx, mz) > LEN_EPS) en.yaw = turnTowards(en.yaw, yawOf(mx, mz), ENEMY_AI.turnRate * TICK);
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

function act(world: World): void {
  const hero = world.hero;
  for (const e of world.enemies) {
    if (e.state !== 'chase' && e.state !== 'attack') continue;
    const en = e.entity;
    const range = e.def.attack.range;
    let d = distance(en, hero);
    const reach = e.stuckAttack ? range + ENEMY_AI.stuckRangeSlack : range;
    if (e.state === 'attack' && d > reach + TIME_EPS) startChase(world, e);
    if (e.state === 'chase') {
      chaseStep(world, e, d);
      d = distance(en, hero);
      if (d <= range - ENEMY_AI.approachSlack + TIME_EPS) e.state = 'attack';
      else if (stuck(world, e, d)) { e.state = 'attack'; e.stuckAttack = true; }
    }
    if (e.state !== 'attack') continue;
    en.yaw = turnTowards(en.yaw, yawOf(hero.pos.x - en.pos.x, hero.pos.z - en.pos.z), ENEMY_AI.turnRate * TICK);
    if (world.time >= e.nextSwingAt - TIME_EPS && e.hitAt === null) {
      e.nextSwingAt = world.time + e.def.attack.interval;
      e.hitAt = world.time + e.def.attack.impact;
      en.anim = { clip: ENEMY_CLIPS.attack, startedAt: world.time };
    }
  }
}

/** Swings whose impact time has come hit the hero if it is still (nearly) in reach. */
function resolveSwings(world: World): void {
  const hero = world.hero;
  for (const e of world.enemies) {
    if (e.hitAt === null || world.time < e.hitAt - TIME_EPS) continue;
    e.hitAt = null;
    const en = e.entity;
    if (!en.alive || !hero.alive || distance(en, hero) > e.def.attack.range + ENEMY_AI.hitRangeSlack) continue;
    const { min, max } = e.def.attack;
    dealDamage(world, en.id, hero.id, min + Math.floor(world.rng() * (max - min + 1)));
  }
}

const engaged = (e: Enemy): boolean => e.state === 'chase' || e.state === 'attack';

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
      const engagedA = engaged(list[i]);
      if (hero.alive) {
        const dx = a.pos.x - hero.pos.x, dz = a.pos.z - hero.pos.z;
        const d = Math.hypot(dx, dz), need = ra + hero.radius;
        if (d < need) {
          const ux = d > LEN_EPS ? dx / d : -Math.sin(a.yaw), uz = d > LEN_EPS ? dz / d : -Math.cos(a.yaw);
          push(world, a, ux * (need - d), uz * (need - d));
        }
      }
      for (let k = i + 1; k < list.length; k++) {
        const b = list[k].entity;
        if (!b.alive) continue;
        const dx = b.pos.x - a.pos.x, dz = b.pos.z - a.pos.z;
        // engaged pairs keep their drawn bodies apart; idle members keep the nav spacing so a
        // spawn layout fitted with nav radii is not shoved apart at home
        const need = engagedA && engaged(list[k]) ? ra + list[k].def.bodyRadius : a.radius + b.radius;
        const d = Math.hypot(dx, dz);
        if (d >= need) continue;
        // coincident: split along a direction fixed by the pair's indices (deterministic)
        const ang = (i + 2 * k) * GOLDEN_ANGLE;
        const ux = d > LEN_EPS ? dx / d : Math.sin(ang), uz = d > LEN_EPS ? dz / d : Math.cos(ang);
        const half = (need - d) / 2;
        push(world, a, -ux * half, -uz * half);
        push(world, b, ux * half, uz * half);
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
  act(world);
  resolveSwings(world);
  separate(world);
}
