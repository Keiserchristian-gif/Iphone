import { describe, expect, it } from 'vitest';
import { chooseBackend, clampPixelRatio, readFlags } from '../../src/render/backend';

describe('chooseBackend', () => {
  it('uses webgpu when available', () => {
    expect(chooseBackend({ hasWebGPU: true, forceWebGL: false })).toBe('webgpu');
  });
  it('falls back to webgl2 without WebGPU', () => {
    expect(chooseBackend({ hasWebGPU: false, forceWebGL: false })).toBe('webgl2');
  });
  it('honours forceWebGL', () => {
    expect(chooseBackend({ hasWebGPU: true, forceWebGL: true })).toBe('webgl2');
  });
});

describe('clampPixelRatio', () => {
  it('caps at 2', () => expect(clampPixelRatio(3)).toBe(2));
  it('passes lower values', () => expect(clampPixelRatio(1.5)).toBe(1.5));
});

describe('readFlags', () => {
  it('parses all flags', () => {
    expect(readFlags('?webgl=1&shot=3&perf=1&asset=missing&scale=1&bench=1')).toEqual({
      webgl: true,
      shot: 3,
      perf: true,
      asset: 'missing',
      fixedScale: true,
      bench: true,
    });
  });
  it('defaults', () => {
    expect(readFlags('')).toEqual({ webgl: false, shot: null, perf: false, asset: null, fixedScale: false, bench: false });
  });
  it('ignores asset names that are not plain file stems', () => {
    expect(readFlags('?asset=../secret').asset).toBeNull();
    expect(readFlags('?asset=').asset).toBeNull();
  });
});
