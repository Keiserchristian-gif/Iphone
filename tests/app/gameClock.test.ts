import { describe, expect, it } from 'vitest';
import { GameClock } from '../../src/app/gameClock';

describe('GameClock', () => {
  it('returns 0 on the first tick', () => {
    const clock = new GameClock();
    expect(clock.tick(5000)).toBe(0);
    expect(clock.time).toBe(0);
  });

  it('measures dt in seconds', () => {
    const clock = new GameClock();
    clock.tick(1000);
    expect(clock.tick(1016)).toBeCloseTo(0.016, 6);
    expect(clock.time).toBeCloseTo(0.016, 6);
  });

  it('clamps long gaps to 0.1 s', () => {
    const clock = new GameClock();
    clock.tick(0);
    expect(clock.tick(5000)).toBe(0.1);
    expect(clock.time).toBeCloseTo(0.1, 6);
  });

  it('never goes backwards', () => {
    const clock = new GameClock();
    clock.tick(1000);
    expect(clock.tick(900)).toBe(0);
  });

  it('does not count the time spent paused', () => {
    const clock = new GameClock();
    clock.tick(0);
    clock.tick(16);
    const before = clock.time;
    clock.pause();
    expect(clock.tick(5000)).toBe(0); // frames that still arrive while paused add nothing
    clock.resume(10_016);
    expect(clock.tick(10_032)).toBeCloseTo(0.016, 6);
    expect(clock.time - before).toBeCloseTo(0.016, 6);
  });
});
