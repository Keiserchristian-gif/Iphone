import { describe, expect, it } from 'vitest';
import { RefreshEstimator, ResolutionScaler } from '../../src/perf/resolutionScaler';

const HZ60 = 1000 / 60;
const HZ30 = 1000 / 30;

/** Runs `frames` frames; `frameMs(i, scale)` is the device. Returns the lowest scale seen. */
function run(r: ResolutionScaler, frames: number, frameMs: (i: number, scale: number) => number): number {
  let lowest = r.scale;
  for (let i = 0; i < frames; i++) lowest = Math.min(lowest, r.update(frameMs(i, r.scale)));
  return lowest;
}

describe('ResolutionScaler', () => {
  it('steps down when slow, never below min, and recovers up to max', () => {
    const r = new ResolutionScaler();
    run(r, 60, () => 22);
    expect(r.scale).toBe(0.95);
    // Irregular, so it is load and not a slower display.
    run(r, 2000, (i) => (i % 2 ? 24 : 36));
    expect(r.scale).toBe(0.6);
    run(r, 2000, () => HZ60);
    expect(r.scale).toBe(1);
  });

  it('ignores short spikes of fewer than 60 frames', () => {
    const r = new ResolutionScaler();
    run(r, 30, () => 20);
    expect(r.scale).toBe(1);
  });

  it('does not raise the scale before 120 calm frames', () => {
    const r = new ResolutionScaler();
    run(r, 60, () => 22);
    run(r, 119, () => HZ60);
    expect(r.scale).toBe(0.95);
    run(r, 1, () => HZ60);
    expect(r.scale).toBe(1);
  });

  it('stays at full scale under steady 60 Hz frames', () => {
    const r = new ResolutionScaler();
    expect(run(r, 5000, () => HZ60)).toBe(1);
  });

  it('(a) one dropped frame every 10 s never lowers the scale', () => {
    const r = new ResolutionScaler();
    expect(run(r, 60 * 60 * 10, (i) => (i % 600 === 599 ? HZ30 : HZ60))).toBe(1);
  });

  it('(b) a 40 ms frame after every resolution change does not cascade', () => {
    const r = new ResolutionScaler();
    let last = r.scale;
    // Two seconds of real load, then a healthy device; every change of scale costs one 40 ms frame.
    let frame = 0;
    const device = (_i: number, scale: number): number => {
      const changed = scale !== last;
      last = scale;
      if (frame++ < 120) return 22;
      return changed ? 40 : HZ60;
    };
    const lowest = run(r, 60 * 30, device);
    expect(lowest).toBe(0.9); // the two slow blocks, nothing more
    expect(r.scale).toBe(1); // back within half a minute
    expect(run(r, 60 * 300, device)).toBe(1);
  });

  it('(b) dropped frames plus costly changes: the wait between tries stays bounded', () => {
    const r = new ResolutionScaler();
    let last = r.scale;
    // Holds 60 Hz up to 0.9 only, for five minutes; then the load is gone.
    let frame = 0;
    const device = (_i: number, scale: number): number => {
      const changed = scale !== last;
      last = scale;
      if (changed) return 40;
      return frame++ < 60 * 300 && scale > 0.9 ? 22 : HZ60;
    };
    run(r, 60 * 300, device);
    expect(r.scale).toBeLessThanOrEqual(0.95);
    // The capped wait is 64 blocks per step; two steps are missing.
    run(r, 60 * (64 * 2 + 10), device);
    expect(r.scale).toBe(1);
  });

  it('(c) one drop per second for 20 s, then perfect frames: full scale throughout', () => {
    const r = new ResolutionScaler();
    expect(run(r, 60 * 20, (i) => (i % 60 === 59 ? HZ30 : HZ60))).toBe(1);
    expect(run(r, 60 * 60, () => HZ60)).toBe(1);
  });

  it('(c) five drops per second for 20 s lower the scale; perfect frames bring it back', () => {
    const r = new ResolutionScaler();
    run(r, 60 * 20, (i) => (i % 12 === 11 ? HZ30 : HZ60));
    expect(r.scale).toBeLessThan(1);
    run(r, 60 * 45, () => HZ60);
    expect(r.scale).toBe(1);
  });

  it('steady 30 Hz (Low Power Mode) is not slow when the display interval is known', () => {
    const r = new ResolutionScaler({ refreshMs: HZ30 });
    expect(run(r, 30 * 600, () => HZ30)).toBe(1);
  });

  it('steady 30 Hz without a known interval is taken for load: the 60 Hz interval is kept', () => {
    const r = new ResolutionScaler();
    run(r, 30 * 120, () => HZ30);
    expect(r.refreshMs).toBeCloseTo(HZ60, 5);
    expect(r.scale).toBe(0.6);
  });

  it('after an overload at the lowest scale it settles below full scale at 60 fps, not at 30 fps', () => {
    const r = new ResolutionScaler();
    const vsync = (cost: number): number => Math.max(1, Math.ceil(cost / HZ60 - 1e-9)) * HZ60;
    // 30 s in which even x0.60 misses 60 Hz (a steady 30 fps), then a load that x0.85 holds at 60 Hz.
    run(r, 60 * 30, (_i, s) => vsync(50 * s * s));
    expect(r.scale).toBe(0.6);
    expect(r.refreshMs).toBeCloseTo(HZ60, 5);
    let at60 = 0;
    const frames = 60 * 600;
    run(r, frames, (_i, s) => {
      const ms = vsync(20 * s * s);
      if (ms < HZ60 + 1) at60++;
      return ms;
    });
    expect(r.refreshMs).toBeCloseTo(HZ60, 5);
    expect(r.scale).toBeLessThan(1);
    expect(r.scale).toBeGreaterThanOrEqual(0.85);
    expect(at60 / frames).toBeGreaterThan(0.9);
  });

  it('judges by 60 Hz again when the display leaves 30 Hz', () => {
    const r = new ResolutionScaler({ refreshMs: HZ30 });
    run(r, 120, () => HZ60);
    expect(r.refreshMs).toBeCloseTo(HZ60, 5);
    run(r, 60, () => 22);
    expect(r.scale).toBe(0.95);
  });

  it('never aims above 60 fps on a 120 Hz display', () => {
    const r = new ResolutionScaler({ refreshMs: 1000 / 120 });
    expect(run(r, 2000, () => HZ60)).toBe(1);
  });

  it('settles when the higher scale cannot hold the frame rate: tries get rare, then evenly spaced', () => {
    const r = new ResolutionScaler();
    const stepUps: number[] = [];
    let above = 0;
    let before = r.scale;
    const frames = 60 * 60 * 10;
    for (let frame = 0; frame < frames; frame++) {
      if (r.scale > 0.9) above++;
      const after = r.update(r.scale > 0.9 ? 22 : HZ60);
      if (after > before) stepUps.push(frame);
      before = after;
    }
    expect(r.scale).toBeLessThanOrEqual(0.95);
    expect(stepUps.length).toBeGreaterThan(3); // it keeps trying ...
    expect(stepUps.length).toBeLessThanOrEqual(16); // ... but rarely (ten minutes of frames)
    expect(above / frames).toBeLessThan(0.04);
    const gaps = stepUps.slice(1).map((f, i) => f - stepUps[i]);
    expect(Math.max(...gaps)).toBeLessThanOrEqual(65 * 60); // the wait is capped
  });

  it('returns the new scale from update', () => {
    const r = new ResolutionScaler();
    let last = 1;
    for (let i = 0; i < 60; i++) last = r.update(22);
    expect(last).toBe(r.scale);
  });
});

describe('RefreshEstimator', () => {
  it('has no answer from a handful of frames', () => {
    const e = new RefreshEstimator();
    for (let i = 0; i < 9; i++) e.push(HZ60);
    expect(e.intervalMs).toBeUndefined();
  });

  it('finds the display interval despite hitches while files load', () => {
    const e = new RefreshEstimator();
    for (let i = 0; i < 40; i++) e.push(i % 3 === 0 ? 70 : HZ30);
    expect(e.intervalMs).toBeCloseTo(HZ30, 5);
  });
});
