/**
 * The play-through bot. `botBrain` is the player: one command per sim tick from the world's state. It is
 * self-contained (no imports at run time, nothing from outside the function) so that `installBot` can send
 * its source into the page; the unit tests (tests/sim/respawn.test.ts) run the same brain on the sim alone.
 *
 * It plays the Dämonenjägerin the way the action combat is meant to be played: groups one at a time, attack
 * held in melee, out of every red telegraph cone before it fires (Schattensprung when ready, else a sidestep),
 * Klingenwirbel among two or more, the Zorngleve whenever there is Zorn for it, Dämonengestalt in a crowd or when hurt, a
 * potion below 45 % HP, and a breather between groups. Results land in `window.__bot`.
 */
import type { AbilityId, Command } from '../../../src/sim/types';
import type { World } from '../../../src/sim/world';

export interface BotResult {
  /** Sim time of the `cleared` event, null before it. */
  clearedAt: number | null;
  deaths: number;
  potionsUsed: number;
  dashes: number;
  minHp: number;
  /** Sim seconds the bot has played. */
  time: number;
}

/** What the brain keeps between ticks. */
export interface BotMemory {
  /** A sidestep in progress: world direction and until when. */
  dodge: { x: number; z: number; until: number } | null;
}

export const newBotMemory = (): BotMemory => ({ dodge: null });

declare global {
  interface Window {
    __bot?: BotResult;
  }
}

