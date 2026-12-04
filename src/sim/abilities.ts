import { ABILITIES, GUARDIAN, HINTS } from '../data/guardian';
import type { Vec2 } from './navGrid';
import { TIME_EPS, heal } from './combat';
import { enemiesInRange, selectTarget } from './targeting';
import { TICK, type AbilityId, type Command, type EntityId } from './types';
import type { World } from './world';

/** Below this stick length the stick counts as released. */
const STICK_DEADZONE = 1e-6;

/** Camera-relative stick -> world direction (x, z), with the stick length clamped to 1.
 *  Camera at yaw t sits at (sin t, cos t) looking towards (-sin t, -cos t); right = (cos t, -sin t).
 *  Stick up (z = 1) -> forward; yaw 0 -> -z, yaw pi/2 -> -x. */
export function stickToWorld(move: Vec2, cameraYaw: number): { dir: Vec2; len: number } {
  let sx = move.x, sz = move.z;
  const len = Math.hypot(sx, sz);
  if (!(len >= STICK_DEADZONE)) return { dir: { x: 0, z: 0 }, len: 0 }; // also NaN
  if (len > 1) { sx /= len; sz /= len; }
  const s = Math.sin(cameraYaw), c = Math.cos(cameraYaw);
  return { dir: { x: sx * c - sz * s, z: -sx * s - sz * c }, len: Math.min(len, 1) };
}

function hint(world: World, text: string): void {
  world.events.push({ type: 'hint', text });
}

/**
 * A press of `id` by the hero. Readiness (charges, cooldown, GCD), Wut and target are checked first;
 * when any check fails a hint is emitted and nothing is spent. Otherwise Wut, cooldown and GCD are
 * spent now, the hero animation starts, and hits land at the clip's impact time (resolvePendingHits).
 */
export function pressAbility(world: World, id: AbilityId, cmd: Command): void {
  const h = world.hero;
  if (!h.alive) return;
  const hs = world.heroState;
  const def = ABILITIES[id];
  const now = world.time;

  if (id === 'potion' && hs.potions <= 0) return hint(world, HINTS.noPotions);
  if (now < hs.cooldowns[id] - TIME_EPS || (def.gcd && now < hs.gcdUntil - TIME_EPS)) return hint(world, HINTS.notReady);
  if (hs.rage < def.rage) return hint(world, HINTS.noRage);
  if (id === 'potion' && h.hp >= h.maxHp) return hint(world, HINTS.fullHealth);

  // Target: single-target abilities hit `target`; thunder clap needs any enemy in its radius.
  let target: EntityId | null = null;
  let autoTarget: EntityId | null = null;
  if (id === 'shield_bash' || id === 'shield_throw') {
    target = selectTarget(world, ABILITIES[id].range);
    if (target === null) return hint(world, HINTS.noTarget);
    autoTarget = target;
  } else if (id === 'thunder_clap') {
    const r = ABILITIES.thunder_clap.range;
    if (enemiesInRange(world, r).length === 0) return hint(world, HINTS.noTarget);
    autoTarget = selectTarget(world, r);
  }

  hs.rage -= def.rage;
  hs.cooldowns[id] = now + def.cooldown;
  if (def.gcd) hs.gcdUntil = now + GUARDIAN.gcd;
  // An ability used without a target picks one; that also starts auto-attack.
  if (hs.target === null && autoTarget !== null) hs.target = autoTarget;
  h.anim = { clip: def.clip, startedAt: now };
  world.events.push({ type: 'ability', ability: id, target });

  switch (id) {
    case 'shield_bash':
    case 'shield_throw':
      world.faceTarget = target;
      world.pendingHits.push({ at: now + ABILITIES[id].impact, kind: id, target });
      break;
    case 'thunder_clap':
      world.pendingHits.push({ at: now + ABILITIES.thunder_clap.impact, kind: id, target: null });
      break;
    case 'shield_wall':
      hs.shieldWallUntil = now + ABILITIES.shield_wall.duration;
      break;
    case 'roll': {
      const stick = stickToWorld(cmd.move, cmd.cameraYaw);
      const len = Math.hypot(stick.dir.x, stick.dir.z);
      world.rollDir = len > 0
        ? { x: stick.dir.x / len, z: stick.dir.z / len }
        : { x: Math.sin(h.yaw), z: Math.cos(h.yaw) };
      h.yaw = Math.atan2(world.rollDir.x, world.rollDir.z);
      hs.rollUntil = now + ABILITIES.roll.duration;
      break;
    }
    case 'potion':
      hs.potions -= 1;
      heal(world, h, h.maxHp * ABILITIES.potion.healFraction);
      break;
  }
}

export function isRolling(world: World): boolean {
  return world.time < world.heroState.rollUntil - TIME_EPS;
}

/** One tick of the dodge roll: `distance` over `duration` along world.rollDir, clamped by the NavGrid. */
export function rollStep(world: World): void {
  const h = world.hero;
  const step = (ABILITIES.roll.distance / ABILITIES.roll.duration) * TICK;
  h.pos = world.nav.clampMove(h.pos, { x: h.pos.x + world.rollDir.x * step, z: h.pos.z + world.rollDir.z * step }, h.radius);
}
