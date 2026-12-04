import type { Vec2 } from './navGrid';

/** Fixed simulation step (30 Hz). */
export const TICK = 1 / 30;

export type EntityId = number;
export type AbilityId = 'shield_bash' | 'thunder_clap' | 'shield_throw' | 'shield_wall' | 'roll' | 'potion';
export type AnimState = { clip: string; startedAt: number /* sim seconds */ };

export interface Entity {
  id: EntityId;
  kind: 'hero' | 'crab' | 'thug';
  pos: Vec2;
  prevPos: Vec2;
  /** Facing direction is (sin yaw, cos yaw) in (x, z). */
  yaw: number;
  prevYaw: number;
  radius: number;
  hp: number;
  maxHp: number;
  alive: boolean;
  anim: AnimState;
}

export interface Command {
  /** Camera-relative stick, length <= 1. move.z = 1 is "up" (away from the camera), move.x = 1 is right. */
  move: Vec2;
  /** Camera yaw: 0 puts the camera on +z looking towards -z; pi/2 looks towards -x. */
  cameraYaw: number;
  ability: AbilityId | null;
  target: EntityId | null | 'clear';
}

export type SimEvent =
  | { type: 'damage'; source: EntityId; target: EntityId; amount: number; blocked: boolean; crit: false }
  | { type: 'heal'; target: EntityId; amount: number }
  | { type: 'ability'; ability: AbilityId; target: EntityId | null }
  | { type: 'projectile'; id: number; from: Vec2; to: EntityId; speed: number }
  | { type: 'projectileEnd'; id: number }
  | { type: 'hint'; text: string }
  | { type: 'death'; entity: EntityId }
  | { type: 'aggro'; group: string }
  | { type: 'heroDeath' }
  | { type: 'respawn' }
  | { type: 'cleared' };

/** The Wächter's combat state (World.heroState). Times are sim seconds; `cooldowns[id]` and the
 *  `...Until` fields are the time the thing ends (0 = ready / inactive). */
export interface HeroState {
  rage: number /* 0..100, fractional (UI floors) */;
  gcdUntil: number;
  cooldowns: Record<AbilityId, number>;
  potions: number;
  target: EntityId | null;
  shieldWallUntil: number;
  rollUntil: number;
  lastCombatAt: number;
}

/** A shield throw in flight; homes on `target`. */
export interface Projectile {
  id: number;
  source: EntityId;
  target: EntityId;
  pos: Vec2;
  speed: number;
  damage: number;
}

/** A hero hit waiting for its animation's impact time (auto-attack swing or ability). */
export interface PendingHit {
  at: number;
  kind: 'attack' | 'shield_bash' | 'thunder_clap' | 'shield_throw';
  /** Single-target hits; null for thunder_clap. */
  target: EntityId | null;
}
