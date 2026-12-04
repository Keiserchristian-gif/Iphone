/**
 * The Dämonenjägerin: the first hero of the action combat (owner's change of 2026-12-04, "like Runenmark").
 * Every hero combat number lives here; src/sim reads them. Pure data, no three.js.
 *
 * Pace: a glaive swing every 0.27 s that cleaves a 149° arc, skills on cooldown only (no resource, no global
 * cooldown), a 6.7 m shadow dash. A crab dies to about 4 swings, the hero survives 10-13 enemy hits.
 */
import type { AbilityId } from '../sim/types';

export const HERO = {
  name: 'Dämonenjägerin',
  maxHp: 240,
  /** Run speed (m/s); no acceleration, the stick deflection scales it. */
  speed: 5.3,
  /** Nav radius (m). */
  radius: 0.4,
  /** Exponential turn rate towards the movement (1/s), and while a swing plays. */
  turnRate: 16,
  turnRateAttacking: 24,
  /** Invulnerable this long after taking a hit (s) ... */
  hurtInvuln: 0.35,
  /** ... and after a respawn. */
  respawnInvuln: 2,
  critChance: 0.05,
  critFactor: 2,
  /** Out of combat (no damage taken or dealt for `regenAfter` s) the hero regains `regenPerSec` of max HP per s. */
  regenAfter: 6,
  regenPerSec: 0.015,
  /** Seelenernte: every kill heals this share of max HP. */
  soulHarvest: 0.03,
  /** Dämonenhaut: damage taken is multiplied by this. */
  damageTaken: 0.88,
} as const;

/** Glevenhieb, the basic attack: held, never needs a target. */
export const BASIC = {
  name: 'Glevenhieb',
  /** Time from one swing to the next while attack is held (s). */
  cadence: 0.27,
  /** The swing's hit lands this long after it starts (s; 55 % of the 0.3 s swing). */
  impact: 0.165,
  /** Full arc in front of the hero that every enemy in reach is hit in (rad; 149°). */
  arc: 2.6,
  /** Reach from the hero's centre (m), plus the enemy's body radius. */
  reach: 1.75,
  /** Auto-aim looks this far (m, plus the enemy's body radius) ... */
  aimRange: 1.75 * 1.9,
  /** ... inside this half angle around the stick (or facing) (rad; ±60°). */
  aimHalfAngle: Math.PI / 3,
  minDamage: 13,
  maxDamage: 17,
  /** How far a hit pushes an enemy (m). */
  knockback: 0.32,
  /** While a swing is this young (s) the hero moves at `swingMove` of her speed. */
  swingWindow: 0.12,
  swingMove: 0.55,
  /** While a swing is this young (s) she keeps facing the swing instead of turning to the stick. */
  facingHold: 0.25,
  /** A swing within cadence + this (s) of the last continues the combo (attack_1 -> 2 -> 3 -> 1). */
  comboWindow: 0.5,
  clips: ['attack_1', 'attack_2', 'attack_3'],
} as const;

interface AbilityBase {
  /** German name shown in the UI (aria label). */
  name: string;
  cooldown: number;
  /** Hero animation clip played at the press. */
  clip: string;
}

export const ABILITIES = {
  dash: {
    name: 'Schattensprung', cooldown: 4, clip: 'dash',
    /** Glide (m) over `duration` (s), smoothstep; never into rock (the nav grid clamps every step). */
    distance: 6.7, duration: 0.4,
    /** Invulnerable this long from the press (s). */
    invuln: 0.55,
    /** Every enemy within this of the hero's path is hit once per dash (m, plus its body radius) ... */
    hitRadius: 1.6,
    /** ... for this many basic hits. */
    damageFactor: 1.5,
    knockback: 0.4,
    /** Without a stick the dash goes to the nearest enemy within this (m), else along the facing. */
    autoAimRange: 7.5,
    /** Ausgewichen: a dash while an enemy within `perfectRadius` (m) is less than `perfectWindow` (s) from
     *  its hit makes the next hit a crit. */
    perfectWindow: 0.4, perfectRadius: 5.4,
  },
  whirl: {
    name: 'Klingenwirbel', cooldown: 8, clip: 'spin',
    duration: 1.1,
    /** Hit times after the press (s). */
    hits: [0.12, 0.38, 0.64, 0.9],
    /** Everything within this (m, plus its body radius) is hit. */
    radius: 3.2,
    /** Per hit: four hits leave a crab at about a third. */
    damageFactor: 0.7,
    knockback: 0.45,
    /** Speed factor while spinning. */
    move: 0.8,
  },
  glaive: {
    name: 'Gleve werfen', cooldown: 7, clip: 'throw_glaive',
    /** The glaive leaves the hand this long after the press (s): the `release` event of throw_glaive, where the
     *  clip hides the right glaive and the game flies its own. */
    release: 0.17,
    /** First target: auto-aim within this (m); without one the glaive flies `range` along the aim and back to nothing. */
    range: 9.6,
    /** Bounces to the nearest enemy not hit yet within this of the last one (m) ... */
    bounceRange: 5.8,
    /** ... hitting at most this many enemies. */
    maxHits: 5,
    speed: 24,
    damageFactor: 1.8,
    /** Damage multiplier per hop. */
    decay: 0.9,
    stun: 1.2,
    knockback: 0.2,
  },
  demon: {
    name: 'Dämonengestalt', cooldown: 25, clip: 'leap_slam',
    /** The form lasts this long (s): +35 % damage and a burning aura. */
    duration: 10, damageBonus: 0.35,
    /** Heals this share of max HP at the press. */
    heal: 0.2,
    /** The leap: the hero stands, invulnerable, for `cast` s; the slam lands at `impact`. */
    cast: 0.8, impact: 0.5,
    slamRadius: 4.1, slamFactor: 3.2, slamStun: 0.6, slamKnockback: 0.9,
    /** Aura: every `auraInterval` s everything within `auraRadius` (m) takes `auraFactor` basic hits. */
    auraRadius: 2.8, auraInterval: 0.5, auraFactor: 0.3,
  },
  potion: {
    name: 'Heiltrank', cooldown: 1, clip: 'drink',
    healFraction: 0.4, /** Potions per run. */ charges: 3,
  },
} as const satisfies Record<AbilityId, AbilityBase & { readonly [extra: string]: unknown }>;

/** Hero one-shot clips and how long the figure shows them (s; presentation only, the sim's timing is in
 *  BASIC / ABILITIES). Lengths of hero_demon_hunter.glb; `spin` repeats over the whole Klingenwirbel. */
export const HERO_CLIP_LENGTH: Readonly<Record<string, number>> = {
  attack_1: 0.4,
  attack_2: 0.4,
  attack_3: 0.43,
  dash: 0.4,
  spin: 1.1,
  throw_glaive: 0.5,
  leap_slam: 0.8,
  drink: 0.8,
  hit: 0.35,
  death: 1.2,
};

/** Short German hints (SimEvent 'hint'). */
export const HINTS = {
  noPotions: 'Keine Tränke mehr',
  fullHealth: 'Gesundheit ist voll',
  perfectDodge: 'Ausgewichen!',
} as const;

/** Seconds from the hero's death to the respawn at HeroSpawn. */
export const RESPAWN_DELAY = 3;
/** A press that cannot fire yet because another action runs is kept this long (s) and fires when it can. */
export const PRESS_BUFFER = 0.4;
