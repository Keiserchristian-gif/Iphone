import type { NavGrid, Vec2 } from './navGrid';
import { mulberry32 } from './rng';
import { TICK, type Command, type Entity, type EntityId, type HeroState, type PendingHit, type Projectile, type SimEvent } from './types';
import { GUARDIAN } from '../data/guardian';
import { decayRage, newHeroState, resolvePendingHits, updateAutoAttack, updateProjectiles } from './combat';
import { isRolling, pressAbility, rollStep, stickToWorld } from './abilities';
import { applyTargetCommand } from './targeting';

export const HERO_SPEED = 4.5;
export const HERO_TURN_RATE = 12;
export const HERO_RADIUS = 0.4;
export const HERO_MAX_HP = GUARDIAN.maxHp;

function wrapPi(a: number): number {
  const t = (a + Math.PI) % (2 * Math.PI);
  return (t < 0 ? t + 2 * Math.PI : t) - Math.PI;
}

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
  private nextId = 1;
  private nextProjectileId = 1;

  constructor(readonly nav: NavGrid, seed: number, heroStart?: { pos: Vec2; yaw: number }) {
    this.rng = mulberry32(seed);
    const start = heroStart ?? { pos: nav.nearestWalkable({ x: 0, z: 0 }, HERO_RADIUS), yaw: 0 };
    this.hero = this.addEntity('hero', start.pos, { maxHp: HERO_MAX_HP, radius: HERO_RADIUS, yaw: start.yaw });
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
    this.events = [];
    for (const e of this.entities.values()) {
      e.prevPos = { x: e.pos.x, z: e.pos.z };
      e.prevYaw = e.yaw;
    }
    this.time += TICK;
    if (this.hero.alive) applyTargetCommand(this, cmd.target);
    updateAutoAttack(this);
    if (cmd.ability) pressAbility(this, cmd.ability, cmd);
    if (this.hero.alive && isRolling(this)) rollStep(this);
    else this.moveHero(cmd);
    resolvePendingHits(this);
    updateProjectiles(this);
    decayRage(this);
  }

  private moveHero(cmd: Command): void {
    const h = this.hero;
    if (!h.alive) return;
    const { dir, len } = stickToWorld(cmd.move, cmd.cameraYaw);
    if (len === 0) return;
    const dx = dir.x, dz = dir.z;
    const step = HERO_SPEED * TICK;
    h.pos = this.nav.clampMove(h.pos, { x: h.pos.x + dx * step, z: h.pos.z + dz * step }, h.radius);
    const want = Math.atan2(dx, dz);
    const diff = wrapPi(want - h.yaw);
    const maxTurn = HERO_TURN_RATE * TICK;
    h.yaw = wrapPi(h.yaw + Math.max(-maxTurn, Math.min(maxTurn, diff)));
  }
}
