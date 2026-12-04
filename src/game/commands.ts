import type { InputFrame } from '../input/frame';
import type { Vec2 } from '../sim/navGrid';
import type { AbilityId, Command, EntityId } from '../sim/types';

/**
 * Turns the input of rendered frames into the commands of sim ticks. Every press reaches the sim exactly
 * once: the first tick of a frame takes the oldest queued press and the pending tap target; the other
 * ticks of that frame get neither. A frame that runs no tick keeps both for the next one.
 */
export class CommandFeed {
  private queue: AbilityId[] = [];
  private target: EntityId | 'clear' | null = null;
  private move: Vec2 = { x: 0, z: 0 };
  private first = false;

  /** Takes a frame's input; `target` is what its tap picked (an id, 'clear' for a tap on nothing) or null.
   *  While the hero is dead (`heroAlive` false) presses and taps are dropped, so mashing a button during
   *  the respawn countdown does not fire on the fresh hero. */
  accept(frame: InputFrame, target: EntityId | 'clear' | null, heroAlive = true): void {
    if (heroAlive) {
      this.queue.push(...frame.pressed);
      if (target !== null) this.target = target;
    }
    this.move = { x: frame.move.x, z: frame.move.z };
    this.first = true;
  }

  /** Command for the next tick of the current frame. */
  next(cameraYaw: number): Command {
    const cmd: Command = { move: this.move, cameraYaw, ability: null, target: null };
    if (this.first) {
      this.first = false;
      cmd.ability = this.queue.shift() ?? null;
      cmd.target = this.target;
      this.target = null;
    }
    return cmd;
  }

  /** Drops queued presses, the pending target and the stick (restart, respawn). */
  clear(): void {
    this.queue.length = 0;
    this.target = null;
    this.move = { x: 0, z: 0 };
    this.first = false;
  }
}
