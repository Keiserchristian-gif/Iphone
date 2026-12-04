import { describe, expect, it } from 'vitest';
import { ResolutionScaler } from '../../src/perf/resolutionScaler';

describe('ResolutionScaler', () => {
  it('steps down when slow, never below min, and recovers up to max', () => {
    const r = new ResolutionScaler();
    for (let i = 0; i < 60; i++) r.update(22);
    expect(r.scale).toBeLessThan(1);
    for (let i = 0; i < 2000; i++) r.update(30);
    expect(r.scale).toBe(0.6);
    for (let i = 0; i < 2000; i++) r.update(10);
    expect(r.scale).toBe(1);
  });

  it('ignores short spikes of fewer than 60 frames', () => {
    const q = new ResolutionScaler();
    for (let i = 0; i < 30; i++) q.update(20);
    expect(q.scale).toBe(1);
  });

  it('does not raise the scale before 120 sustained fast frames', () => {
    const r = new ResolutionScaler();
    for (let i = 0; i < 60; i++) r.update(22);
    const lowered = r.scale;
    for (let i = 0; i < 100; i++) r.update(10);
    expect(r.scale).toBe(lowered);
  });

  it('recovers at the display rate: 60 Hz vsync frames count as calm', () => {
    const r = new ResolutionScaler();
    for (let i = 0; i < 60; i++) r.update(22);
    expect(r.scale).toBe(0.95);
    for (let i = 0; i < 60 + 120; i++) r.update(1000 / 60);
    expect(r.scale).toBe(1);
  });

  it('stays at full scale under steady 60 Hz frames', () => {
    const r = new ResolutionScaler();
    for (let i = 0; i < 5000; i++) r.update(1000 / 60);
    expect(r.scale).toBe(1);
  });

  it('settles instead of flipping when the higher scale cannot hold the frame rate', () => {
    const r = new ResolutionScaler();
    // A device that manages 60 Hz up to scale 0.9 and drops frames above it.
    const frameAt = (scale: number): number => (scale > 0.9 ? 22 : 1000 / 60);
    const stepUps: number[] = [];
    let before = r.scale;
    for (let frame = 0; frame < 60 * 60 * 10; frame++) {
      const after = r.update(frameAt(r.scale));
      if (after > before) stepUps.push(frame);
      before = after;
    }
    expect(r.scale).toBeLessThanOrEqual(0.95);
    expect(stepUps.length).toBeGreaterThan(1); // it does try again ...
    expect(stepUps.length).toBeLessThanOrEqual(9); // ... but ever more rarely (ten minutes of frames)
    const gaps = stepUps.slice(1).map((f, i) => f - stepUps[i]);
    for (let i = 1; i < gaps.length; i++) expect(gaps[i]).toBeGreaterThan(gaps[i - 1] * 1.5);
  });

  it('returns the new scale from update', () => {
    const r = new ResolutionScaler();
    let last = 1;
    for (let i = 0; i < 60; i++) last = r.update(22);
    expect(last).toBe(r.scale);
  });
});
