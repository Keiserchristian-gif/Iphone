import { ABILITIES, FURY, HINTS, PRESS_BUFFER } from '../data/demonHunter';
import { yawOf } from './angles';
import { gainFury, spendDashCharge, spendFury } from './fury';
import { TIME_EPS, dashMoving, facing, heal, hitEnemy, isCasting, isDashing, isWhirling, rollBasic } from './combat';
import type { Vec2 } from './navGrid';
import { autoAim, enemiesNear } from './targeting';
import { type AbilityId, type Command } from './types';
import type { World } from './world';

/** Below this stick length the stick counts as released. */
const STICK_DEADZONE = 1e-6;

/** Screen-relative stick -> world direction (x, z), with the stick length clamped to 1.
 *  Camera at yaw t sits at (sin t, cos t) looking towards (-sin t, -cos t); right = (cos t, -sin t).
 *  Stick up (z = 1) -> away from the camera; yaw 0 -> -z, yaw pi/2 -> -x. */
export function stickToWorld(move: Vec2, cameraYaw: number): { dir: Vec2; len: number } {
  let sx = move.x, sz = move.z;
  const len = Math.hypot(sx, sz);
  if (!(len >= STICK_DEADZONE)) return { dir: { x: 0, z: 0 }, len: 0 }; // also NaN
  if (len > 1) { sx /= len; sz /= len; }
  const s = Math.sin(cameraYaw), c = Math.cos(cameraYaw);
  return { dir: { x: sx * c - sz * s, z: -sx * s - sz * c }, len: Math.min(len, 1) };
}

/** The stick as a unit world direction, or null when it is released. */
export function stickDirection(cmd: Command): Vec2 | null {
  const { dir, len } = stickToWorld(cmd.move, cmd.cameraYaw);
  if (len === 0) return null;
  const l = Math.hypot(dir.x, dir.z);
  return { x: dir.x / l, z: dir.z / l };
}

function hint(world: World, text: string): void {
  world.events.push({ type: 'hint', text });
}

/** Another action is running that `id` has to wait for. The potion never waits; the dash only for itself
 *  (to its very last step: a second dash chained onto the first must not cut its glide short) and the leap
 *  (it cuts a whirl short). */
function blocked(world: World, id: AbilityId): boolean {
  if (id === 'potion') return false;
  if (isDashing(world) || isCasting(world)) return true;
  if (id === 'dash') return dashMoving(world);
  return isWhirling(world);
}

/**
 * A press of `id`. No global cooldown: only the ability's own cooldown (for Schattensprung its charges, for the
 * Zorngleve its Zorn cost) and, for a moment, a running action stand in the way. A press during an action is
 * kept for PRESS_BUFFER s and fires as soon as the action ends; a press on cooldown does nothing (the button
 * shows the sweep). Skills never need a target: they aim at the nearest enemy along the stick or facing, or
 * fire along it.
 */
