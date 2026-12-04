import { describe, expect, it } from 'vitest';
import { clampFrameMs, FrameStats } from '../../src/perf/frameStats';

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

describe('clampFrameMs', () => {
  it('passes ordinary frame times through', () => expect(clampFrameMs(16.7)).toBe(16.7));
  it('caps the one huge frame after a backgrounded tab at 100 ms', () => expect(clampFrameMs(42_000)).toBe(100));
  it('never goes negative', () => expect(clampFrameMs(-5)).toBe(0));
});
