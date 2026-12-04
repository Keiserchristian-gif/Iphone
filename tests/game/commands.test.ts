import { describe, expect, it } from 'vitest';
import { CommandFeed } from '../../src/game/commands';
import type { InputFrame } from '../../src/input/frame';

const frame = (o: Partial<InputFrame> = {}): InputFrame => ({ move: { x: 0, z: 0 }, cameraYawDelta: 0, pressed: [], tap: null, ...o });

describe('CommandFeed', () => {
  it('the first tick of a frame gets the first press and the target; later ticks get neither', () => {
    const f = new CommandFeed();
    f.accept(frame({ move: { x: 0, z: 1 }, pressed: ['shield_bash'] }), 5);
    const a = f.next(0.3);
    const b = f.next(0.3);
    expect(a).toEqual({ move: { x: 0, z: 1 }, cameraYaw: 0.3, ability: 'shield_bash', target: 5 });
    expect(b).toEqual({ move: { x: 0, z: 1 }, cameraYaw: 0.3, ability: null, target: null });
  });

  it('further presses wait for the first tick of the following frames, once each', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['shield_bash', 'thunder_clap'] }), null);
    expect([f.next(0).ability, f.next(0).ability]).toEqual(['shield_bash', null]);
    f.accept(frame(), null);
    expect([f.next(0).ability, f.next(0).ability]).toEqual(['thunder_clap', null]);
    f.accept(frame(), null);
    expect(f.next(0).ability).toBeNull();
  });

  it('a frame that runs no tick keeps its press and target for the next frame', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['roll'] }), 'clear');
    // no next() this frame
    f.accept(frame({ move: { x: 1, z: 0 } }), null);
    expect(f.next(1)).toEqual({ move: { x: 1, z: 0 }, cameraYaw: 1, ability: 'roll', target: 'clear' });
    expect(f.next(1)).toMatchObject({ ability: null, target: null });
  });

  it('a newer tap replaces a target that has not reached the sim yet', () => {
    const f = new CommandFeed();
    f.accept(frame(), 3);
    f.accept(frame(), 4);
    expect(f.next(0).target).toBe(4);
  });

  it('clear() drops what is queued', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['potion'], move: { x: 0, z: 1 } }), 2);
    f.clear();
    expect(f.next(0)).toEqual({ move: { x: 0, z: 0 }, cameraYaw: 0, ability: null, target: null });
  });

  it('while the hero is dead presses and taps are dropped, the stick still passes', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['potion'], move: { x: 1, z: 0 } }), 4, false);
    expect(f.next(0)).toEqual({ move: { x: 1, z: 0 }, cameraYaw: 0, ability: null, target: null });
    // nothing was kept for later frames either
    f.accept(frame(), null, true);
    expect(f.next(0)).toMatchObject({ ability: null, target: null });
    f.accept(frame({ pressed: ['potion'] }), 4, true);
    expect(f.next(0)).toMatchObject({ ability: 'potion', target: 4 });
  });
});
