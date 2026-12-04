import type { InputFrame } from '../input/frame';
import type { Vec2 } from '../sim/navGrid';
import type { AbilityId, Command } from '../sim/types';

/**
 * Turns the input of rendered frames into the commands of sim ticks. Every press reaches the sim exactly
 * once: the first tick of a frame takes the oldest queued press; the other ticks of that frame get none.
 * A frame that runs no tick keeps its press for the next one. The stick and the held attack go to every
 * tick of the frame.
 */
export class CommandFeed {
  private queue: AbilityId[] = [];
  private move: Vec2 = { x: 0, z: 0 };
  private attack = false;
  private first = false;

  /** Takes a frame's input. While the hero is dead (`heroAlive` false) presses are dropped, so mashing a
   *  button during the respawn countdown does not fire on the fresh hero. */
  accept(frame: InputFrame, heroAlive = true): void {
    if (heroAlive) this.queue.push(...frame.pressed);
    this.move = { x: frame.move.x, z: frame.move.z };
    this.attack = frame.attack && heroAlive;
    this.first = true;
  }

  /** Command for the next tick of the current frame. */
  next(cameraYaw: number): Command {
    const cmd: Command = { move: this.move, cameraYaw, attack: this.attack, ability: null };
    if (this.first) {
      this.first = false;
      cmd.ability = this.queue.shift() ?? null;
    }
    return cmd;
  }

  /** Drops queued presses, the stick and the attack (restart, respawn). */
  clear(): void {
    this.queue.length = 0;
    this.move = { x: 0, z: 0 };
    this.attack = false;
    this.first = false;
  }
}
