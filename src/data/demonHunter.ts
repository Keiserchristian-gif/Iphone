/**
 * The Dämonenjägerin: the first hero of the action combat (owner's change of 2026-12-04, "like Runenmark";
 * second change the same day: "very fast, a lot of damage").
 * Every hero combat number lives here; src/sim reads them. Pure data, no three.js.
 *
 * Pace: she runs 7 m/s and barely slows while swinging. A glaive swing every 0.27 s cleaves a 149° arc and
 * builds Zorn; the Zorngleve spends it. Two Schattensprung charges carry her 7.5 m each and cut through
 * everything on the way. A crab dies to 2 swings (4 before), a thug to 4 (8 before); more than a fifth of all
 * hits are crits for 2.4x. She survives 21-28 enemy hits (10-13 before), because the packs are meant to be big.
 */
import type { AbilityId } from '../sim/types';

export const HERO = {
  name: 'Dämonenjägerin',
  /** 420 (was 240): with Dämonenhaut a crab needs ~28 hits, a thug ~21. A pack can land at most one hit per
   *  `hurtInvuln`, so standing still in a crowd still kills her in about 10 s. */
  maxHp: 420,
  /** Run speed (m/s; was 5.3): about three times as fast as the enemies. No acceleration, the stick deflection scales it. */
  speed: 7,
  /** The speed (m/s) the run clip was animated for: above it the clip plays faster so her feet do not slide. */
  runClipSpeed: 5.3,
  /** Nav radius (m). */
  radius: 0.4,
  /** Exponential turn rate towards the movement (1/s), and while a swing plays. */
  turnRate: 16,
  turnRateAttacking: 24,
  /** Invulnerable this long after taking a hit (s) ... */
  hurtInvuln: 0.35,
  /** ... and after a respawn. */
  respawnInvuln: 2,
  /** More than every fifth hit is a crit (was every twentieth) ... */
  critChance: 0.22,
  /** ... for 2.4 times the damage (was 2). */
  critFactor: 2.4,
  /** Out of combat (no damage taken or dealt for `regenAfter` s) the hero regains `regenPerSec` of max HP per s:
   *  after 4 s, 3 % per second, so the breather between two packs is short. */
  regenAfter: 4,
  regenPerSec: 0.03,
  /** Seelenernte: every kill heals this share of max HP (15 HP): killing fast is how she stays alive in a pack. */
  soulHarvest: 0.035,
  /** Dämonenhaut: damage taken is multiplied by this (a fifth less). */
  damageTaken: 0.8,
} as const;

/**
 * Zorn, her resource: built by fighting, spent on the Zorngleve (ABILITIES.glaive.cost). It starts empty.
 * Holding the attack in melee fills the 40 a throw costs in under 2 s (1 s in a crowd): hit, hit, hit, throw.
 */
export const FURY = {
  name: 'Zorn',
  max: 100,
  /** A Glevenhieb that hits at least one enemy gives this much ... */
  perSwing: 6,
  /** ... plus this for every further enemy the same swing cleaves, for at most `extraTargets` of them (so 6-12 a swing). */
  perExtraTarget: 2,
  extraTargets: 3,
  /** Every enemy a Schattensprung cuts through. */
  perDashHit: 4,
  /** Every hit she takes. */
  perHitTaken: 3,
  /** In Dämonengestalt everything above is multiplied by this. */
  demonGain: 1.5,
  /** Out of combat (nothing dealt or taken for `decayAfter` s) it drains by `decayPerSec` a second. */
  decayAfter: 5,
  decayPerSec: 10,
} as const;

