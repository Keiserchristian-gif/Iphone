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

  it('returns the new scale from update', () => {
    const r = new ResolutionScaler();
    let last = 1;
    for (let i = 0; i < 60; i++) last = r.update(22);
    expect(last).toBe(r.scale);
  });
});
