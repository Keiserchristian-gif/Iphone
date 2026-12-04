import { TARGET_CONE_HALF_ANGLE } from '../data/guardian';
import type { Entity, EntityId } from './types';
import type { World } from './world';

/** Slack for range comparisons (m). */
const RANGE_EPS = 1e-9;

export function isLiveEnemy(e: Entity | undefined): e is Entity {
  return !!e && e.alive && e.kind !== 'hero';
}

export function distance(a: Entity, b: Entity): number {
  return Math.hypot(a.pos.x - b.pos.x, a.pos.z - b.pos.z);
}

export function inRange(a: Entity, b: Entity, range: number): boolean {
  return distance(a, b) <= range + RANGE_EPS;
}

/** Every live enemy within `range` of the hero. */
export function enemiesInRange(world: World, range: number): Entity[] {
  const out: Entity[] = [];
  for (const e of world.entities.values()) if (isLiveEnemy(e) && inRange(world.hero, e, range)) out.push(e);
  return out;
}

/**
 * Explicit live target within range wins; otherwise the nearest live enemy within `range` inside a 120°
 * cone in front of the hero; otherwise the nearest live enemy within `range`; otherwise null.
 */
export function selectTarget(world: World, range: number): EntityId | null {
  const h = world.hero;
  const explicit = world.heroState.target === null ? undefined : world.entities.get(world.heroState.target);
  if (isLiveEnemy(explicit) && inRange(h, explicit, range)) return explicit.id;

  const fx = Math.sin(h.yaw), fz = Math.cos(h.yaw);
  const cosHalf = Math.cos(TARGET_CONE_HALF_ANGLE);
  let cone: Entity | null = null, coneD = Infinity;
  let any: Entity | null = null, anyD = Infinity;
  for (const e of enemiesInRange(world, range)) {
    const dx = e.pos.x - h.pos.x, dz = e.pos.z - h.pos.z;
    const d = Math.hypot(dx, dz);
    if (d < anyD) { anyD = d; any = e; }
    const inCone = d < 1e-9 || (dx * fx + dz * fz) / d >= cosHalf;
    if (inCone && d < coneD) { coneD = d; cone = e; }
  }
  return (cone ?? any)?.id ?? null;
}

/** Applies Command.target: an id sets the target only to a live non-hero entity, 'clear' clears it (and
 *  stops the hero turning towards it), null leaves it unchanged. */
export function applyTargetCommand(world: World, target: EntityId | null | 'clear'): void {
  if (target === null) return;
  if (target === 'clear') {
    world.heroState.target = null;
    world.faceTarget = null;
    return;
  }
  const e = world.entities.get(target);
  if (isLiveEnemy(e)) world.heroState.target = e.id;
}
