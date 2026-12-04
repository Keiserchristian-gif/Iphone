import type { NavGrid, Vec2 } from './navGrid';
import { mulberry32 } from './rng';
import { TICK, type Command, type Entity, type EntityId, type SimEvent } from './types';

export const HERO_SPEED = 4.5;
export const HERO_TURN_RATE = 12;
export const HERO_RADIUS = 0.4;
export const HERO_MAX_HP = 240;

function wrapPi(a: number): number {
  const t = (a + Math.PI) % (2 * Math.PI);
  return (t < 0 ? t + 2 * Math.PI : t) - Math.PI;
}

export class World {
  time = 0;
  hero: Entity;
  entities = new Map<EntityId, Entity>();
  events: SimEvent[] = [];
  readonly rng: () => number;
  private nextId = 1;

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

  step(cmd: Command): void {
    this.events = [];
    for (const e of this.entities.values()) {
      e.prevPos = { x: e.pos.x, z: e.pos.z };
      e.prevYaw = e.yaw;
    }
    this.time += TICK;
    this.moveHero(cmd);
  }

  private moveHero(cmd: Command): void {
    const h = this.hero;
    if (!h.alive) return;
    let sx = cmd.move.x, sz = cmd.move.z;
    const len = Math.hypot(sx, sz);
    if (len > 1) { sx /= len; sz /= len; }
    if (len < 1e-6) return;
    // Camera at yaw t sits at (sin t, cos t) looking towards (-sin t, -cos t); right = (cos t, -sin t).
    // Stick up (z=1) -> forward; yaw 0 -> -z, yaw pi/2 -> -x.
    const s = Math.sin(cmd.cameraYaw), c = Math.cos(cmd.cameraYaw);
    const dx = sx * c - sz * s;
    const dz = -sx * s - sz * c;
    const step = HERO_SPEED * TICK;
    h.pos = this.nav.clampMove(h.pos, { x: h.pos.x + dx * step, z: h.pos.z + dz * step }, h.radius);
    const want = Math.atan2(dx, dz);
    const diff = wrapPi(want - h.yaw);
    const maxTurn = HERO_TURN_RATE * TICK;
    h.yaw = wrapPi(h.yaw + Math.max(-maxTurn, Math.min(maxTurn, diff)));
  }
}
