import { describe, expect, it } from 'vitest';
import { FrameStats } from '../../src/perf/frameStats';

describe('FrameStats', () => {
  it('averages a full window and reports fps and worst frame', () => {
    const s = new FrameStats();
    for (let i = 0; i < 120; i++) s.push(16);
    expect(s.avgMs).toBeCloseTo(16);
    expect(s.fps).toBeCloseTo(62.5, 0);
    s.push(40);
    expect(s.worstMs).toBe(40);
  });

  it('is zero before any frame', () => {
    const s = new FrameStats();
    expect(s.avgMs).toBe(0);
    expect(s.fps).toBe(0);
    expect(s.worstMs).toBe(0);
  });

  it('forgets frames older than the window', () => {
    const s = new FrameStats();
    s.push(100);
    for (let i = 0; i < 120; i++) s.push(10);
    expect(s.worstMs).toBe(10);
  });
});
