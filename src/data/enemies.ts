/**
 * Enemy kinds and the encounter-group shape (Task 6). All enemy combat and AI numbers live here;
 * src/sim/enemyAi.ts reads them. Pure data, no three.js.
 */

import { BOSS } from './boss';

export type EnemyKind = 'crab' | 'thug' | 'boss';

export interface EnemyDef {
  kind: EnemyKind;
  /** German name shown in the HUD. */
  name: string;
  maxHp: number;
  /** Chase speed (m/s): well below the hero's 5.3, so she can always reposition. */
  speed: number;
  /** Nav footprint (m): pathing, wall clamping and spawn fitting. */
  radius: number;
  /** Drawn body footprint (m, measured from the model's rest pose): enemies keep this far from each
   *  other (sum of both) and this + the hero's radius from the hero, so figures do not overlap. Hero hits
   *  reach this much further for the enemy. */
  bodyRadius: number;
  attack: {
    /** Damage per hit, rolled uniformly as an integer in [min, max]. */
    min: number;
    max: number;
    /** A chasing enemy closes in to this centre-to-centre distance (m) and starts its wind-up there. */
    range: number;
    /** The telegraph: a cone of this radius (m, from the enemy's centre) ... */
    reach: number;
    /** ... and this full angle (rad) along the facing locked at the wind-up's start. The hero is hit when
     *  her disc touches it at the end of the wind-up. */
    arc: number;
    /** Wind-up (s): the cone fills, then the hit lands. */
    windup: number;
    /** The strike after the hit (s), then `recovery` (s) before the next wind-up may start. */
    active: number;
    recovery: number;
  };
  /** A hero hit cancels a wind-up with this chance (40 % for normal enemies) ... */
  interruptChance: number;
  /** ... and pushes the enemy this share of the hit's knockback. */
  knockbackTaken: number;
  /** Stuns from hero hits last this share of their time (default 1; 0: immune, a wind-up goes on). */
  stunTaken?: number;
  /** Turn rate (rad/s; default ENEMY_AI.turnRate). */
  turnRate?: number;
  /** Heavy: bodies that touch it (the hero, other enemies) are pushed off it, it is not pushed. */
  heavy?: boolean;
}

/** Wind-up 0.66 s with a red floor cone, hit, 0.2 s strike, 1.0 s rest: one attack every ~1.9 s. */
export const ENEMIES: Readonly<Record<EnemyKind, EnemyDef>> = {
  crab: {
    kind: 'crab', name: 'Krabbenwesen', maxHp: 60, speed: 2.2, radius: 0.5, bodyRadius: 1.0,
    attack: { min: 16, max: 22, range: 2.0, reach: 2.6, arc: 2.0, windup: 0.66, active: 0.2, recovery: 1.0 },
    interruptChance: 0.4, knockbackTaken: 1,
  },
  thug: {
    kind: 'thug', name: 'Schmuggler-Schläger', maxHp: 110, speed: 2.5, radius: 0.4, bodyRadius: 0.45,
    attack: { min: 22, max: 28, range: 1.5, reach: 2.1, arc: 2.0, windup: 0.66, active: 0.2, recovery: 1.0 },
    // the smugglers are bruisers: hard to stagger, they have to be dodged
    interruptChance: 0.15, knockbackTaken: 0.5,
  },
  // the Abgrundkrabbe (src/data/boss.ts has its moves; `attack` is its Scherenhieb, for generic readers)
  boss: {
    kind: 'boss', name: BOSS.name, maxHp: BOSS.maxHp, speed: BOSS.speed, radius: BOSS.radius, bodyRadius: BOSS.bodyRadius,
    attack: {
      min: BOSS.claw.min, max: BOSS.claw.max, range: BOSS.claw.range, reach: BOSS.claw.reach, arc: BOSS.claw.arc,
      windup: BOSS.claw.windup, active: BOSS.claw.active, recovery: BOSS.claw.recovery,
    },
    // a boss is not interrupted, stunned or pushed: its telegraphs always fire
    interruptChance: 0, knockbackTaken: 0, stunTaken: 0, turnRate: BOSS.turnRate, heavy: true,
  },
};

