import type { NavGrid, Vec2 } from './navGrid';
import { mulberry32 } from './rng';
import { TICK, type Command, type Entity, type EntityId, type HeroState, type PendingHit, type Projectile, type SimEvent } from './types';
import { GUARDIAN, RESPAWN_DELAY } from '../data/guardian';
import type { EncounterGroup } from '../data/enemies';
import { TIME_EPS, decayRage, newHeroState, resolvePendingHits, updateAutoAttack, updateProjectiles } from './combat';
import { isRolling, pressAbility, rollStep, stickToWorld } from './abilities';
import { applyTargetCommand } from './targeting';
import { turnTowards, yawOf } from './angles';
import { cancelEnemySwings, resetEnemies, spawnGroups, updateEnemies, type Enemy, type EnemyGroup } from './enemyAi';

export const HERO_SPEED = 4.5;
export const HERO_TURN_RATE = 12;
export const HERO_RADIUS = 0.4;
export const HERO_MAX_HP = GUARDIAN.maxHp;

export class World {
  time = 0;
  hero: Entity;
  entities = new Map<EntityId, Entity>();
  events: SimEvent[] = [];
  /** All sim randomness. Tests may replace it with a stub. */
  rng: () => number;
  heroState: HeroState = newHeroState();
  /** Shield throws in flight (Task 6 drops them on hero death). */
  projectiles: Projectile[] = [];
  /** Hero hits waiting for their animation impact time. */
  pendingHits: PendingHit[] = [];
  /** Earliest time the next auto-attack swing may start. */
  nextSwingAt = 0;
  /** Unit direction of the current / last dodge roll. */
  rollDir: Vec2 = { x: 0, z: 1 };
  /** Entity the hero keeps turning towards while the stick is idle (set by a swing or a targeted press). */
  faceTarget: EntityId | null = null;
  /** Where the hero starts and respawns. */
  readonly heroSpawn: { pos: Vec2; yaw: number };
  /** AI-driven enemies (spawnEncounter), in spawn order. */
  enemies: Enemy[] = [];
  groups: EnemyGroup[] = [];
  /** Time of the hero's death while a respawn is pending, else null. */
  private heroDiedAt: number | null = null;
  /** `cleared` was emitted since the last respawn / restart. */
  private clearedFired = false;
  private nextId = 1;
  private nextProjectileId = 1;

  constructor(readonly nav: NavGrid, seed: number, heroStart?: { pos: Vec2; yaw: number }) {
    this.rng = mulberry32(seed);
    const start = heroStart ?? { pos: nav.nearestWalkable({ x: 0, z: 0 }, HERO_RADIUS), yaw: 0 };
    this.heroSpawn = { pos: { x: start.pos.x, z: start.pos.z }, yaw: start.yaw };
    this.hero = this.addEntity('hero', start.pos, { maxHp: HERO_MAX_HP, radius: HERO_RADIUS, yaw: start.yaw });
  }

  /** Creates the encounter's enemies (idle, full HP) at `spawns[member.spawn]`; members sharing a spawn
   *  are offset around it on fitting cells. */
  spawnEncounter(groups: EncounterGroup[], spawns: Vec2[]): void {
    spawnGroups(this, groups, spawns);
  }

  /** Pulls the group with this id at the next step, as if the hero had come within its aggro radius. */
  pullGroup(id: string): void {
    const g = this.groups.find((x) => x.id === id);
    if (!g) throw new Error(`pullGroup: unknown group ${id}`);
    if (!g.aggroed) g.pullRequested = true;
  }

  /** Full reset (the „Erneut spielen“ button): as a respawn, without the event, and `cleared` re-armed. */
  restart(): void {
    this.resetAll();
  }

  addEntity(kind: Entity['kind'], pos: Vec2, o: { maxHp: number; radius: number; yaw?: number }): Entity {
    const e: Entity = {
      id: this.nextId++, kind,
      pos: { x: pos.x, z: pos.z }, prevPos: { x: pos.x, z: pos.z },
      yaw: o.yaw ?? 0, prevYaw: o.yaw ?? 0,
      radius: o.radius, hp: o.maxHp, maxHp: o.maxHp, alive: true,
      anim: { clip: 'idle', startedAt: 0 },
    };
    this.entities.set(e.id, e);
    return e;
  }

  newProjectileId(): number {
    return this.nextProjectileId++;
  }

