import { ABILITIES, FURY } from '../data/demonHunter';
import { TICK, type HeroState } from './types';
import type { World } from './world';

/** Slack for comparisons against sim times accumulated from TICK steps (s). */
const EPS = 1e-6;

/** The part of a fresh HeroState this file owns: no Zorn, every Schattensprung charge. */
export const newHeroResources = (): Pick<HeroState, 'fury' | 'dashCharges' | 'dashRechargeAt'> => ({
  fury: 0,
  dashCharges: ABILITIES.dash.charges,
  dashRechargeAt: 0,
});

/** Zorn a Glevenhieb gives that hit `count` enemies. */
export function furyForSwing(count: number): number {
  if (count <= 0) return 0;
  return FURY.perSwing + FURY.perExtraTarget * Math.min(count - 1, FURY.extraTargets);
}

export function gainFury(hs: HeroState, amount: number): void {
  hs.fury = Math.min(FURY.max, Math.max(0, hs.fury + amount));
}

/** Takes `cost` Zorn if there is that much; false (and nothing taken) otherwise. */
export function spendFury(hs: HeroState, cost: number): boolean {
  if (hs.fury < cost - EPS) return false;
  hs.fury = Math.max(0, hs.fury - cost);
  return true;
}

/** Takes one Schattensprung charge and starts the recharge if none runs. `cooldowns.dash` is 0 while a
 *  charge is left, else the time the next one arrives (what the button's sweep shows). */
export function spendDashCharge(world: World): void {
  const hs = world.heroState;
  hs.dashCharges -= 1;
  if (hs.dashRechargeAt === 0) hs.dashRechargeAt = world.time + ABILITIES.dash.cooldown;
  hs.cooldowns.dash = hs.dashCharges > 0 ? 0 : hs.dashRechargeAt;
}

/**
 * Once per tick, after the tick's hits: Schattensprung charges come back one after the other, and Zorn is
 * built from what the tick's events say happened (a swing that hit, enemies a dash cut through, a hit taken;
 * half again as much in Dämonengestalt) or, out of combat, drains.
 */
export function updateHeroResources(world: World): void {
  const h = world.hero;
  const hs = world.heroState;
  if (!h.alive) return;
  const now = world.time;

  if (hs.dashRechargeAt > 0 && now >= hs.dashRechargeAt - EPS) {
    hs.dashCharges = Math.min(ABILITIES.dash.charges, hs.dashCharges + 1);
    hs.dashRechargeAt = hs.dashCharges < ABILITIES.dash.charges ? hs.dashRechargeAt + ABILITIES.dash.cooldown : 0;
    hs.cooldowns.dash = 0;
  }

  let gain = 0;
  for (const ev of world.events) {
    if (ev.type === 'swingHit') gain += furyForSwing(ev.count);
    else if (ev.type === 'damage' && ev.amount > 0) {
      if (ev.target === h.id) gain += FURY.perHitTaken;
      else if (ev.source === h.id && ev.kind === 'dash') gain += FURY.perDashHit;
    }
  }
  if (gain > 0) gainFury(hs, gain * (now < hs.demonUntil - EPS ? FURY.demonGain : 1));
  else if (hs.fury > 0 && now - hs.lastCombatAt >= FURY.decayAfter - EPS) gainFury(hs, -FURY.decayPerSec * TICK);
}