export interface EncounterGroup {
  id: string;
  /** `spawn` indexes the grid's / Anchors' enemySpawns. Members sharing a spawn are offset around it. */
  members: { kind: EnemyKind; spawn: number }[];
  /** The whole group pulls when the hero comes this close to any live member (m). */
  aggroRadius: number;
}

/** Enemy one-shot clips (tools/blender/build_enemies_lookdev.py) and their lengths (s). Idle and walk
 *  are chosen by the renderer from the movement speed. */
export const ENEMY_CLIPS = { attack: 'attack', hit: 'hit', death: 'death', idle: 'idle' } as const;
export const ENEMY_CLIP_LENGTH: Readonly<Record<string, number>> = { attack: 0.8, hit: 0.35, death: 1.2 };
/** Time into the `attack` clip where the blow lands (s): the clip is started so this meets the wind-up's end. */
export const ENEMY_ATTACK_CLIP_IMPACT = 0.35;

/** Enemy AI tuning. */
export const ENEMY_AI = {
  /** A chasing enemy replans its path this often (s) ... */
  replanInterval: 0.5,
  /** ... or as soon as the hero has moved this far from where the last plan aimed (m), ... */
  replanHeroMoved: 1,
  /** ... but never sooner than this after the last plan (s; 10 ticks: <= 27 plans/s for 9 enemies). */
  replanMinInterval: 1 / 3,
  /** At most this many path plans per tick over all enemies (the most overdue go first). */
  maxReplansPerTick: 3,
  /** A chasing enemy stops this far inside its attack range (m), so small hero steps do not break off the attack. */
  approachSlack: 0.2,
  /** A chasing enemy within attack range + this (m) ... */
  stuckRangeSlack: 0.6,
  /** ... that has moved less than this (m) ... */
  stuckMinProgress: 0.1,
  /** ... over this long (s) attacks from where it stands (blocked by a narrow gap or by other enemies). */
  stuckWindow: 0.5,
  /** Turn rate when facing the hero or the walking direction (rad/s). */
  turnRate: 5.5,
  /** A wind-up starts only when the enemy faces the hero within this (rad) ... */
  windupFacing: 0.45,
  /** A chasing enemy within `creepRadius` (m) of the hero but facing more than `creepAngle` (rad) away from her
   *  shuffles at `creepFactor` of its speed until it has turned: the hero gets back-stab windows. */
  creepRadius: 3.5,
  creepAngle: 0.86,
  creepFactor: 0.25,
  /** An interrupted enemy may start its next wind-up this much later (s). */
  interruptRest: 0.5,
  /** Knockback slides decay at this rate (1/s): a push of d m starts at d * rate m/s. */
  knockbackDecay: 9,
  /** Separation passes per tick (pairwise push-apart, clamped to walkable). */
  separationPasses: 3,
  /** Members sharing a spawn stand on a ring of at least this radius around it (m; wider when their
   *  bodies need it: three crabs get ~1.27 m) ... */
  sharedSpawnOffset: 0.7,
  /** ... rotated in steps of this angle until every member fits (rad). */
  sharedSpawnAngleStep: Math.PI / 12,
  /** A spawn whose formation does not fit (near a wall) moves the formation's centre in rings of this
   *  step (m) ... */
  spawnCentreStep: 0.25,
  /** ... up to this far from the spawn (m). */
  spawnCentreShift: 1.5,
  /** At spawn, two members keep their drawn bodies this much further apart than touching (m). */
  spawnClearance: 0.1,
  /** Spawn placement's last resort searches this far out from the spawn (m). */
  spawnSearchRadius: 6,
} as const;
