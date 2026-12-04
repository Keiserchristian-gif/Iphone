import type { Vec2 } from './navGrid';

/** Fixed simulation step (30 Hz). */
export const TICK = 1 / 30;

export type EntityId = number;
/** The Dämonenjägerin's buttons besides the held basic attack. */
export type AbilityId = 'dash' | 'whirl' | 'glaive' | 'demon' | 'potion';
/** `rate`: the clip plays this much faster (default 1; the boss plays the crab's clips slower). */
export type AnimState = { clip: string; startedAt: number /* sim seconds */; rate?: number };

export interface Entity {
  id: EntityId;
  kind: 'hero' | 'crab' | 'thug' | 'boss';
  pos: Vec2;
  prevPos: Vec2;
  /** Facing direction is (sin yaw, cos yaw) in (x, z). */
  yaw: number;
  prevYaw: number;
  /** Nav radius (m). */
  radius: number;
  /** Drawn body radius (m): hero hits reach this much further for it. */
  body: number;
  hp: number;
  maxHp: number;
  alive: boolean;
  anim: AnimState;
}

export interface Command {
  /** Screen-relative stick, length <= 1. move.z = 1 is "up" (away from the camera), move.x = 1 is right. */
  move: Vec2;
  /** Camera yaw: 0 puts the camera on +z looking towards -z; pi/2 looks towards -x. Fixed in the game. */
  cameraYaw: number;
  /** The basic attack is held (button, right half of the screen, Space / J). */
  attack: boolean;
  ability: AbilityId | null;
}

/** What dealt a hit (for effects and numbers). */
export type HitKind = 'basic' | 'dash' | 'whirl' | 'glaive' | 'slam' | 'aura' | 'enemy';

export type SimEvent =
  | { type: 'damage'; source: EntityId; target: EntityId; amount: number; crit: boolean; kind: HitKind }
  | { type: 'heal'; target: EntityId; amount: number }
  | { type: 'ability'; ability: AbilityId }
  /** A basic swing started: combo step 0..2, facing yaw of the swing, the auto-aimed enemy or null. */
  | { type: 'swing'; combo: number; yaw: number; target: EntityId | null }
  /** A swing's hit resolved and hit `count` enemies (0 = a miss). */
  | { type: 'swingHit'; count: number }
  | { type: 'projectile'; id: number; from: Vec2 }
  | { type: 'projectileEnd'; id: number }
  /** An enemy wind-up was cancelled by a hero hit. */
  | { type: 'interrupt'; entity: EntityId }
  | { type: 'hint'; text: string }
  | { type: 'death'; entity: EntityId }
  | { type: 'aggro'; group: string }
  /** The boss: a move's wind-up started (`stomp`, `charge`, `summon`, `claw`), its stomp landed (`quake`), it
   *  entered phase 2, gave up the chase (`leash`) or died (`defeated`). */
  | { type: 'boss'; entity: EntityId; what: 'claw' | 'stomp' | 'charge' | 'summon' | 'quake' | 'phase2' | 'leash' | 'defeated' }
  | { type: 'heroDeath' }
  | { type: 'respawn' }
  | { type: 'cleared' };

/** The hero's combat state (World.heroState). Times are sim seconds; `cooldowns[id]` and the `...Until`
 *  fields are the time the thing ends (0 = ready / inactive). */
export interface HeroState {
  cooldowns: Record<AbilityId, number>;
  potions: number;
  /** Earliest start of the next basic swing. */
  nextSwingAt: number;
  /** Start of the last basic swing (-Infinity: none yet) and its combo step 0..2. */
  lastSwingAt: number;
  combo: number;
  /** Damage cannot reach the hero before this. */
  invulnUntil: number;
  dashUntil: number;
  /** The dash's start, direction (unit) and the enemies it has hit. */
  dashFrom: Vec2;
  dashDir: Vec2;
  dashStartedAt: number;
  dashHit: EntityId[];
  whirlUntil: number;
  whirlStartedAt: number;
  /** Whirl hits already dealt this spin. */
  whirlHits: number;
  /** Rooted while the leap of Dämonengestalt plays. */
  castUntil: number;
  demonUntil: number;
  /** Next aura tick of Dämonengestalt. */
  auraAt: number;
  /** Ausgewichen: the next hit is a crit. */
  nextCrit: boolean;
  /** A press waiting for the current action to end, and until when it waits. */
  buffered: AbilityId | null;
  bufferedUntil: number;
  /** Last time the hero dealt or took damage (out-of-combat regeneration). */
  lastCombatAt: number;
  /** Fractional HP regenerated but not yet added. */
  regenPool: number;
  /** Knockback slide (m/s, decaying; the boss's stomp and charge). */
  push: Vec2;
  /** Zorn, 0..FURY.max: built by fighting, spent on the Zorngleve (src/sim/fury.ts). */
  fury: number;
  /** Schattensprung charges left, and when the next one comes back (0: all there). */
  dashCharges: number;
  dashRechargeAt: number;
}

/** A thrown glaive: flies at its current target (or `dest` when it found none), bounces on. */
export interface Projectile {
  id: number;
  source: EntityId;
  pos: Vec2;
  /** Enemy it flies at, or null: it flies to `dest` and ends there. */
  target: EntityId | null;
  dest: Vec2;
  speed: number;
  damage: number;
  /** Enemies hit so far, in order. */
  hit: EntityId[];
}

/** A hero hit waiting for its animation's impact time. */
export interface PendingHit {
  at: number;
  kind: 'basic' | 'glaive' | 'slam';
  /** Facing of the swing (basic). */
  yaw: number;
  /** Aim direction (glaive) and the auto-aimed enemy, if any. */
  dir: Vec2;
  target: EntityId | null;
}
