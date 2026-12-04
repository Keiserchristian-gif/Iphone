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
