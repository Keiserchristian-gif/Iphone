import { describe, expect, it } from 'vitest';
import { CommandFeed } from '../../src/game/commands';
import type { InputFrame } from '../../src/input/frame';

const frame = (o: Partial<InputFrame> = {}): InputFrame => ({ move: { x: 0, z: 0 }, attack: false, pressed: [], ...o });

describe('CommandFeed', () => {
  it('the first tick of a frame gets the first press; later ticks get none; stick and attack go to every tick', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['dash'], move: { x: 1, z: 0 }, attack: true }));
    const a = f.next(0.5);
    const b = f.next(0.5);
    expect(a).toEqual({ move: { x: 1, z: 0 }, cameraYaw: 0.5, attack: true, ability: 'dash' });
    expect(b).toEqual({ move: { x: 1, z: 0 }, cameraYaw: 0.5, attack: true, ability: null });
  });

  it('further presses wait for the first tick of the following frames, once each', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['whirl', 'glaive'] }));
    expect(f.next(0).ability).toBe('whirl');
    expect(f.next(0).ability).toBeNull();
    f.accept(frame());
    expect(f.next(0).ability).toBe('glaive');
    f.accept(frame());
    expect(f.next(0).ability).toBeNull();
  });

  it('a frame that runs no tick keeps its press for the next frame', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['potion'] }));
    f.accept(frame());
    expect(f.next(0).ability).toBe('potion');
  });

  it('clear() drops what is queued and lets go of the attack', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['dash'], move: { x: 0, z: 1 }, attack: true }));
    f.clear();
    expect(f.next(0)).toEqual({ move: { x: 0, z: 0 }, cameraYaw: 0, attack: false, ability: null });
  });

  it('while the hero is dead presses and the attack are dropped, the stick still passes', () => {
    const f = new CommandFeed();
    f.accept(frame({ pressed: ['demon'], move: { x: 0, z: 1 }, attack: true }), false);
    expect(f.next(0)).toEqual({ move: { x: 0, z: 1 }, cameraYaw: 0, attack: false, ability: null });
    f.accept(frame());
    expect(f.next(0).ability).toBeNull();
  });
});