export function botBrain(w: World, mem: BotMemory): Command {
  const hero = w.hero;
  const hs = w.heroState;
  const now = w.time;
  const cmd: Command = { move: { x: 0, z: 0 }, cameraYaw: 0, attack: false, ability: null };
  if (!hero.alive) {
    mem.dodge = null;
    return cmd;
  }
  // cameraYaw 0: world direction (x, z) = stick (x, -z)
  const steer = (x: number, z: number) => {
    const l = Math.hypot(x, z);
    if (l > 1e-6) cmd.move = { x: x / l, z: -z / l };
  };
  const ready = (id: AbilityId) => now >= hs.cooldowns[id] - 1e-6;
  const live = w.enemies.filter((e) => e.entity.alive);
  if (!live.length) return cmd;
  const gap = (e: (typeof live)[number]) => Math.hypot(e.entity.pos.x - hero.pos.x, e.entity.pos.z - hero.pos.z);
  const engaged = live.filter((e) => e.group.aggroed).sort((a, b) => gap(a) - gap(b));
  const hpFrac = hero.hp / hero.maxHp;

  // 1. Telegraphs about to fire with the hero inside: get out.
  const wrap = (a: number) => Math.atan2(Math.sin(a), Math.cos(a));
  // The boss's telegraphs (cone, circle, strip; the strip also while it rushes along it): out of the shape,
  // the shortest way, with Schattensprung when ready.
  let bx = 0, bz = 0;
  for (const e of engaged) {
    const t = e.boss?.tele;
    if (!t || (e.hitAt === null ? !e.boss!.charge : e.hitAt - now > 0.55)) continue;
    const dx = hero.pos.x - t.x, dz = hero.pos.z - t.z;
    const d = Math.hypot(dx, dz);
    const m = hero.radius + 0.5;
    if (t.shape === 'circle') {
      if (d > t.reach + m) continue;
      bx += d > 1e-6 ? dx / d : Math.sin(t.yaw + Math.PI / 2);
      bz += d > 1e-6 ? dz / d : Math.cos(t.yaw + Math.PI / 2);
    } else if (t.shape === 'line') {
      const fx = Math.sin(t.yaw), fz = Math.cos(t.yaw);
      const along = dx * fx + dz * fz, across = dx * fz - dz * fx;
      if (along < -m || along > t.reach + m || Math.abs(across) > t.width / 2 + m) continue;
      const s = across >= 0 ? 1 : -1;
      bx += fz * s;
      bz += -fx * s;
    } else {
      if (d > t.reach + m || (d > 0.5 && Math.abs(wrap(Math.atan2(dx, dz) - t.yaw)) > t.arc / 2 + 0.35)) continue;
      // sideways out of the cone, towards its back: past its flank
      const sx = Math.cos(t.yaw), sz = -Math.sin(t.yaw);
      const s = sx * dx + sz * dz >= 0 ? 1 : -1;
      bx += sx * s - Math.sin(t.yaw) * 0.6;
      bz += sz * s - Math.cos(t.yaw) * 0.6;
    }
  }
  if ((bx !== 0 || bz !== 0) && now >= hs.invulnUntil - 0.05) {
    const l = Math.hypot(bx, bz);
    let dx = bx / l, dz = bz / l;
    if (!w.nav.canStand({ x: hero.pos.x + dx * 2.5, z: hero.pos.z + dz * 2.5 }, hero.radius)) {
      // rock that way: turn the escape by 90° to whichever side is open
      const ax = -dz, az = dx;
      const open = w.nav.canStand({ x: hero.pos.x + ax * 2.5, z: hero.pos.z + az * 2.5 }, hero.radius) ? 1 : -1;
      dx = (dx + ax * open * 1.5) / 1.8;
      dz = (dz + az * open * 1.5) / 1.8;
    }
    if (ready('dash')) cmd.ability = 'dash';
    else mem.dodge = { x: dx, z: dz, until: now + 0.3 };
    steer(dx, dz);
    return cmd;
  }
  const threats = engaged.filter((e) => {
    if (e.boss || e.hitAt === null || e.hitAt - now > 0.5) return false;
    const dx = hero.pos.x - e.entity.pos.x, dz = hero.pos.z - e.entity.pos.z;
    const d = Math.hypot(dx, dz);
    if (d > e.def.attack.reach + hero.radius + 0.4) return false;
    return d < 0.5 || Math.abs(wrap(Math.atan2(dx, dz) - e.attackYaw)) <= e.def.attack.arc / 2 + 0.45;
  });
  if (threats.length && now >= hs.invulnUntil - 0.05) {
    // away from the threats' centre, turned a little sideways so the dash leaves the cone, not runs along it
    let ax = 0, az = 0;
    for (const t of threats) {
      ax += hero.pos.x - t.entity.pos.x;
      az += hero.pos.z - t.entity.pos.z;
    }
    const t0 = threats[0];
    const side = { x: Math.cos(t0.attackYaw), z: -Math.sin(t0.attackYaw) };
    const s = side.x * ax + side.z * az >= 0 ? 1 : -1;
    let dx = ax + side.x * s * 2, dz = az + side.z * s * 2;
    // do not dodge into rock: try the other side when this way is blocked
    const probe = (x: number, z: number) => w.nav.canStand({ x: hero.pos.x + x * 2.5, z: hero.pos.z + z * 2.5 }, hero.radius);
    let l = Math.hypot(dx, dz) || 1;
    if (!probe(dx / l, dz / l)) {
      dx = ax - side.x * s * 2;
      dz = az - side.z * s * 2;
      l = Math.hypot(dx, dz) || 1;
    }
    if (ready('dash')) cmd.ability = 'dash';
    else mem.dodge = { x: dx / l, z: dz / l, until: now + 0.3 };
    steer(dx, dz);
    return cmd;
  }
  if (mem.dodge && now < mem.dodge.until) {
    steer(mem.dodge.x, mem.dodge.z);
    cmd.attack = true;
    return cmd;
  }
  mem.dodge = null;

  // 2. Fighting.
  if (engaged.length) {
    const near = engaged[0];
    const d = gap(near);
    const within = (r: number) => engaged.filter((e) => gap(e) <= r + e.def.bodyRadius).length;
    if (hs.potions > 0 && ready('potion') && hpFrac < 0.45) cmd.ability = 'potion';
    else if (ready('demon') && (within(3.5) >= 3 || (hpFrac < 0.5 && within(3.5) >= 1))) cmd.ability = 'demon';
    else if (ready('whirl') && within(2.8) >= 2) cmd.ability = 'whirl';
    // 40 = ABILITIES.glaive.cost (the brain is sent into the page as source: no imports)
    else if (ready('glaive') && hs.fury >= 40 && d < 9) cmd.ability = 'glaive';
    // close in to swing range, attack held all the while
    const stand = 1.2 + near.def.bodyRadius;
    if (d > stand) steer(near.entity.pos.x - hero.pos.x, near.entity.pos.z - hero.pos.z);
    cmd.attack = d <= 3.3 + near.def.bodyRadius;
    return cmd;
  }

  // 3. Between groups: catch breath (regeneration), then walk to the next group with a live member.
  if (hpFrac < 0.75 && now - hs.lastCombatAt < 40) return cmd;
  const next = w.groups.find((g) => g.members.some((m) => m.entity.alive))!;
  const target = next.members.filter((m) => m.entity.alive).sort((a, b) => gap(a) - gap(b))[0];
  steer(target.entity.pos.x - hero.pos.x, target.entity.pos.z - hero.pos.z);
  return cmd;
}

/** Runs in the page: `brainSource` is `botBrain.toString()`. */
export function installBot(brainSource: string): void {
  const brain = new Function(`return (${brainSource})`)() as typeof botBrain;
  const dbg = window.__gameDebug!;
  const world = dbg.game.world;
  const res: BotResult = { clearedAt: null, deaths: 0, potionsUsed: 0, dashes: 0, minHp: world.hero.hp, time: 0 };
  window.__bot = res;
  const mem: BotMemory = { dodge: null };
  let lastPotions = world.heroState.potions;
  dbg.bot((w) => {
    res.time = w.time;
    for (const ev of w.events) {
      if (ev.type === 'cleared' && res.clearedAt === null) res.clearedAt = w.time;
      if (ev.type === 'heroDeath') res.deaths++;
      if (ev.type === 'ability' && ev.ability === 'dash') res.dashes++;
    }
    if (w.heroState.potions < lastPotions) res.potionsUsed += lastPotions - w.heroState.potions;
    lastPotions = w.heroState.potions;
    res.minHp = Math.min(res.minHp, w.hero.hp);
    return brain(w, mem);
  });
}