  step(cmd: Command): void {
    // the last unguarded number of a command: a non-finite camera yaw would turn the hero's position into NaN
    if (!Number.isFinite(cmd.cameraYaw)) cmd = { ...cmd, cameraYaw: 0 };
    this.events = [];
    for (const e of this.entities.values()) {
      e.prevPos = { x: e.pos.x, z: e.pos.z };
      e.prevYaw = e.yaw;
    }
    this.time += TICK;
    this.checkHeroDeath(); // also catches deaths dealt between steps
    const respawning = this.heroDiedAt !== null && this.time >= this.heroDiedAt + RESPAWN_DELAY - TIME_EPS;
    if (respawning) this.respawn();
    if (this.hero.alive) {
      // a press or tap made during the countdown is not carried onto the fresh hero
      if (!respawning) applyTargetCommand(this, cmd.target);
      updateAutoAttack(this);
      if (cmd.ability && !respawning) pressAbility(this, cmd.ability, cmd);
      if (isRolling(this)) rollStep(this);
      else this.moveHero(cmd);
    }
    resolvePendingHits(this);
    updateProjectiles(this);
    updateEnemies(this);
    decayRage(this);
    this.checkHeroDeath();
    this.checkCleared();
  }

  /** On a fresh hero death: `heroDeath`, death clip, hero hits / projectiles / enemy swings dropped,
   *  respawn scheduled. */
  private checkHeroDeath(): void {
    const h = this.hero;
    if (h.alive || this.heroDiedAt !== null) return;
    this.heroDiedAt = this.time;
    this.events.push({ type: 'heroDeath' });
    h.anim = { clip: 'death', startedAt: this.time };
    this.pendingHits = [];
    for (const p of this.projectiles) this.events.push({ type: 'projectileEnd', id: p.id });
    this.projectiles = [];
    this.heroState.target = null;
    this.faceTarget = null;
    cancelEnemySwings(this);
  }

  private respawn(): void {
    this.resetAll();
    this.events.push({ type: 'respawn' });
  }

  /** Hero at HeroSpawn with full HP and a fresh HeroState; hits, projectiles and timers cleared; every
   *  enemy back at its spawn; `cleared` re-armed. */
  private resetAll(): void {
    const h = this.hero;
    const { pos, yaw } = this.heroSpawn;
    h.pos = { x: pos.x, z: pos.z };
    h.prevPos = { x: pos.x, z: pos.z };
    h.yaw = h.prevYaw = yaw;
    h.hp = h.maxHp;
    h.alive = true;
    h.anim = { clip: 'idle', startedAt: this.time };
    this.heroState = newHeroState();
    this.projectiles = [];
    this.pendingHits = [];
    this.nextSwingAt = 0;
    this.rollDir = { x: 0, z: 1 };
    this.faceTarget = null;
    this.heroDiedAt = null;
    this.clearedFired = false;
    resetEnemies(this);
  }

  /** `cleared` needs a living hero: a hero that dies on the clearing tick respawns into a reset encounter. */
  private checkCleared(): void {
    if (this.clearedFired || !this.hero.alive || !this.enemies.length || this.enemies.some((e) => e.entity.alive)) return;
    this.clearedFired = true;
    this.events.push({ type: 'cleared' });
  }

  private moveHero(cmd: Command): void {
    const h = this.hero;
    const maxTurn = HERO_TURN_RATE * TICK;
    const { dir, len } = stickToWorld(cmd.move, cmd.cameraYaw);
    if (len === 0) {
      // stick idle: keep facing the target of the last swing / targeted ability
      const t = this.faceTarget === null ? undefined : this.entities.get(this.faceTarget);
      if (!t || !t.alive) { this.faceTarget = null; return; }
      const dx = t.pos.x - h.pos.x, dz = t.pos.z - h.pos.z;
      if (Math.hypot(dx, dz) > 1e-9) h.yaw = turnTowards(h.yaw, yawOf(dx, dz), maxTurn);
      return;
    }
    this.faceTarget = null;
    const dx = dir.x, dz = dir.z;
    const step = HERO_SPEED * TICK;
    h.pos = this.nav.clampMove(h.pos, { x: h.pos.x + dx * step, z: h.pos.z + dz * step }, h.radius);
    h.yaw = turnTowards(h.yaw, yawOf(dx, dz), maxTurn);
  }
}
