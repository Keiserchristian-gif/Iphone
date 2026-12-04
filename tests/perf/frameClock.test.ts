import { describe, expect, it } from 'vitest';
import { clampFrameMs, FrameClock } from '../../src/perf/frameClock';
import { ResolutionScaler } from '../../src/perf/resolutionScaler';

describe('clampFrameMs', () => {
  it('passes ordinary frame times through', () => expect(clampFrameMs(16.7)).toBe(16.7));
  it('caps a huge frame at 100 ms', () => expect(clampFrameMs(42_000)).toBe(100));
  it('never goes negative', () => expect(clampFrameMs(-5)).toBe(0));
});

describe('FrameClock', () => {
  it('measures nothing on the first frame, then the time between frames', () => {
    const clock = new FrameClock();
    expect(clock.tick(1000)).toBeNull();
    expect(clock.tick(1016)).toBe(16);
    expect(clock.tick(1049)).toBe(33);
  });

  it('does not measure the frame after a restart (resume from background or portrait)', () => {
    const clock = new FrameClock();
    clock.tick(0);
    clock.tick(16);
    clock.restart();
    expect(clock.tick(60_000)).toBeNull(); // a minute away is not a slow frame
    expect(clock.tick(60_016)).toBe(16);
  });

  it('skips the warm-up frames after a scene was built', () => {
    const clock = new FrameClock();
    clock.tick(0);
    clock.restart(3);
    expect(clock.tick(400)).toBeNull(); // new baseline
    expect(clock.tick(700)).toBeNull(); // shader compile
    expect(clock.tick(716)).toBeNull();
    expect(clock.tick(732)).toBeNull();
    expect(clock.tick(748)).toBe(16);
  });

  it('keeps the longer warm-up when restarted again during it', () => {
    const clock = new FrameClock();
    clock.restart(2);
    clock.tick(0);
    clock.restart(); // e.g. the tab was hidden while warming up
    expect(clock.tick(5000)).toBeNull();
    expect(clock.tick(5016)).toBeNull();
    expect(clock.tick(5032)).toBeNull();
    expect(clock.tick(5048)).toBe(16);
  });

  it('keeps the resolution scale at 1 through scene start and resumes at 60 Hz', () => {
    const clock = new FrameClock();
    const scaler = new ResolutionScaler();
    let now = 0;
    const frame = (ms: number): void => {
      now += ms;
      const frameMs = clock.tick(now);
      if (frameMs !== null) scaler.update(frameMs);
    };
    clock.restart(30); // scene built
    frame(0);
    frame(900); // scene set-up
    frame(450); // first render compiles the shaders
    for (let i = 0; i < 600; i++) frame(1000 / 60);
    for (let visit = 0; visit < 5; visit++) {
      clock.restart(); // back from the background
      frame(30_000);
      for (let i = 0; i < 600; i++) frame(1000 / 60);
    }
    expect(scaler.scale).toBe(1);
  });
});
