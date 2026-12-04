/**
 * The first boss, the Abgrundkrabbe: a giant abyssal crab (the crab figure at BOSS.scale, darker shell, a
 * stronger fel glow). All boss numbers live here; src/sim/bossAi.ts reads them. Pure data, no three.js.
 *
 * The fight: three telegraphed, uninterruptible attacks chosen by distance and angle (Scherenhieb in front,
 * Panzerstampfer when the hero stands in reach or at its flank, Abgrundwelle when she keeps her distance),
 * from half HP (phase 2) everything 20 % faster and it calls its brood (normal crabs, at most three alive).
 * It never leaves its arena: past BOSS.leashRadius from its spawn it turns back at full HP.
 *
 * Tuning (tests/sim/boss.test.ts, the play-through bot on the sim) is for the demon hunter with Zorn,
 * Zorngleve and two dash charges: the bot, which dodges every telegraph and uses the whole kit, kills it in
 * about 63-90 s (phase 2 at about 40-48 s) and takes 60-370 damage; a hero who stands in front of it and only
 * swings dies in about 15 s with the boss above 80 %. Stuns do nothing to it (ENEMIES.boss.stunTaken 0).
 */
import type { EncounterGroup } from './enemies';

export type BossMove = 'claw' | 'stomp' | 'charge' | 'summon';

export const BOSS = {
  name: 'Abgrundkrabbe',
  /** The crab figure drawn this much larger. */
  scale: 2.6,
  maxHp: 15000,
  /** Walking speed (m/s; the hero runs 7). Phase 2 multiplies it by `phase2Speed`. */
  speed: 2.3,
  /** Nav footprint (m): it fits the wider passages, not the narrow ones (its body overlaps rock a little). */
  radius: 0.9,
  /** Drawn body footprint (m): the hero is kept this + her radius from its centre, her hits reach this further. */
  bodyRadius: 2.4,
  /** Slow turn (rad/s): the flanks and the back are where the hero is safe from the claws. */
  turnRate: 1.7,
  /** The group pulls when the hero comes this close to it (m). */
  aggroRadius: 9,
  /** When the hero is further than this from its spawn (m) for `leashGrace` s (a dodge or a knock out of the
   *  ring does not count), it gives up: full HP, back to the spawn. */
  leashRadius: 16,
  leashGrace: 2,
  /** Walking home after a leash, this much faster than `speed`. */
  returnSpeed: 1.6,
  /** Chasing without getting closer (rock, a passage too narrow for it) it turns to face the hero where it
   *  stands after `stuckTurn` s, and gives up like a leash after `unreachable` s. */
  stuckTurn: 0.5,
  unreachable: 7,
  /** Phase 2 at this share of max HP: wind-ups and rests divided by `phase2Pace` (20 % faster), walking
   *  speed times `phase2Speed`. */
  phase2At: 0.5,
  phase2Pace: 1.2,
  phase2Speed: 1.15,
  /** Same move at most this many times in a row (when another is possible). */
  maxRepeat: 2,
  /** Wind-up starts only when the hero is within this of its facing (rad), for the claw ... */
  clawFacing: 0.5,
  /** ... and for the charge (its line is aimed at her, then locked). */
  chargeFacing: 0.3,
  /** First move this long after the pull (s): time to see it rise. */
  openingDelay: 0.9,

  claw: {
    name: 'Scherenhieb',
    /** Starts when the hero is within this of its centre (m). */
    range: 4.6,
    /** Cone radius from its centre (m) and full angle (rad, 120°). */
    reach: 5.6,
    arc: (120 * Math.PI) / 180,
    windup: 1.0,
    min: 82, max: 100,
    /** After the hit: strike, then the rest before the next move (s). */
    active: 0.25, recovery: 1.0,
    /** The `attack` clip plays at this rate (heavy and slow); its blow meets the end of the wind-up. */
    clipRate: 0.6,
  },
  stomp: {
    name: 'Panzerstampfer',
    /** Circle radius round its centre (m). */
    radius: 4.5,
    /** Used when the hero is within this of its centre (m). */
    range: 4.6,
    windup: 1.2,
    min: 64, max: 80,
    /** Pushes the hero this far out (m). */
    knockback: 3.2,
    active: 0.3, recovery: 1.2,
    /** The `attack` clip, slower, with a hop drawn by the view. */
    clipRate: 0.42,
    /** Hop height at its top (m, view only). */
    hop: 0.9,
  },
  charge: {
    name: 'Abgrundwelle',
    /** Used when the hero is between these distances from its centre (m): from `minRange` it is its
     *  favourite, closer (down to `closeRange`, she stands at its claws) it may rush through her. */
    minRange: 5.2, maxRange: 13, closeRange: 3.0,
    /** Only when it can rush at least this far (m; rock ahead). */
    minTravel: 5,
    /** The telegraph: a strip this long from its centre (m; shortened by rock in the way) and this wide. */
    length: 12,
    width: 2.8,
    windup: 1.1,
    /** It rushes along the strip at this speed (m/s); its centre stops `bodyRadius` short of the strip's end. */
    speed: 22,
    min: 76, max: 96,
    /** A hit throws the hero this far out of its way (m, sideways). */
    knockback: 2.4,
    recovery: 1.4,
    /** The `hit` clip, slowed: a crouch while the strip fills. */
    clipRate: 0.35,
  },
  summon: {
    name: 'Brut rufen',
    windup: 1.0,
    /** Crabs per call: `min`, one more with chance `extraChance` ... */
    min: 2, extraChance: 0.5,
    /** ... never more than `maxAlive` of its brood alive at once (`pool` crabs exist, hidden until called). */
    maxAlive: 3,
    pool: 4,
    /** Next call no sooner than this after the last (s). */
    cooldown: 16,
    /** A dead brood crab can be called again once its body has sunk (s after its death). */
    recycleAfter: 6.5,
    /** They appear this far from its body's edge (m) ... */
    spawnGap: 1.1,
    /** ... and may attack this long after appearing (s). */
    firstSwingDelay: 0.9,
    recovery: 0.8,
    clipRate: 0.3,
  },
  /** Death clip rate (it falls slowly). */
  deathRate: 0.6,
} as const;

/** German hints (SimEvent 'hint'). */
export const BOSS_HINTS = {
  phase2: 'Die Abgrundkrabbe rast – ihre Brut erwacht!',
  leash: 'Die Abgrundkrabbe zieht sich zurück',
  defeated: 'Abgrundkrabbe besiegt!',
} as const;

/**
 * The boss as an encounter group: pass it to World.spawnEncounter with a spawn list in which `spawn` is the
 * index of the boss's spawn (map1's BossSpawn anchor). Its brood (BOSS.summon.pool crabs) is created with
 * it, hidden. The id contains "boss" (the sound reads it).
 */
export function bossGroup(spawn: number, id = 'boss_abgrundkrabbe'): EncounterGroup {
  return { id, aggroRadius: BOSS.aggroRadius, members: [{ kind: 'boss', spawn }] };
}

/** Where `?boss=1` puts the boss in the current grotto (no BossSpawn anchor there yet): the widest floor of the
 *  hall, east of HeroSpawn and 9.5 m from it (one step east and it pulls). */
export const BOSS_GROTTO_TEST_SPAWN = { x: 0, z: -1 } as const;
