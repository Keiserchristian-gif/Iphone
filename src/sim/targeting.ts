import type { Vec2 } from './navGrid';
import type { Entity } from './types';
import type { World } from './world';

/** Slack for range comparisons (m). */
const RANGE_EPS = 1e-9;

export function isLiveEnemy(e: Entity | undefined): e is Entity {
  return !!e && e.alive && e.kind !== 'hero';
}

export function distance(a: Entity, b: Entity): number {
  return Math.hypot(a.pos.x - b.pos.x, a.pos.z - b.pos.z);
}

/** Every live enemy whose body comes within `range` of `centre` (centre distance <= range + body). */
export function enemiesNear(world: World, centre: Vec2, range: number): Entity[] {
  const out: Entity[] = [];
  for (const e of world.entities.values()) {
    if (isLiveEnemy(e) && Math.hypot(e.pos.x - centre.x, e.pos.z - centre.z) <= range + e.body + RANGE_EPS) out.push(e);
  }
  return out;
}

/** True when `e`'s body is within `reach` of `from` and its centre lies within the `arc` (full angle, rad)
 *  around `yaw`; an enemy standing on `from` always counts. */
export function inArc(from: Vec2, yaw: number, e: Entity, reach: number, arc: number): boolean {
  const dx = e.pos.x - from.x, dz = e.pos.z - from.z;
  const d = Math.hypot(dx, dz);
  if (d > reach + e.body + RANGE_EPS) return false;
  if (d < 1e-6) return true;
  return (dx * Math.sin(yaw) + dz * Math.cos(yaw)) / d >= Math.cos(arc / 2) - 1e-9;
}

/**
 * Auto-aim (Runenmark): the nearest live enemy within `range` (plus its body) inside ±`halfAngle` of `dir`
 * (a unit vector); when there is none and `orNearest` is set, the nearest within `range` at any angle;
 * otherwise null.
 */
export function autoAim(world: World, from: Vec2, dir: Vec2, range: number, halfAngle: number, orNearest: boolean): Entity | null {
  const cosHalf = Math.cos(halfAngle);
  let cone: Entity | null = null, coneD = Infinity;
  let any: Entity | null = null, anyD = Infinity;
  for (const e of enemiesNear(world, from, range)) {
    const dx = e.pos.x - from.x, dz = e.pos.z - from.z;
    const d = Math.hypot(dx, dz);
    if (d < anyD) { anyD = d; any = e; }
    const inCone = d < 1e-6 || (dx * dir.x + dz * dir.z) / d >= cosHalf - 1e-9;
    if (inCone && d < coneD) { coneD = d; cone = e; }
  }
  return cone ?? (orNearest ? any : null);
}
