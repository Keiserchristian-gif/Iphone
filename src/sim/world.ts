import type { NavGrid, Vec2 } from './navGrid';
import { mulberry32 } from './rng';
import { TICK, type Command, type Entity, type EntityId, type HeroState, type PendingHit, type Projectile, type SimEvent } from './types';
import { ABILITIES, BASIC, HERO, RESPAWN_DELAY } from '../data/demonHunter';
import type { EncounterGroup } from '../data/enemies';
import { bossGroup } from '../data/boss';
import {
  TIME_EPS, dashMoving, isCasting, isWhirling, newHeroState, regenerate, resolvePendingHits, slideHero, updateBasicAttack, updateHeroEffects,
  updateProjectiles,
} from './combat';
import { dashStep, pressAbility, pressBuffered, stickDirection, stickToWorld } from './abilities';
import { wrapPi, yawOf } from './angles';
import { demonSpeed } from './combat';
import { updateHeroResources } from './fury';
import { cancelEnemySwings, resetEnemies, spawnGroups, updateEnemies, type Enemy, type EnemyGroup } from './enemyAi';

export const HERO_SPEED = HERO.speed;
export const HERO_RADIUS = HERO.radius;
export const HERO_MAX_HP = HERO.maxHp;

export class World {
  time = 0;
  hero: Entity;
  entities = new Map<EntityId, Entity>();
  events: SimEvent[] = [];
  /** All sim randomness. Tests may replace it with a stub. */
  rng: () => number;
  heroState: HeroState = newHeroState();
  /** Thrown glaives in flight. */
  projectiles: Projectile[] = [];
  /** Hero hits waiting for their animation impact time. */
  pendingHits: PendingHit[] = [];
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
  private enemyById = new Map<EntityId, Enemy>();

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
    for (const e of this.enemies) this.enemyById.set(e.entity.id, e);
  }

  /** Puts the Abgrundkrabbe (and its hidden brood) at `pos` as group `id`: spawnEncounter([bossGroup(0, id)], [pos]).
   *  Returns its enemy record. */
  spawnBoss(pos: Vec2, id?: string): Enemy {
    this.spawnEncounter([bossGroup(0, id)], [pos]);
    return this.enemies.find((e) => e.boss && e.group.id === (id ?? bossGroup(0).id))!;
  }

  /** The first boss of the encounter (alive or not), or undefined. */
  get bossEnemy(): Enemy | undefined {
    return this.enemies.find((e) => e.boss);
  }

  /** The AI state of an enemy entity (undefined for the hero and for bare entities). */
  enemyOf(id: EntityId): Enemy | undefined {
    return this.enemyById.get(id);
  }

  /** Pulls the group with this id at the next step, as if the hero had come within its aggro radius. */
  pullGroup(id: string): void {
    const g = this.groups.find((x) => x.id === id);
    if (!g) throw new Error(`pullGroup: unknown group ${id}`);
    if (!g.aggroed) g.pullRequested = true;
  }

  /** Full reset (the „Erneut spielen“ button): as a respawn, without the event, and `cleared` re-armed. */
  restart(): void {
    this.resetAll(false);
  }

  addEntity(kind: Entity['kind'], pos: Vec2, o: { maxHp: number; radius: number; body?: number; yaw?: number }): Entity {
    const e: Entity = {
      id: this.nextId++, kind,
      pos: { x: pos.x, z: pos.z }, prevPos: { x: pos.x, z: pos.z },
      yaw: o.yaw ?? 0, prevYaw: o.yaw ?? 0,
      radius: o.radius, body: o.body ?? o.radius, hp: o.maxHp, maxHp: o.maxHp, alive: true,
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
      // a press held through the countdown is not carried onto the fresh hero
      if (!respawning) {
        pressBuffered(this, cmd);
        if (cmd.ability) pressAbility(this, cmd.ability, cmd);
        updateBasicAttack(this, cmd.attack, stickDirection(cmd));
      }
      if (dashMoving(this)) dashStep(this);
      else this.moveHero(cmd);
      slideHero(this);
    }
    resolvePendingHits(this);
    updateHeroEffects(this);
    updateProjectiles(this);
    updateEnemies(this);
    regenerate(this);
    updateHeroResources(this);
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
    const hs = this.heroState;
    hs.dashUntil = hs.whirlUntil = hs.castUntil = hs.demonUntil = 0;
    hs.buffered = null;
    cancelEnemySwings(this);
  }

  private respawn(): void {
    this.resetAll(true);
    this.heroState.invulnUntil = this.time + HERO.respawnInvuln;
    this.events.push({ type: 'respawn' });
  }

  /** Hero at HeroSpawn with full HP and a fresh HeroState; hits, projectiles and timers cleared; every
   *  enemy back at its spawn (after a death a killed boss stays dead); `cleared` re-armed. */
  private resetAll(keepDefeatedBosses: boolean): void {
    const h = this.hero;
    const { pos, yaw } = this.heroSpawn;
    h.pos = { x: pos.x, z: pos.z };
    h.prevPos = { x: pos.x, z: pos.z };
    h.yaw = h.prevYaw = yaw;
    h.hp = h.maxHp;
    h.alive = true;
    h.anim = { clip: 'idle', startedAt: this.time };
    this.heroState = newHeroState();
    for (const p of this.projectiles) this.events.push({ type: 'projectileEnd', id: p.id });
    this.projectiles = [];
    this.pendingHits = [];
    this.heroDiedAt = null;
    this.clearedFired = false;
    resetEnemies(this, keepDefeatedBosses);
  }

  /** `cleared` needs a living hero: a hero that dies on the clearing tick respawns into a reset encounter. */
  private checkCleared(): void {
    if (this.clearedFired || !this.hero.alive || !this.enemies.length || this.enemies.some((e) => e.entity.alive)) return;
    this.clearedFired = true;
    this.events.push({ type: 'cleared' });
  }

  /** Walking: speed scaled by the stick (no acceleration), slowed while a swing is young, during a whirl and
   *  stopped during the leap. Facing eases towards the walking direction (exp. rate 16/s, 24/s with attack
   *  held) except right after a swing, which keeps its snapped facing. */
  private moveHero(cmd: Command): void {
    const h = this.hero;
    const hs = this.heroState;
    if (isCasting(this)) return;
    const { dir, len } = stickToWorld(cmd.move, cmd.cameraYaw);
    if (len === 0) return;
    const sinceSwing = this.time - hs.lastSwingAt;
    let factor = 1;
    if (sinceSwing < BASIC.swingWindow - TIME_EPS) factor = BASIC.swingMove;
    if (isWhirling(this)) factor = ABILITIES.whirl.move;
    const step = HERO_SPEED * demonSpeed(this) * factor * TICK;
    h.pos = this.nav.clampMove(h.pos, { x: h.pos.x + dir.x * step, z: h.pos.z + dir.z * step }, h.radius);
    if (sinceSwing < BASIC.facingHold - TIME_EPS) return;
    const rate = cmd.attack ? HERO.turnRateAttacking : HERO.turnRate;
    h.yaw = wrapPi(h.yaw + wrapPi(yawOf(dir.x, dir.z) - h.yaw) * (1 - Math.exp(-rate * TICK)));
  }
}
