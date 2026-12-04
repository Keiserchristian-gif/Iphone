/**
 * Enemy kinds and the encounter-group shape (Task 6). All enemy combat and AI numbers live here;
 * src/sim/enemyAi.ts reads them. Pure data, no three.js.
 */

export type EnemyKind = 'crab' | 'thug';

export interface EnemyDef {
  kind: EnemyKind;
  /** German name shown in the HUD. */
  name: string;
  maxHp: number;
  /** Chase speed (m/s). */
  speed: number;
  /** Nav footprint (m): pathing, wall clamping and spawn fitting. */
  radius: number;
  /** Drawn body footprint (m, measured from the model's rest pose): enemies keep this far from each
   *  other (sum of both) and this + the hero's radius from the hero, so figures do not overlap. */
  bodyRadius: number;
  attack: {
    /** Damage per hit, rolled uniformly as an integer in [min, max]. */
    min: number;
    max: number;
    /** Time from one swing start to the next (s). */
    interval: number;
    /** Centre-to-centre reach (m). */
    range: number;
    /** Damage lands this long after the swing starts (s; `attack` clip impact). */
    impact: number;
  };
}

export const ENEMIES: Readonly<Record<EnemyKind, EnemyDef>> = {
  crab: {
    kind: 'crab', name: 'Krabbenwesen', maxHp: 60, speed: 3.2, radius: 0.5, bodyRadius: 1.0,
    attack: { min: 6, max: 9, interval: 1.6, range: 2.2, impact: 0.35 },
  },
  thug: {
    kind: 'thug', name: 'Schmuggler-Schläger', maxHp: 110, speed: 3.6, radius: 0.4, bodyRadius: 0.45,
    attack: { min: 10, max: 14, interval: 2.2, range: 2.2, impact: 0.35 },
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
  stuckRangeSlack: 0.4,
  /** ... that has moved less than this (m) ... */
  stuckMinProgress: 0.1,
  /** ... over this long (s) attacks from where it stands (blocked by a narrow gap or by other enemies). */
  stuckWindow: 0.5,
  /** A swing still hits when the hero is this far beyond the attack range at impact (m). */
  hitRangeSlack: 0.5,
  /** Turn rate when facing the hero or the walking direction (rad/s). */
  turnRate: 10,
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
