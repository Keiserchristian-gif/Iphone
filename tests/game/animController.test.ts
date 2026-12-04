import { describe, expect, it } from 'vitest';
import { animController, locomotionRate, LOCOMOTION_FADE, RUN_SPEED } from '../../src/game/animController';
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

  it('enemies have no run clip: above RUN_SPEED their walk phase advances faster', () => {
    expect(animController(crab(), 5, 2)).toMatchObject({ clip: 'walk', loop: true });
    expect(animController(crab(), 5, 4.5, 1.25)).toMatchObject({ clip: 'walk', loop: true, time: 1.25 });
    expect(locomotionRate('crab', 2)).toBe(1);
    expect(locomotionRate('thug', 3.6)).toBeGreaterThan(1.5);
    expect(locomotionRate('hero', 4.5)).toBe(1); // the hero has a run clip
    // ... made for 5.3 m/s: at her 7 m/s it plays a third faster, in Dämonengestalt (8.75 m/s) faster still
    expect(locomotionRate('hero', 7)).toBeCloseTo(7 / 5.3, 6);
    expect(locomotionRate('hero', 8.75)).toBeGreaterThan(locomotionRate('hero', 7));
    expect(locomotionRate('hero', 19)).toBeLessThanOrEqual(1.8); // a dash is no sprint
  });

  it('a locomotion rate change keeps the clip time continuous (no pose snap when crossing RUN_SPEED)', () => {
    const dt = 1 / 60;
    let phase = 7.3, t = 20;
    let last = animController(crab(), t, 0, phase).time;
    let maxJump = 0;
    // a crab brakes and accelerates across RUN_SPEED repeatedly, as on every chase start and stop
    for (let i = 0; i < 240; i++) {
      const speed = RUN_SPEED + 0.4 * Math.sin(i / 7);
      phase += dt * locomotionRate('crab', speed);
      t += dt;
      const pose = animController(crab(), t, speed, phase);
      expect(pose.clip).toBe('walk');
      maxJump = Math.max(maxJump, pose.time - last);
      expect(pose.time).toBeGreaterThan(last);
      last = pose.time;
    }
    expect(maxJump).toBeLessThanOrEqual(dt * locomotionRate('crab', 10) + 1e-9);
  });

  it('death 3 s after its start holds the last frame (1.2 s)', () => {
    const p = animController(crab('death', 10), 13, 0);
    expect(p.clip).toBe('death');
    expect(p.loop).toBe(false);
    expect(p.time).toBeCloseTo(1.2, 6);
    expect(animController(hero('death', 10), 13, 0)).toMatchObject({ clip: 'death', loop: false, time: 1.2 });
  });

  it('attack_2 0.3 s after its start plays at 0.3 s, not looping, even while moving', () => {
    const p = animController(hero('attack_2', 2), 2.3, 4.5);
    expect(p.clip).toBe('attack_2');
    expect(p.time).toBeCloseTo(0.3, 6);
    expect(p.loop).toBe(false);
  });

  it('a finished one-shot falls back to locomotion', () => {
    expect(animController(hero('attack_1', 2), 2.45, 0).clip).toBe('idle');
    expect(animController(crab('hit', 2), 2.5, 2).clip).toBe('walk');
  });

  it('a render time just before the one-shot started clamps to its first frame', () => {
    expect(animController(hero('dash', 2), 1.98, 0)).toMatchObject({ clip: 'dash', time: 0 });
  });

  it('every ability clip is a one-shot; Klingenwirbel spins on over its 1.1 s', () => {
    for (const clip of ['attack_1', 'attack_2', 'attack_3', 'dash', 'throw_glaive', 'leap_slam', 'drink', 'hit']) {
      expect(animController(hero(clip, 1), 1.1, 0)).toMatchObject({ clip, loop: false });
    }
    expect(animController(hero('spin', 1), 2.0, 0)).toMatchObject({ clip: 'spin', loop: true, time: 1.0 });
    expect(animController(hero('spin', 1), 2.15, 0).clip).toBe('idle');
  });
});
