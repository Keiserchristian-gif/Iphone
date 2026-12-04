import { describe, expect, it } from 'vitest';
import { animController, LOCOMOTION_FADE } from '../../src/game/animController';
import type { Entity } from '../../src/sim/types';

const hero = (clip = 'idle', startedAt = 0): Pick<Entity, 'id' | 'kind' | 'anim'> => ({ id: 1, kind: 'hero', anim: { clip, startedAt } });
const crab = (clip = 'idle', startedAt = 0): Pick<Entity, 'id' | 'kind' | 'anim'> => ({ id: 2, kind: 'crab', anim: { clip, startedAt } });

describe('animController', () => {
  it('speed 0 idles, looping', () => {
    const p = animController(hero(), 5, 0);
    expect(p).toMatchObject({ clip: 'idle', loop: true, fade: LOCOMOTION_FADE });
    expect(LOCOMOTION_FADE).toBeCloseTo(0.15);
  });

  it('2 m/s walks, 4.5 m/s runs', () => {
    expect(animController(hero(), 5, 2)).toMatchObject({ clip: 'walk', loop: true });
    expect(animController(hero(), 5, 4.5)).toMatchObject({ clip: 'run', loop: true });
    expect(animController(hero(), 5, 0.19).clip).toBe('idle');
    expect(animController(hero(), 5, 0.2).clip).toBe('walk');
    expect(animController(hero(), 5, 3).clip).toBe('run');
  });

  it('enemies have no run clip: they walk faster instead', () => {
    const slow = animController(crab(), 5, 2);
    const fast = animController(crab(), 5, 4.5);
    expect(slow).toMatchObject({ clip: 'walk', loop: true });
    expect(fast).toMatchObject({ clip: 'walk', loop: true });
    expect(fast.time).toBeGreaterThan(slow.time);
  });

  it('death 3 s after its start holds the last frame (1.2 s)', () => {
    const p = animController(crab('death', 10), 13, 0);
    expect(p.clip).toBe('death');
    expect(p.loop).toBe(false);
    expect(p.time).toBeCloseTo(1.2, 6);
    expect(animController(hero('death', 10), 13, 0)).toMatchObject({ clip: 'death', loop: false, time: 1.2 });
  });

  it('attack 0.4 s after its start plays at 0.4 s, not looping, even while moving', () => {
    const p = animController(hero('attack', 2), 2.4, 4.5);
    expect(p.clip).toBe('attack');
    expect(p.time).toBeCloseTo(0.4, 6);
    expect(p.loop).toBe(false);
  });

  it('a finished one-shot falls back to locomotion', () => {
    expect(animController(hero('shield_bash', 2), 2.7, 0).clip).toBe('idle');
    expect(animController(crab('hit', 2), 2.5, 2).clip).toBe('walk');
  });

  it('a render time just before the one-shot started clamps to its first frame', () => {
    expect(animController(hero('roll', 2), 1.98, 0)).toMatchObject({ clip: 'roll', time: 0 });
  });

  it('every ability clip is a one-shot', () => {
    for (const clip of ['shield_bash', 'thunder_clap', 'shield_throw', 'shield_wall', 'roll', 'drink', 'hit', 'block']) {
      expect(animController(hero(clip, 1), 1.1, 0)).toMatchObject({ clip, loop: false });
    }
  });
});