/** Glevenhieb, the basic attack: held, never needs a target. Builds Zorn. */
export const BASIC = {
  name: 'Glevenhieb',
  /** Time from one swing to the next while attack is held (s). */
  cadence: 0.27,
  /** The swing's hit lands this long after it starts (s; 55 % of the 0.3 s swing). */
  impact: 0.165,
  /** Full arc in front of the hero that every enemy in reach is hit in (rad; 149°). */
  arc: 2.6,
  /** Reach from the hero's centre (m; was 1.75), plus the enemy's body radius. */
  reach: 2,
  /** Auto-aim looks this far (m, plus the enemy's body radius) ... */
  aimRange: 2 * 1.9,
  /** ... inside this half angle around the stick (or facing) (rad; ±60°). */
  aimHalfAngle: Math.PI / 3,
  /** 26-34 a hit (was 13-17): a crab (60 HP) falls to two swings, a thug (110 HP) to four. Every skill's damage
   *  is a multiple of this roll, so doubling it doubled everything. */
  minDamage: 26,
  maxDamage: 34,
  /** How far a hit pushes an enemy (m). */
  knockback: 0.32,
  /** While a swing is this young (s) the hero moves at `swingMove` of her speed: 85 % (was 55 %), she fights on the run. */
  swingWindow: 0.12,
  swingMove: 0.85,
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
    /** `cooldown` is the time one charge takes to come back (s; before: a single dash every 4 s). */
    name: 'Schattensprung', cooldown: 3, clip: 'dash',
    /** She holds up to this many dashes; they recharge one after the other. */
    charges: 2,
    /** Glide (m; was 6.7) over `duration` (s), smoothstep; never into rock (the nav grid clamps every step). */
    distance: 7.5, duration: 0.4,
    /** Invulnerable this long from the press (s). */
    invuln: 0.55,
    /** Every enemy within this of the hero's path is hit once per dash (m, plus its body radius) ... */
    hitRadius: 1.8,
    /** ... for this many basic hits (60 on average: a dash through a line of crabs kills them). */
    damageFactor: 2,
    knockback: 0.4,
    /** Without a stick the dash goes to the nearest enemy within this (m), else along the facing. */
    autoAimRange: 8,
    /** Ausgewichen: a dash while an enemy within `perfectRadius` (m) is less than `perfectWindow` (s) from
     *  its hit makes the next hit a crit. */
    perfectWindow: 0.4, perfectRadius: 5.4,
  },
  whirl: {
    /** Every 6 s (was 8). */
    name: 'Klingenwirbel', cooldown: 6, clip: 'spin',
    duration: 1.1,
    /** Hit times after the press (s). */
    hits: [0.12, 0.38, 0.64, 0.9],
    /** Everything within this (m, plus its body radius) is hit. */
    radius: 3.4,
    /** Per hit (18 on average, 72 for the four): the last hit kills a crab, a crit sooner; a thug keeps a third.
     *  Before, the four hits left a crab at a third. */
    damageFactor: 0.6,
    knockback: 0.45,
    /** Speed factor while spinning: none lost, she whirls through a pack at full run. */
    move: 1,
  },
  glaive: {
    /** The Zorn spender. `cooldown` only keeps two throws apart; what limits it is the cost. */
    name: 'Zorngleve', cooldown: 0.8, clip: 'throw_glaive',
    /** Zorn a throw costs: a full bar is two throws and a half. */
    cost: 40,
    /** The glaive leaves the hand this long after the press (s): the `release` event of throw_glaive, where the
     *  clip hides the right glaive and the game flies its own. */
    release: 0.17,
    /** First target: auto-aim within this (m); without one the glaive flies `range` along the aim and back to nothing. */
    range: 10,
    /** Bounces to the nearest enemy not hit yet within this of the last one (m) ... */
    bounceRange: 6.5,
    /** ... hitting at most this many enemies. */
    maxHits: 6,
    speed: 28,
    /** Three basic hits (90 on average): the first enemy it reaches is usually dead ... */
    damageFactor: 3,
    /** ... and every hop keeps 90 % of the last (the sixth enemy still takes 53). */
    decay: 0.9,
    /** Short (was 1.2 s), because it can be thrown again and again. */
    stun: 0.6,
    knockback: 0.25,
  },
  demon: {
    /** The big cooldown: 12 s of the form every 35 s. */
    name: 'Dämonengestalt', cooldown: 35, clip: 'leap_slam',
    /** The form lasts this long (s). In it: +60 % damage (was +35 %), ... */
    duration: 12, damageBonus: 0.6,
    /** ... a quarter faster on her feet (8.75 m/s), swings come a fifth sooner (every 0.216 s), ... */
    speedBonus: 0.25, cadenceFactor: 0.8,
    /** ... Glevenhieb reaches and Klingenwirbel spins 30 % further, and Zorn builds half again as fast (FURY.demonGain). */
    areaBonus: 0.3,
    /** Heals this share of max HP at the press, and fills the Zorn bar. */
    heal: 0.25,
    /** The leap: the hero stands, invulnerable, for `cast` s; the slam lands at `impact`. */
    cast: 0.8, impact: 0.5,
    /** The slam: 4.5 basic hits (with the form's bonus 216 on average) on everything within 5.2 m, stunned for 1 s. */
    slamRadius: 5.2, slamFactor: 4.5, slamStun: 1, slamKnockback: 0.9,
    /** Aura: every `auraInterval` s everything within `auraRadius` (m) takes `auraFactor` basic hits
     *  (19 with the bonus: a crab that stays next to her burns down in under 2 s). */
    auraRadius: 3.6, auraInterval: 0.5, auraFactor: 0.4,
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
  noFury: 'Nicht genug Zorn',
} as const;

/** Seconds from the hero's death to the respawn at HeroSpawn. */
export const RESPAWN_DELAY = 3;
/** A press that cannot fire yet because another action runs is kept this long (s) and fires when it can. */
export const PRESS_BUFFER = 0.4;
