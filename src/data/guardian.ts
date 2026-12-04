/**
 * The Wächter's kit: builder's start values (spec 11). All combat numbers live here; src/sim reads them.
 * Pure data, no three.js.
 */
import type { AbilityId } from '../sim/types';

export const GUARDIAN = {
  maxHp: 240,
  rageMax: 100,
  /** Global cooldown started by GCD abilities (s). */
  gcd: 1.0,
  /** Chance that a hit on the hero is blocked; a blocked hit is multiplied by `blockFactor`. */
  blockChance: 0.2,
  blockFactor: 0.5,
  /** Wut gained per point of damage taken (+1 per 5). */
  ragePerDamageTaken: 1 / 5,
  /** Wut lost per second once out of combat. */
  rageDecayPerSec: 3,
  /** Seconds without dealing or taking damage before Wut decays. */
  outOfCombatAfter: 4,
} as const;

export const AUTO_ATTACK = {
  /** Time from one swing start to the next (s). */
  swing: 2.0,
  range: 2.5,
  /** Damage lands this long after the swing starts (attack clip impact, Task 3). */
  impact: 0.35,
  minDamage: 12,
  maxDamage: 16,
  rageOnHit: 8,
  clip: 'attack',
} as const;

interface AbilityBase {
  /** German name shown in the UI. */
  name: string;
  rage: number;
  cooldown: number;
  /** Starts and respects the global cooldown. */
  gcd: boolean;
  /** Hero animation clip played at the press. */
  clip: string;
}

export const ABILITIES = {
  shield_bash: {
    name: 'Schildschlag', rage: 15, cooldown: 6, gcd: true, clip: 'shield_bash',
    range: 2.5, impact: 0.25, damage: 30,
  },
  thunder_clap: {
    name: 'Donnerhieb', rage: 20, cooldown: 8, gcd: true, clip: 'thunder_clap',
    /** Radius around the hero. */
    range: 5, impact: 0.45, damage: 18,
  },
  shield_throw: {
    name: 'Schildwurf', rage: 10, cooldown: 10, gcd: true, clip: 'shield_throw',
    /** `impact` is the clip's release time. */
    range: 20, impact: 0.3, damage: 20, projectileSpeed: 20,
  },
  shield_wall: {
    name: 'Schildwall', rage: 0, cooldown: 60, gcd: false, clip: 'shield_wall',
    duration: 8, /** −60 % damage taken. */ damageTakenFactor: 0.4,
  },
  roll: {
    name: 'Ausweichrolle', rage: 0, cooldown: 6, gcd: false, clip: 'roll',
    duration: 0.5, distance: 6,
  },
  potion: {
    name: 'Heiltrank', rage: 0, cooldown: 30, gcd: false, clip: 'drink',
    healFraction: 0.4, /** Potions per run. */ charges: 3,
  },
} as const satisfies Record<AbilityId, AbilityBase & { readonly [extra: string]: number | string | boolean }>;

/** Hero one-shot clip lengths (s), from tools/blender/build_guardian.py (Task 3). An auto-attack swing
 *  does not replace one of the other one-shots while it is still playing. */
export const HERO_CLIP_LENGTH: Readonly<Record<string, number>> = {
  attack: 0.8,
  shield_bash: 0.6,
  thunder_clap: 0.9,
  shield_throw: 0.7,
  shield_wall: 0.6,
  roll: 0.5,
  drink: 0.8,
};

/** Short German hints (SimEvent 'hint'). */
export const HINTS = {
  notReady: 'Noch nicht bereit',
  noTarget: 'Kein Ziel in Reichweite',
  noRage: 'Nicht genug Wut',
  noPotions: 'Keine Tränke mehr',
  fullHealth: 'Gesundheit ist voll',
} as const;

/** Seconds from the hero's death to the respawn at HeroSpawn. */
export const RESPAWN_DELAY = 3;

/** Front cone for automatic target selection: 120° in total. */
export const TARGET_CONE_HALF_ANGLE = Math.PI / 3;
