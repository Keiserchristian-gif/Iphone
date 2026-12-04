import { describe, expect, it } from 'vitest';
import { chooseBackend, clampPixelRatio, readFlags, useLookdev } from '../../src/render/backend';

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
    expect(readFlags('?webgl=1&shot=3&perf=1&asset=missing&scale=1&bench=1&gamecam=overview&debug=1&simspeed=8&seed=42')).toEqual({
      webgl: true,
      shot: 3,
      perf: true,
      asset: 'missing',
      fixedScale: true,
      bench: true,
      gamecam: 'overview',
      debug: true,
      simspeed: 8,
      seed: 42,
    });
  });
  it('defaults', () => {
    expect(readFlags('')).toEqual({
      webgl: false, shot: null, perf: false, asset: null, fixedScale: false, bench: false, gamecam: null, debug: false, simspeed: null, seed: null,
    });
  });
  it('reads simspeed as a number >= 1, capped at 64', () => {
    expect(readFlags('?simspeed=0').simspeed).toBeNull();
    expect(readFlags('?simspeed=x').simspeed).toBeNull();
    expect(readFlags('?simspeed=200').simspeed).toBe(64);
  });
  it('ignores asset names that are not plain file stems', () => {
    expect(readFlags('?asset=../secret').asset).toBeNull();
    expect(readFlags('?asset=').asset).toBeNull();
  });
  it('ignores unknown game cameras and seeds that are not whole numbers', () => {
    expect(readFlags('?gamecam=top').gamecam).toBeNull();
    expect(readFlags('?seed=1.5').seed).toBeNull();
    expect(readFlags('?seed=abc').seed).toBeNull();
  });
  it('chooses the scene: look-dev for ?shot / ?bench, else the game', () => {
    expect(useLookdev(readFlags('?shot=2'))).toBe(true);
    expect(useLookdev(readFlags('?bench=1'))).toBe(true);
    expect(useLookdev(readFlags('?webgl=1'))).toBe(false);
    expect(useLookdev(readFlags('?shot='))).toBe(false);
  });
});