export function pressAbility(world: World, id: AbilityId, cmd: Command): void {
  const h = world.hero;
  if (!h.alive) return;
  const hs = world.heroState;
  const now = world.time;
  if (now < hs.cooldowns[id] - TIME_EPS) return;
  if (id === 'potion') {
    if (hs.potions <= 0) return hint(world, HINTS.noPotions);
    if (h.hp >= h.maxHp) return hint(world, HINTS.fullHealth);
  }
  if (id === 'dash' && hs.dashCharges <= 0) return;
  if (id === 'glaive' && hs.fury < ABILITIES.glaive.cost - TIME_EPS) return hint(world, HINTS.noFury);
  if (blocked(world, id)) {
    hs.buffered = id;
    hs.bufferedUntil = now + PRESS_BUFFER;
    return;
  }
  if (hs.buffered === id) hs.buffered = null;

  if (id === 'dash') spendDashCharge(world);
  else hs.cooldowns[id] = now + ABILITIES[id].cooldown;
  if (id === 'glaive') spendFury(hs, ABILITIES.glaive.cost);
  world.events.push({ type: 'ability', ability: id });
  const stick = stickDirection(cmd);
  const aim = stick ?? facing(h.yaw);
  if (id !== 'potion') h.anim = { clip: ABILITIES[id].clip, startedAt: now };

  switch (id) {
    case 'dash': {
      const d = ABILITIES.dash;
      let dir = stick;
      if (!dir) {
        const t = autoAim(world, h.pos, aim, d.autoAimRange, Math.PI, true);
        const dx = t ? t.pos.x - h.pos.x : 0, dz = t ? t.pos.z - h.pos.z : 0;
        const l = Math.hypot(dx, dz);
        dir = l > 1e-6 ? { x: dx / l, z: dz / l } : aim;
      }
      // Ausgewichen: an enemy blow about to land nearby
      const close = world.enemies.some((e) => e.entity.alive && e.hitAt !== null && e.hitAt - now < d.perfectWindow + TIME_EPS
        && Math.hypot(e.entity.pos.x - h.pos.x, e.entity.pos.z - h.pos.z) <= d.perfectRadius);
      if (close) {
        hs.nextCrit = true;
        hint(world, HINTS.perfectDodge);
      }
      hs.whirlUntil = 0; // the dash cuts a whirl short
      world.pendingHits = world.pendingHits.filter((p) => p.kind !== 'basic');
      hs.dashFrom = { x: h.pos.x, z: h.pos.z };
      hs.dashDir = dir;
      hs.dashStartedAt = now;
      hs.dashUntil = now + d.duration;
      hs.dashHit = [];
      hs.invulnUntil = Math.max(hs.invulnUntil, now + d.invuln);
      h.yaw = yawOf(dir.x, dir.z);
      return;
    }
    case 'whirl':
      hs.whirlStartedAt = now;
      hs.whirlUntil = now + ABILITIES.whirl.duration;
      hs.whirlHits = 0;
      return;
    case 'glaive': {
      const g = ABILITIES.glaive;
      const t = autoAim(world, h.pos, aim, g.range, Math.PI / 3, stick === null);
      const dir = t ? (() => {
        const dx = t.pos.x - h.pos.x, dz = t.pos.z - h.pos.z, l = Math.hypot(dx, dz);
        return l > 1e-6 ? { x: dx / l, z: dz / l } : aim;
      })() : aim;
      h.yaw = yawOf(dir.x, dir.z);
      world.pendingHits.push({ at: now + g.release, kind: 'glaive', yaw: h.yaw, dir, target: t?.id ?? null });
      hs.nextSwingAt = Math.max(hs.nextSwingAt, now + g.release + 0.05);
      return;
    }
    case 'demon': {
      const d = ABILITIES.demon;
      hs.demonUntil = now + d.duration;
      hs.auraAt = now + d.cast;
      hs.castUntil = now + d.cast;
      hs.invulnUntil = Math.max(hs.invulnUntil, now + d.cast);
      world.pendingHits.push({ at: now + d.impact, kind: 'slam', yaw: h.yaw, dir: aim, target: null });
      heal(world, h, h.maxHp * d.heal);
      gainFury(hs, FURY.max);
      hs.lastCombatAt = now; // the form is a fight: the Zorn it gave does not drain at once
      return;
    }
    case 'potion':
      hs.potions -= 1;
      heal(world, h, h.maxHp * ABILITIES.potion.healFraction);
      if (h.anim.clip.startsWith('attack') || h.anim.clip === 'idle' || h.anim.clip === 'hit') h.anim = { clip: ABILITIES.potion.clip, startedAt: now };
      return;
  }
}

/** Fires a buffered press once its action has ended (or drops it once it has waited too long). */
export function pressBuffered(world: World, cmd: Command): void {
  const hs = world.heroState;
  if (hs.buffered === null) return;
  if (world.time > hs.bufferedUntil + TIME_EPS) { hs.buffered = null; return; }
  if (blocked(world, hs.buffered)) return;
  const id = hs.buffered;
  hs.buffered = null;
  pressAbility(world, id, cmd);
}

const smoothstep = (t: number) => (t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t));

/** One tick of Schattensprung: the glide eases along the dash direction, clamped by the nav grid (so it slides
 *  along rock and never ends in it); every enemy near the path is hit once. */
export function dashStep(world: World): void {
  const h = world.hero;
  const hs = world.heroState;
  const d = ABILITIES.dash;
  const s = smoothstep((world.time - hs.dashStartedAt) / d.duration) * d.distance;
  const want = { x: hs.dashFrom.x + hs.dashDir.x * s, z: hs.dashFrom.z + hs.dashDir.z * s };
  // only the remaining stretch along the dash: sliding along a wall must not pull the hero back
  const along = (want.x - h.pos.x) * hs.dashDir.x + (want.z - h.pos.z) * hs.dashDir.z;
  if (along > 0) h.pos = world.nav.clampMove(h.pos, { x: h.pos.x + hs.dashDir.x * along, z: h.pos.z + hs.dashDir.z * along }, h.radius);
  for (const e of enemiesNear(world, h.pos, d.hitRadius)) {
    if (hs.dashHit.includes(e.id)) continue;
    hs.dashHit.push(e.id);
    hitEnemy(world, e, rollBasic(world) * d.damageFactor, { kind: 'dash', knockback: d.knockback });
  }
}

